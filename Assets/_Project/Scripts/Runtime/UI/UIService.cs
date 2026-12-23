using System;
using System.Collections.Generic;
using BaseGame.Bootstrap;
using BaseGame.Core;
using BaseGame.Core.Online;
using BaseGame.Data;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.FullMoon;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// Every screen of the game: builds them from the UXML files, shows one at a time, and owns the top
    /// bar, the chat and voice panel, settings, the dialog and the toast. It also fits everything to the
    /// window (<see cref="ScreenFit"/>) and keeps it inside the safe area.
    /// Chat and voice are real when <see cref="OnlineConfig"/> says so. The games run on this
    /// device against bots until the networking step; the seats are still <see cref="DraftRoom"/>.
    /// Lives on UI/Screens in Game.unity, next to its UIDocument.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class UIService : MonoBehaviour, IGameService, ITickService
    {
        private const float NarrowWidth = 1180f;
        private const float MaxShape = 21f / 9f;
        private const float ToastTime = 3f;

        [Header("Bootstrap")]
        [Tooltip("Lower starts first. Default: ServicePriorities.StartPresentation.")]
        [SerializeField] private int startPriority = ServicePriorities.StartPresentation;
        [Tooltip("Lower updates first. Default: ServicePriorities.TickPresentation.")]
        [SerializeField] private int tickPriority = ServicePriorities.TickPresentation;

        [Header("Online")]
        [Tooltip("The room server. Empty: the pretend room.")]
        [SerializeField] private OnlineConfig online;

        [Header("Games")]
        [SerializeField] private MatchTiming timing;
        [SerializeField] private LastCardRules lastCardRules;
        [SerializeField] private HomeStretchRules homeStretchRules;
        [SerializeField] private BillionStreetRules billionStreetRules;
        [SerializeField] private FiveInARowRules fiveInARowRules;
        [SerializeField] private ShortFuseRules shortFuseRules;

        [Header("Layouts (UI/Screens)")]
        [SerializeField] private VisualTreeAsset shell;
        [SerializeField] private VisualTreeAsset home;
        [SerializeField] private VisualTreeAsset nameEntry;
        [SerializeField] private VisualTreeAsset room;
        [SerializeField] private VisualTreeAsset lastCard;
        [SerializeField] private VisualTreeAsset homeStretch;
        [SerializeField] private VisualTreeAsset billionStreet;
        [SerializeField] private VisualTreeAsset fiveInARow;
        [SerializeField] private VisualTreeAsset shortFuse;
        [SerializeField] private VisualTreeAsset fullMoon;
        [SerializeField] private VisualTreeAsset results;
        [SerializeField] private VisualTreeAsset sidePanel;
        [SerializeField] private VisualTreeAsset settings;

        private readonly Dictionary<ScreenId, UiScreen> screens = new Dictionary<ScreenId, UiScreen>();
        private PanelSettings panel;
        private VisualElement app;
        private VisualElement stage;
        private VisualElement topBar;
        private VisualElement side;
        private VisualElement scrim;
        private VisualElement[] safeLayers;
        private VisualElement[] atTable;
        private VisualElement voiceButton;
        private VisualElement voiceIcon;
        private VisualElement hangUp;
        private VisualElement reactButton;
        private VisualElement chatButton;
        private Label voiceLabel;
        private Label voiceCount;
        private TalkBubbles bubbles;
        private ReactionTray tray;
        private Label toast;
        private Label unreadBadge;
        private NameScreen nameScreen;
        private RoomScreen roomScreen;
        private ResultsScreen resultsScreen;
        private FullMoonScreen moonScreen;
        private ServerVillage onlineVillage;
        private SidePanel sideContent;
        private SettingsPanel settingsPanel;
        private IRoomLink link;
        private FakeRoomLink pretend;
        private VoiceState lastVoice;
        private bool lastMuted;
        private float voiceVolume = 1f;
        private bool holdToTalk;
        private bool isChangingProfile;
        private UiScreen current;
        private Vector2 lastView;
        private Rect lastSafe;
        private float interfaceSize = 1f;
        private float lastInterfaceSize;
        private float toastLeft;
        private int unread;

        // Chat beside the screen comes back where the player left it open: at a game's table, and in the room.
        private bool keepsChatInGame;
        private bool keepsChatInRoom;
        private bool isBuilt;

        // The key that closes a dialog or sends a chat line must not also make a move at the table.
        private bool tookKeys;
        private bool tookKeysNow;
        private string codeToJoin;
        private BoardGame? gameToOpen;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public DraftRoom Room { get; } = new DraftRoom();
        public IRoomLink Link => link;
        public IVoiceService Voice { get; private set; }

        /// <summary>The name and avatar this device remembers.</summary>
        public PlayerProfile Profile { get; private set; }

        /// <summary>The choices of the Settings panel, remembered on this device.</summary>
        public DeviceSettings Settings { get; private set; }

        /// <summary>The web page around the game.</summary>
        public IBrowserPage Page { get; private set; }
        public DialogView Dialog { get; private set; }

        /// <summary>The game's own questions, over the table only.</summary>
        public DialogView Prompt { get; private set; }

        public MatchTiming Timing => timing;
        public LastCardRules LastCardRules => lastCardRules;
        public HomeStretchRules HomeStretchRules => homeStretchRules;
        public BillionStreetRules BillionStreetRules => billionStreetRules;
        public FiveInARowRules FiveInARowRules => fiveInARowRules;
        public ShortFuseRules ShortFuseRules => shortFuseRules;
        public ScreenId Current { get; private set; }

        /// <summary>The size of the window and the arrangement it gets.</summary>
        public ScreenFit Fit { get; private set; }
        public bool IsSideOpen { get; private set; }

        /// <summary>True while the open chat covers a part of the table.</summary>
        public bool IsChatOverTable => IsSideOpen && Fit.IsDrawer;

        private bool IsInGame => current is GameScreen;
        private bool IsReadingChat => IsSideOpen && !sideContent.IsOnVoice;

        /// <summary>One of the screens, for tests and the screenshot tool.</summary>
        public UiScreen ScreenOf(ScreenId id) => screens[id];

        /// <summary>True while a dialog, settings or a text field takes the keyboard.</summary>
        public bool IsBusy => TakesKeys || tookKeys;

        private bool TakesKeys => Dialog.IsOpen || settingsPanel.IsOpen || IsTyping;

        private bool IsTyping
        {
            get
            {
                var focused = app.panel?.focusController.focusedElement as VisualElement;
                return focused != null && (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null);
            }
        }

        public void Initialize(ServiceRegistry services)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Page = new WebPage();
#else
            Page = new NoPage();
#endif
            var store = new PrefsStore();
            Profile = new PlayerProfile(store);
            Settings = new DeviceSettings(store, Page.ReducesMotion);

            if (online == null || !online.IsOnline)
            {
                pretend = new FakeRoomLink(Room);
                link = pretend;
                Voice = pretend;
                return;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            var real = new RoomLink(new WebTransport(), online.Server);
            Voice = new WebVoice(real);
#else
            var real = new RoomLink(new SocketTransport(), online.Server);
            Voice = new NullVoice();
#endif
            link = real;
        }

        public void Tick(float deltaTime)
        {
            // Built on the first update: the UIDocument is not ready while the bootstrapper starts the services.
            if (!isBuilt)
            {
                isBuilt = true;
                Build();
            }
            if (app == null) return;

            // Pausing sets the time scale to 0, and the interface keeps moving through it.
            float delta = Mathf.Min(Mathf.Max(deltaTime, Time.unscaledDeltaTime), 0.1f);
            RefreshProfile();
            tookKeys = tookKeysNow;
            tookKeysNow = TakesKeys || Prompt.IsOpen;
            if (GameInput.PausePressed) GoBack();
            Page.Tick();
            link.Tick(delta);
            Voice.SetHoldToTalk(holdToTalk, holdToTalk && GameInput.TalkHeld && !IsTyping);
            if (GameInput.ChatPressed && !IsBusy && current.HasTopBar) ToggleChat();
            if (IsSideOpen) sideContent.Tick();
            voiceButton.EnableInClassList("voice-button--speaking", Room.You != null && Room.You.IsSpeaking);
            bubbles.Tick(delta);
            current.Tick(delta);
            if (toastLeft > 0f && (toastLeft -= delta) <= 0f) EndToast();
        }

        // ---- Moving between screens ----

        public void Show(ScreenId id)
        {
            bubbles.Clear();
            tray.Hide();
            current?.OnHide();
            if (current != null) current.Root.style.display = DisplayStyle.None;
            Current = id;
            current = screens[id];
            current.Root.style.display = DisplayStyle.Flex;
            topBar.style.display = current.HasTopBar ? DisplayStyle.Flex : DisplayStyle.None;
            if (!current.HasTopBar)
            {
                SetSideOpen(false);
                link.Close();
            }
            else ArrangeChat();
            app.EnableInClassList("app--at-table", current.IsAtTable);
            app.EnableInClassList("app--in-game", IsInGame || id == ScreenId.Results);
            app.EnableInClassList("app--home", id == ScreenId.Home);
            // The name question shows the room it leads to: a refresh there still knows which one was meant.
            bool isOnTheWay = id == ScreenId.Name && !isChangingProfile;
            Page.ShowRoom(current.HasTopBar ? Room.Code : isOnTheWay ? codeToJoin : null);
            current.OnShow();
            Enter(current.Root);
            RelayoutSoon();
        }

        // The new screen rises into place. The style with the start of the motion goes away on the next frame.
        private static void Enter(VisualElement screen)
        {
            screen.AddToClassList("screen--entering");
            screen.schedule.Execute(() => screen.RemoveFromClassList("screen--entering"));
        }

        /// <summary>Opens a new room. Someone this device does not know yet picks a name and avatar first.</summary>
        /// <param name="game">The game the room starts with. Null for the usual one.</param>
        public void CreateRoom(BoardGame? game = null)
        {
            codeToJoin = null;
            gameToOpen = game;
            EnterOrAsk();
        }

        /// <summary>Changes the name and avatar, then comes back to the first screen.</summary>
        public void ChangeProfile()
        {
            isChangingProfile = true;
            Show(ScreenId.Name);
        }

        /// <summary>True while the name screen only changes the profile, with no room waiting behind it.</summary>
        public bool IsChangingProfile => isChangingProfile;

        /// <summary>Joins a room by code. The pretend room accepts every code except ones starting with XXX, to show the error.</summary>
        public void JoinRoom(string code)
        {
            if (pretend != null && code.StartsWith("XXX", StringComparison.Ordinal))
            {
                Toast(UiText.NoRoom);
                return;
            }
            codeToJoin = code;
            gameToOpen = null;
            EnterOrAsk();
        }

        /// <summary>Remembers the name and avatar, then goes on to the room, or back to the first screen.</summary>
        public void UseProfile(string playerName, string avatar)
        {
            Profile.Save(playerName, avatar);
            if (isChangingProfile) Show(ScreenId.Home);
            else EnterRoom();
        }

        private void EnterOrAsk()
        {
            isChangingProfile = false;
            if (Profile.IsKnown) EnterRoom();
            else Show(ScreenId.Name);
        }

        private void EnterRoom()
        {
            OpenRoom(codeToJoin ?? NewCode(), Profile.Name, Profile.Avatar);
            if (gameToOpen.HasValue) Room.SetGame(gameToOpen.Value);
            Show(ScreenId.Room);
        }

        /// <summary>Straight to a Last Card table with three bots.</summary>
        public void PlayNow()
        {
            OpenRoom(NewCode(), Profile.IsKnown ? Profile.Name : nameScreen.Nickname, Profile.IsKnown ? Profile.Avatar : nameScreen.Avatar);
            for (int i = 0; i < 3; i++) Room.AddBot();
            StartGame();
        }

        public void StartGame()
        {
            string reason = Room.WaitingFor();
            if (reason.Length > 0)
            {
                Toast(reason);
                return;
            }
            if (pretend == null && HasFriends())
            {
                // The one game the room server runs itself, so it can already be played together.
                if (Room.Game == BoardGame.FullMoon)
                {
                    if (Room.You.IsHost) link.StartMoon(Room.BotCount, RoomOptions.TalkSeconds[Room.Choice(RoomOptions.TalkTime)]);
                    else Toast(UiText.OnlyHost);
                    return;
                }
                Toast(UiText.PlayTogetherLater);
                return;
            }
            ScreenId table = Room.Game switch
            {
                BoardGame.HomeStretch => ScreenId.HomeStretch,
                BoardGame.BillionStreet => ScreenId.BillionStreet,
                BoardGame.FiveInARow => ScreenId.FiveInARow,
                BoardGame.ShortFuse => ScreenId.ShortFuse,
                BoardGame.FullMoon => ScreenId.FullMoon,
                _ => ScreenId.LastCard
            };
            Show(table);
            ((GameScreen)screens[table]).Begin(Room, (ulong)DateTime.UtcNow.Ticks);
        }

        /// <param name="title">For a game that a team wins. Null to name the winner.</param>
        public void ShowResults(List<ResultLine> lines, string title = null)
        {
            resultsScreen.Fill(lines, title);
            Show(ScreenId.Results);
        }

        public void ChangeGame()
        {
            Show(ScreenId.Room);
            roomScreen.PickGame();
        }

        public void AskLeave() => Dialog.Show(UiText.LeaveTitle, UiText.LeaveText, "Leave", () => Show(ScreenId.Home), "Stay", danger: true);

        /// <summary>What you can do about another player.</summary>
        public void ShowPlayer(DraftPlayer player)
        {
            var actions = new VisualElement();
            actions.AddToClassList("player-actions");
            actions.Add(ActionButton(player.IsMutedForMe ? "Hear them again" : "Mute for me", "btn--secondary", () => SetMutedForMe(player, !player.IsMutedForMe)));
            if (Room.You.IsHost) actions.Add(ActionButton("Kick", "btn--danger", () => link.Kick(player.Id)));
            Dialog.Show(player.Name, string.Empty, null, null, "Close", content: actions);
        }

        // ---- Panels ----

        public void ShowSettings() => settingsPanel.Show();

        public void Toast(string text)
        {
            toast.text = text;
            toast.AddToClassList("toast--open");
            toastLeft = ToastTime;
        }

        public void SetSideOpen(bool open)
        {
            bool changed = IsSideOpen != open;
            IsSideOpen = open;
            side.EnableInClassList("side--open", open);
            scrim.EnableInClassList("scrim--open", open);
            RefreshWidth();
            if (open)
            {
                tray.Hide();
                bubbles.Clear();
            }
            if (IsReadingChat) ClearUnread();
            if (changed) RelayoutSoon();
        }

        /// <summary>Opens or closes the panel because the player asked for it. A panel beside the screen stays that way.</summary>
        public void KeepSideOpen(bool open)
        {
            if (!Fit.IsDrawer)
            {
                if (IsInGame) keepsChatInGame = open;
                else keepsChatInRoom = open;
            }
            SetSideOpen(open);
        }

        /// <summary>The chat button and its key.</summary>
        public void ToggleChat()
        {
            bool open = !IsReadingChat;
            sideContent.ShowVoice(false);
            KeepSideOpen(open);
            if (open) sideContent.FocusEntry();
        }

        // The table is for the game: chat waits behind its button, and what people say pops up next to them. Only a game
        // of Full Moon with others is about talking.
        private void ArrangeChat()
        {
            if (IsTyping || Current == ScreenId.Results) return;
            bool isWanted = IsInGame ? keepsChatInGame || onlineVillage != null : keepsChatInRoom;
            SetSideOpen(isWanted && !Fit.IsDrawer);
        }

        private void React(int quick)
        {
            if (IsChatAsleep) Toast(UiText.ChatAsleep);
            else link.SendQuick(quick, ChatAudience);
        }

        // ---- Chat and voice ----

        /// <summary>The voice button: joins first, then mutes and unmutes. Phones join muted, because they are often in a quiet place.</summary>
        public void ToggleVoice()
        {
            if (Voice.State == VoiceState.Off) WithAge(() => Voice.Join(Application.isMobilePlatform));
            else if (Voice.State == VoiceState.Joining) Voice.Leave();
            else Voice.SetMuted(!Voice.IsMuted);
        }

        /// <summary>Asks the age question once, then runs <paramref name="allowed"/> for people of 13 and older.</summary>
        public void WithAge(Action allowed)
        {
            if (AgeAnswer.Current == AgeGroup.GrownUp) allowed();
            if (AgeAnswer.Current != AgeGroup.NotAsked) return;

            var year = new TextField { maxLength = 4, keyboardType = TouchScreenKeyboardType.NumberPad };
            year.AddToClassList("input");
            year.AddToClassList("year");
            year.textEdition.placeholder = "Year";
            year.RegisterValueChangedCallback(_ => Dialog.Refresh());
            Dialog.Show(UiText.AgeTitle, UiText.AgeText, "OK", () =>
            {
                AgeAnswer.Save(AgeAnswer.GroupOf(int.Parse(year.value), DateTime.Now.Year));
                RefreshAge();
                if (AgeAnswer.Current == AgeGroup.GrownUp) allowed();
                else Toast(UiText.AgeUnder13);
            }, "Cancel", content: year, canConfirm: () => year.value.Length == 4 && int.TryParse(year.value, out int typed) && AgeAnswer.IsPossible(typed, DateTime.Now.Year));
            year.schedule.Execute(() => year.Focus());
        }

        public void SetLocked(bool locked)
        {
            if (Room.You.IsHost) link.SetLocked(locked);
            else Toast(UiText.OnlyHost);
        }

        public void SetMutedForMe(DraftPlayer player, bool muted)
        {
            Room.SetMutedForMe(player, muted);
            ApplyVolume(player);
        }

        /// <summary>How loud you hear one player, from 0 to 1.</summary>
        public void SetPlayerVolume(DraftPlayer player, float volume)
        {
            player.Volume = volume;
            ApplyVolume(player);
        }

        /// <summary>How loud you hear everyone, from 0 to 1.</summary>
        public void SetVoiceVolume(float volume)
        {
            voiceVolume = volume;
            foreach (DraftPlayer player in Room.Players) ApplyVolume(player);
        }

        public void SetHoldToTalk(bool on) => holdToTalk = on;

        public void SetInterfaceSize(float size) => interfaceSize = size;

        public void SetReducedMotion(bool reduced)
        {
            UiMotion.Reduced = reduced;
            app.EnableInClassList("reduced", reduced);
        }

        public void Forget()
        {
            settingsPanel.Hide();
            Profile.Forget();
            Settings.Forget();
            settingsPanel.Load();
            nameScreen.Randomize();
            AgeAnswer.Forget();
            Show(ScreenId.Home);
            RefreshAge();
            Toast(UiText.Forgotten);
        }

        // ---- Building ----

        private void Build()
        {
            var document = GetComponent<UIDocument>();
            if (document.panelSettings == null || shell == null || home == null || nameEntry == null || room == null
                || lastCard == null || homeStretch == null || billionStreet == null || fiveInARow == null || shortFuse == null || fullMoon == null || results == null || sidePanel == null || settings == null
                || timing == null || lastCardRules == null || homeStretchRules == null || billionStreetRules == null || fiveInARowRules == null || shortFuseRules == null)
            {
                Debug.LogError("[BaseGame] The UI is not connected: set the PanelSettings, the games' rules and the layouts on UI/Screens in Game.unity.", this);
                return;
            }

            // A copy, so switching between phone and desktop never changes the asset.
            panel = Instantiate(document.panelSettings);
            document.panelSettings = panel;
            VisualElement root = document.rootVisualElement;
            root.Clear();
            app = Make(shell).Q("app");
            root.Add(app);

            stage = app.Q("stage");
            topBar = app.Q("top-bar");
            side = app.Q("side");
            scrim = app.Q("scrim");
            scrim.RegisterCallback<ClickEvent>(_ => KeepSideOpen(false));
            safeLayers = new[] { stage, app.Q("settings"), app.Q("dialog"), app.Q("toast-place"), app.Q("bubbles") };
            toast = app.Q<Label>("toast");
            unreadBadge = app.Q<Label>("unread");
            voiceButton = app.Q("voice");
            voiceIcon = app.Q("voice-icon");
            voiceLabel = app.Q<Label>("voice-label");
            voiceCount = app.Q<Label>("voice-count");
            hangUp = app.Q("hang-up");
            reactButton = app.Q("react");
            chatButton = app.Q("chat");
            bubbles = new TalkBubbles(app.Q("bubbles"));
            tray = new ReactionTray(app.Q("tray"), React);
            Dialog = new DialogView(app.Q("dialog"));
            Prompt = new DialogView(app.Q("prompt"));
            sideContent = new SidePanel(this, Place(sidePanel, side));
            settingsPanel = new SettingsPanel(this, app.Q("settings"), Make(settings));

            VisualElement holder = app.Q("screen-list");
            screens[ScreenId.Home] = new HomeScreen(this, Place(home, holder));
            screens[ScreenId.Name] = nameScreen = new NameScreen(this, Place(nameEntry, holder));
            screens[ScreenId.Room] = roomScreen = new RoomScreen(this, Place(room, holder));
            screens[ScreenId.LastCard] = new LastCardScreen(this, Place(lastCard, holder));
            screens[ScreenId.HomeStretch] = new HomeStretchScreen(this, Place(homeStretch, holder));
            screens[ScreenId.BillionStreet] = new BillionStreetScreen(this, Place(billionStreet, holder));
            screens[ScreenId.FiveInARow] = new FiveInARowScreen(this, Place(fiveInARow, holder));
            screens[ScreenId.ShortFuse] = new ShortFuseScreen(this, Place(shortFuse, holder));
            screens[ScreenId.FullMoon] = moonScreen = new FullMoonScreen(this, Place(fullMoon, holder));
            screens[ScreenId.Results] = resultsScreen = new ResultsScreen(this, Place(results, holder));
            var tables = new List<VisualElement>();
            foreach (UiScreen screen in screens.Values)
            {
                screen.Root.style.display = DisplayStyle.None;
                if (screen.IsAtTable) tables.Add(screen.Root);
            }
            atTable = tables.ToArray();

            app.Q<Button>("copy").clicked += () => Copy(RoomCode.Format(Room.Code), UiText.CodeCopied);
            app.Q<Button>("invite").clicked += Invite;
            app.Q<Button>("voice").clicked += ToggleVoice;
            app.Q<Button>("hang-up").clicked += Voice.Leave;
            app.Q<Button>("react").clicked += () =>
            {
                bubbles.Clear();
                tray.Toggle();
            };
            app.Q<Button>("chat").clicked += ToggleChat;
            app.Q<Button>("settings-button").clicked += settingsPanel.Show;
            app.Q<Button>("leave").clicked += AskLeave;

            // Focus rings only for people who use the keyboard or a gamepad.
            app.RegisterCallback<KeyDownEvent>(key => { if (key.keyCode == KeyCode.Tab) app.AddToClassList("kbd"); }, TrickleDown.TrickleDown);
            app.RegisterCallback<NavigationMoveEvent>(_ => app.AddToClassList("kbd"), TrickleDown.TrickleDown);
            app.RegisterCallback<PointerDownEvent>(_ => app.RemoveFromClassList("kbd"), TrickleDown.TrickleDown);
            stage.RegisterCallback<GeometryChangedEvent>(_ => current?.OnLayoutChanged());

            Room.OnChanged += RefreshBar;
            link.OnMessage += ReadMessage;
            link.OnSpeakingChanged += Room.SetSpeaking;
            link.OnPeopleChanged += SyncPeople;
            link.OnNotice += notice => Toast(UiText.Notice(notice));
            link.OnEnded += EndRoom;
            link.OnMoon += ShowMoon;
            link.OnMoonSaid += said => onlineVillage?.Hear(said);
            link.OnMoonOff += LeaveMoon;
            link.OnStatusChanged += ShowConnection;
            Voice.OnChanged += RefreshVoice;
            Voice.OnProblem += problem => Toast(UiText.Problem(problem));
            ClearUnread();
            settingsPanel.Load();
            RefreshAge();
            RefreshProfile();
            Show(ScreenId.Home);
            if (Page.RoomInAddress != null) JoinRoom(Page.RoomInAddress);
        }

        private void OnDestroy()
        {
            link?.Close();
            if (panel != null) Destroy(panel);
        }

        // Skips the wrapper element that Instantiate adds, so styles see the screen itself.
        private static VisualElement Make(VisualTreeAsset asset)
        {
            VisualElement made = asset.Instantiate()[0];
            made.RemoveFromHierarchy();
            // Unity's own button look has stronger hover rules than ours.
            made.Query<Button>().ForEach(button => button.RemoveFromClassList(Button.ussClassName));
            return made;
        }

        private static VisualElement Place(VisualTreeAsset asset, VisualElement parent)
        {
            VisualElement made = Make(asset);
            parent.Add(made);
            return made;
        }

        private Button ActionButton(string text, string look, Action action)
        {
            var button = new Button(() => { Dialog.Hide(); action(); }) { text = text };
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList("btn");
            button.AddToClassList(look);
            return button;
        }

        // ---- Details ----

        private void OpenRoom(string code, string playerName, string avatar)
        {
            sideContent.ClearChat();
            sideContent.ShowVoice(false);
            ClearUnread();
            onlineVillage = null;
            sideContent.RefreshAudience();
            if (pretend == null) Room.Open(code, playerName, avatar);
            link.Open(code, playerName, avatar, AgeAnswer.Current == AgeGroup.GrownUp);
        }

        private void SyncPeople()
        {
            Room.Sync(link.People, link.YourId, link.IsLocked);
            foreach (DraftPlayer player in Room.Players) ApplyVolume(player);
            sideContent.RefreshEmpty();
        }

        private void EndRoom(RoomEnd reason)
        {
            Show(ScreenId.Home);
            Dialog.Show(UiText.RoomEnded, UiText.Ended(reason), null, null, "OK");
        }

        // The room server started a game of Full Moon, or something in it changed.
        private void ShowMoon(MoonView view)
        {
            if (!current.HasTopBar) return;
            if (onlineVillage != null && Current == ScreenId.FullMoon && onlineVillage.View.game == view.game)
            {
                onlineVillage.Take(view);
            }
            else
            {
                // Somebody leaving after the end changes the view once more. That starts nothing.
                if (view.Phase == MoonPhase.Over)
                {
                    LeaveMoon();
                    return;
                }
                Dialog.Hide();
                onlineVillage = new ServerVillage(link, view);
                Room.SetGame(BoardGame.FullMoon);
                Show(ScreenId.FullMoon);
                moonScreen.Follow(onlineVillage);
            }
            if (view.Phase == MoonPhase.Over) onlineVillage = null;
            sideContent.RefreshAudience();
        }

        // The game you still see ended while you were away.
        private void LeaveMoon()
        {
            if (onlineVillage == null) return;
            onlineVillage = null;
            sideContent.RefreshAudience();
            if (Current != ScreenId.FullMoon) return;
            Dialog.Hide();
            Show(ScreenId.Room);
            Toast(UiText.GameEnded);
        }

        /// <summary>Who can read what you write now. In a game of Full Moon that changes with the time of the day.</summary>
        public ChatGroup ChatAudience => onlineVillage?.Audience ?? ChatGroup.Everyone;

        /// <summary>It is night in Full Moon, and you may not talk.</summary>
        public bool IsChatAsleep => onlineVillage != null && onlineVillage.IsAsleep;

        // Something the player has to know for as long as it lasts.
        private string LastingHint => Voice.NeedsTap ? UiText.TapToHear
            : link.Status == RoomStatus.Reconnecting && current.HasTopBar && HasFriends() ? UiText.LostConnection : null;

        private void ShowConnection(RoomStatus status)
        {
            if (LastingHint == UiText.LostConnection) Toast(UiText.LostConnection);
            else if (status == RoomStatus.Open && toast.text == UiText.LostConnection) Toast(UiText.Connected);
        }

        /// <summary>True when somebody else is in the room. Bots do not count.</summary>
        public bool HasFriends()
        {
            foreach (DraftPlayer player in Room.Players)
            {
                if (!player.IsYou && !player.IsBot) return true;
            }
            return false;
        }

        private void ApplyVolume(DraftPlayer player)
        {
            if (!player.IsYou && !player.IsBot) Voice.SetVolume(player.Id, player.IsMutedForMe ? 0f : player.Volume * voiceVolume);
        }

        private void RefreshAge()
        {
            AgeGroup age = AgeAnswer.Current;
            link.SetGrownUp(age == AgeGroup.GrownUp);
            voiceButton.style.display = age == AgeGroup.Under13 ? DisplayStyle.None : DisplayStyle.Flex;
            sideContent.RefreshAge();
        }

        // Says what changed, because voice can also change by itself.
        private void RefreshVoice()
        {
            bool isOn = Voice.State == VoiceState.On;
            if (isOn && lastVoice != VoiceState.On) Toast(Voice.IsMuted ? UiText.VoiceJoinedMuted : UiText.VoiceJoined);
            else if (isOn && Voice.IsMuted != lastMuted) Toast(Voice.IsMuted ? UiText.VoiceMuted : UiText.VoiceUnmuted);
            else if (Voice.State == VoiceState.Off && lastVoice == VoiceState.On) Toast(UiText.VoiceLeft);
            lastVoice = Voice.State;
            lastMuted = Voice.IsMuted;
            if (Voice.NeedsTap) Toast(UiText.TapToHear);
            else if (toast.text == UiText.TapToHear) EndToast();
            if (Room.You != null) RefreshBar();
        }

        private void EndToast()
        {
            string hint = LastingHint;
            if (hint != null) Toast(hint);
            else
            {
                toastLeft = 0f;
                toast.RemoveFromClassList("toast--open");
            }
        }

        private void RefreshBar()
        {
            app.Q<Label>("code").text = RoomCode.Format(Room.Code);
            bool inVoice = Voice.State == VoiceState.On;
            voiceIcon.EnableInClassList("icon-phone-call", !inVoice);
            voiceIcon.EnableInClassList("icon-microphone", inVoice && !Voice.IsMuted);
            voiceIcon.EnableInClassList("icon-microphone-slash", inVoice && Voice.IsMuted);
            voiceButton.EnableInClassList("icon-button--gold", inVoice && !Voice.IsMuted);
            voiceLabel.text = Voice.State == VoiceState.Joining ? UiText.Joining : !inVoice ? UiText.JoinVoice : Voice.IsMuted ? UiText.Muted : UiText.MicOn;
            hangUp.EnableInClassList("hang-up--on", inVoice);
            int talking = 0;
            foreach (DraftPlayer player in Room.Players)
            {
                if (!player.IsYou && player.InVoice) talking++;
            }
            voiceCount.text = talking.ToString();
            voiceCount.style.display = talking > 0 && !inVoice ? DisplayStyle.Flex : DisplayStyle.None;
            // Bots do not read reactions.
            reactButton.EnableInClassList("react--on", HasFriends());
        }

        private void ReadMessage(RoomMessage message)
        {
            string emote = message.Kind == RoomMessageKind.Quick ? UiText.EmoteOf(message.Quick) : null;
            if (emote != null) current.ShowEmote(message.SenderId, emote);
            sideContent.RefreshEmpty();
            if (IsReadingChat || message.Kind == RoomMessageKind.System) return;
            // Under 13, hidden lines stay hidden. Before the age question, the chat asks it.
            if (message.Kind != RoomMessageKind.Hidden || AgeAnswer.Current == AgeGroup.NotAsked) ShowBubble(message, emote);
            if (message.SenderId == link.YourId) return;
            unread++;
            unreadBadge.text = unread > 9 ? "9+" : unread.ToString();
            unreadBadge.style.display = DisplayStyle.Flex;
        }

        private void ShowBubble(RoomMessage message, string emote)
        {
            VisualElement portrait = current.PortraitOf(message.SenderId);
            // An emote is already on the portrait itself.
            if (IsSideOpen || (emote != null && portrait != null)) return;
            DraftPlayer sender = Room.ById(message.SenderId);
            // The reactions hang where a bubble under the chat button would be.
            if (sender == null || (portrait == null && tray.IsOpen)) return;
            string group = UiText.GroupOf(message.Group);
            string heading = portrait != null && group.Length == 0 ? null : (sender.IsYou ? UiText.You : sender.Name) + group;
            bubbles.Say(sender.Id, heading, message.Kind == RoomMessageKind.Hidden ? UiText.OpenToRead : UiText.LineOf(message), emote, portrait ?? chatButton);
        }

        /// <summary>The voice list and the chat share a panel: called when the player changes between them.</summary>
        public void ReadChat()
        {
            if (IsReadingChat) ClearUnread();
        }

        private void ClearUnread()
        {
            unread = 0;
            unreadBadge.style.display = DisplayStyle.None;
        }

        // Esc: closes the top thing, or opens settings when nothing is open.
        private void GoBack()
        {
            if (Dialog.IsOpen)
            {
                Dialog.Cancel();
            }
            else if (settingsPanel.IsOpen) settingsPanel.Hide();
            else if (tray.IsOpen) tray.Hide();
            else if (IsSideOpen && (Fit.IsDrawer || IsInGame)) KeepSideOpen(false);
            else if (Prompt.IsOpen && Prompt.CanDismiss) Prompt.Cancel();
            else settingsPanel.Show();
        }

        // Browsers can refuse to copy. Then the text itself is shown, to type or write down.
        private void Copy(string text, string message) => Page.Copy(text, worked => Toast(worked ? message : UiText.CopyFailed(text)));

        /// <summary>Phones open their own share menu. Everywhere else the link is copied.</summary>
        public void Invite()
        {
            string link = Page.LinkTo(Room.Code);
            if (!Page.CanShare)
            {
                Copy(link, UiText.LinkCopied);
                return;
            }
            Page.Share(UiText.InviteTitle, link, worked => { if (!worked) Copy(link, UiText.LinkCopied); });
        }

        private static string NewCode()
        {
            var code = new char[RoomCode.Length];
            for (int i = 0; i < code.Length; i++) code[i] = RoomCode.Alphabet[UnityEngine.Random.Range(0, RoomCode.Alphabet.Length)];
            return new string(code);
        }

        // Code-placed parts need the sizes of the next layout pass.
        private void RelayoutSoon() => stage.schedule.Execute(() => current?.OnLayoutChanged());

        private Vector2 View() => panel.targetTexture != null
            ? new Vector2(panel.targetTexture.width, panel.targetTexture.height)
            : new Vector2(Screen.width, Screen.height);

        // The part of the window without a notch or rounded corners. A browser page already leaves those out.
        private Rect SafeArea(Vector2 view) => panel.targetTexture != null ? new Rect(Vector2.zero, view) : Screen.safeArea;

        // The window in browser pixels. Phones have 2 or 3 real pixels for each one.
        private Vector2 CssView()
        {
            Vector2 view = View();
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Screen.dpi > 0f) view /= Screen.dpi / 96f;
#endif
            return view;
        }

        private void RefreshProfile()
        {
            Vector2 view = View();
            Rect safe = SafeArea(view);
            if (view == lastView && safe == lastSafe && Mathf.Approximately(interfaceSize, lastInterfaceSize)) return;
            if (view.x < 1f || view.y < 1f) return;
            lastView = view;
            lastSafe = safe;
            lastInterfaceSize = interfaceSize;

            Vector2 css = CssView();
            bool wasDrawer = Fit.IsDrawer;
            Fit = new ScreenFit(css, interfaceSize);
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            panel.scale = Fit.Scale * view.x / css.x;

            // The safe area: our margin, or more where the device has a notch or rounded corners.
            float pixel = 1f / panel.scale;
            float left = Mathf.Max(Fit.Margin, safe.xMin * pixel);
            float right = Mathf.Max(Fit.Margin, (view.x - safe.xMax) * pixel);
            float top = Mathf.Max(Fit.Margin, (view.y - safe.yMax) * pixel);
            float bottom = Mathf.Max(Fit.Margin, safe.yMin * pixel);
            foreach (VisualElement layer in safeLayers)
            {
                layer.style.paddingLeft = left;
                layer.style.paddingRight = right;
                layer.style.paddingTop = top;
                layer.style.paddingBottom = bottom;
            }
            // On an ultrawide screen the stage stays in the middle, and only the background goes on.
            stage.style.maxWidth = Fit.Size.y * MaxShape;
            topBar.style.height = Fit.BarHeight;
            foreach (VisualElement content in atTable) SetPadding(content, Fit.ClothEdge);

            app.EnableInClassList("phone", Fit.IsCompact);
            app.EnableInClassList("desktop", !Fit.IsCompact);
            app.EnableInClassList("upright", Fit.IsUpright);
            app.EnableInClassList("short", Fit.IsShort);
            app.EnableInClassList("drawer", Fit.IsDrawer);
            if (Fit.IsDrawer && !wasDrawer && IsSideOpen) SetSideOpen(false);
            RefreshWidth();
            RelayoutSoon();
        }

        // Chat at the side leaves less width for the screen next to it.
        private void RefreshWidth()
        {
            float width = Mathf.Min(Fit.Size.x, Fit.Size.y * MaxShape) - (IsSideOpen && !Fit.IsDrawer ? ScreenFit.ChatWidth : 0f);
            app.EnableInClassList("narrow", !Fit.IsCompact && width < NarrowWidth);
        }

        private static void SetPadding(VisualElement element, float padding)
        {
            element.style.paddingLeft = element.style.paddingRight = padding;
            element.style.paddingTop = element.style.paddingBottom = padding;
        }
    }
}
