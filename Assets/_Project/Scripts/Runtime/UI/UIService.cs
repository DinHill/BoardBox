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
    /// Chat, voice and friends are real when <see cref="OnlineConfig"/> says so. Alone in the room, the games run on this
    /// device against bots. With friends they follow the room server: an <see cref="OnlineTable"/>, or a village.
    /// Lives on UI/Screens in Game.unity, next to its UIDocument.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class UIService : MonoBehaviour, IGameService, ITickService
    {
        private const float NarrowWidth = 1180f;
        private const float MaxShape = 21f / 9f;
        private const float ToastTime = 3f;
        private const float ToastTop = 68f;
        private const float ToastRow = 44f;
        private const int AskedBuzz = 200;

        // The answer to a tap needs a moment. The next taps do not have to ask again.
        private const float SayHereAgain = 1f;

        // Further behind than this, for example after a pause in the background, the table jumps to where the game is.
        private const int MostMovesBehind = 6;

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
        [SerializeField] private VisualTreeAsset guide;

        private readonly Dictionary<ScreenId, UiScreen> screens = new Dictionary<ScreenId, UiScreen>();
        private PanelSettings panel;
        private VisualElement app;
        private VisualElement stage;
        private VisualElement guideFrame;
        private VisualElement settingsFrame;
        private VisualElement dialogFrame;
        private VisualElement promptFrame;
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
        private OnlineTable table;
        private int shownRevision;
        private string shownSetup;
        private bool hadFriends;
        private bool hasSeenRoom;
        private bool wasHost;
        private bool isAsked;
        private float saidHereAt;
        private VisualElement asleep;
        private SidePanel sideContent;
        private SettingsPanel settingsPanel;
        private GuidePanel guidePanel;
        private VisualElement helpButton;
        private TouchFields touchFields;
        private IRoomLink link;
        private FakeRoomLink pretend;
        private VoiceState lastVoice;
        private bool lastMuted;
        private bool isMicBlocked;
        private float voiceVolume = 1f;
        private bool holdToTalk;
        private int codeRetries;
#if UNITY_WEBGL && !UNITY_EDITOR
        private float reloadAt = float.PositiveInfinity;
#endif
        private bool isRoomWaiting;
        private bool quickAfterProfile;
        private bool browseAfterProfile;
        private bool listOnCreate;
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

        /// <summary>The open rooms of the website. Null in the pretend room.</summary>
        public RoomList OpenRooms { get; private set; }

        /// <summary>Rooms with strangers are for players of 13 and over.</summary>
        public bool HasRoomList => OpenRooms != null && AgeAnswer.Current == AgeGroup.GrownUp;

        /// <summary>The name and avatar this device remembers.</summary>
        public PlayerProfile Profile { get; private set; }

        /// <summary>The choices of the Settings panel, remembered on this device.</summary>
        public DeviceSettings Settings { get; private set; }

        /// <summary>Every sound and the music. Screens say what happened here.</summary>
        public AudioService Sounds { get; private set; }

        /// <summary>The web page around the game.</summary>
        public IBrowserPage Page { get; private set; }
        public DialogView Dialog { get; private set; }

        /// <summary>The game's own questions, over the table only.</summary>
        public DialogView Prompt { get; private set; }

        /// <summary>The numbers of the rules, for the texts that explain them.</summary>
        public GameNumbers Numbers { get; private set; }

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

        /// <summary>True while something you read or write covers the table.</summary>
        public bool IsTableCovered => IsChatOverTable || guidePanel.IsOpen;

        private bool IsInGame => current is GameScreen;

        // Against bots nobody else has to wait, so the game stands still while you read how it works.
        private bool IsStudying => guidePanel.IsOpen && IsInGame && table == null && onlineVillage == null;
        private bool IsReadingChat => IsSideOpen && !sideContent.IsOnVoice;

        /// <summary>One of the screens, for tests and the screenshot tool.</summary>
        public UiScreen ScreenOf(ScreenId id) => screens[id];

        /// <summary>True while a dialog, settings or a text field takes the keyboard.</summary>
        public bool IsBusy => TakesKeys || tookKeys;

        // At a board the arrows point at squares, and D draws a card. Tab always reaches the buttons.
        private bool BelongsToGame(NavigationMoveEvent move) =>
            move.direction is not (NavigationMoveEvent.Direction.Next or NavigationMoveEvent.Direction.Previous)
            && (IsAtBoard || GameInput.DrawPressed && current is GameScreen && !TakesKeys && !Prompt.IsOpen);

        private bool IsAtBoard => current is GameScreen { UsesArrows: true } && !TakesKeys && !Prompt.IsOpen;

        /// <summary>True while a question at the table is open and may be answered with the game's own keys.</summary>
        public bool CanAnswer => Prompt.IsOpen && !TakesKeys;

        private bool TakesKeys => Dialog.IsOpen || settingsPanel.IsOpen || guidePanel.IsOpen || IsTyping;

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
            Sounds = services.Get<AudioService>();
            var store = new PrefsStore();
            Profile = new PlayerProfile(store);
            Settings = new DeviceSettings(store, Page.ReducesMotion, Application.isMobilePlatform);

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
            OpenRooms = new RoomList(online.Server);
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
            touchFields?.Tick(delta);
            link.Tick(delta);
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Time.realtimeSinceStartup >= reloadAt && current.HasTopBar && !Dialog.IsOpen)
            {
                reloadAt = float.PositiveInfinity;
                var actions = new VisualElement();
                actions.AddToClassList("player-actions");
                actions.Add(ActionButton("Retry", "btn--secondary", () =>
                {
                    WebTransport.BoardBoxRetry();
                    reloadAt = Time.realtimeSinceStartup + 10f;
                }));
                actions.Add(ActionButton("Leave", "btn--danger", () => Show(ScreenId.Home)));
                Dialog.Show("Still reconnecting", UiText.ServiceUnavailable,
                    "Reload", WebTransport.BoardBoxReload, "Keep waiting", content: actions);
            }
#endif
            Voice.SetHoldToTalk(holdToTalk, holdToTalk && GameInput.TalkHeld && !IsTyping);
            if (GameInput.ChatPressed && !IsBusy && current.HasTopBar) ToggleChat();
            if (IsSideOpen) sideContent.Tick();
            voiceButton.EnableInClassList("voice-button--speaking", Room.You != null && Room.You.IsSpeaking);
            bubbles.Tick(delta);
            Sounds.IsDucked = Voice.State == VoiceState.On && IsAnyoneSpeaking();
            ShareRoom();
            KeepInStep();
            if (!IsStudying) current.Tick(delta);
            asleep.EnableInClassList("veil--open", IsBotInYourSeat);
            if (toastLeft > 0f && (toastLeft -= delta) <= 0f) EndToast();
        }

        // ---- Moving between screens ----

        public void Show(ScreenId id)
        {
            bubbles.Clear();
            tray.Hide();
            guidePanel.Hide();
            current?.OnHide();
            if (current != null) current.Root.style.display = DisplayStyle.None;
            Current = id;
            current = screens[id];
            current.Root.style.display = DisplayStyle.Flex;
            topBar.style.display = current.HasTopBar ? DisplayStyle.Flex : DisplayStyle.None;
            Sounds.PlayMusic(IsInGame ? MusicId.Game : MusicId.Room);
            if (!current.HasTopBar)
            {
                SetSideOpen(false);
                table = null;
                link.Close();
            }
            else ArrangeChat();
            app.EnableInClassList("app--at-table", current.IsAtTable);
            app.EnableInClassList("app--in-game", IsInGame || id == ScreenId.Results);
            app.EnableInClassList("app--room", id == ScreenId.Room);
            app.EnableInClassList("app--home", id == ScreenId.Home);
            // The name question shows the room it leads to: a refresh there still knows which one was meant.
            bool isOnTheWay = id == ScreenId.Name && isRoomWaiting;
            Page.ShowRoom(current.HasTopBar ? Room.Code : isOnTheWay ? codeToJoin : null);
            current.OnShow();
            Enter(current.Root);
            RelayoutSoon();
            RefreshHelp();
            if (IsInGame && !Settings.KnowsGame(Room.Game.ToString()))
            {
                Toast(GuideText.Hint);
                Settings.KnowGame(Room.Game.ToString());
            }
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
            isRoomWaiting = false;
            Show(ScreenId.Name);
        }

        /// <summary>True while a room waits behind the name screen, for example after a friend's link.</summary>
        public bool IsRoomWaiting => isRoomWaiting;

        /// <summary>True until this device knows the player's name, avatar and age group. That is asked once, before anything else.</summary>
        public bool IsNewHere => !Profile.IsKnown || AgeAnswer.Current == AgeGroup.NotAsked;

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

        internal void JoinListedRoom(string code)
        {
            if (!HasRoomList || IsNewHere) return;
            OpenRoom(code, Profile.Name, Profile.Avatar, isJoining: true, fromList: true);
            Show(ScreenId.Room);
        }

        /// <summary>Remembers the name and avatar, then goes on to the room, or back to the first screen.</summary>
        public void UseProfile(string playerName, string avatar)
        {
            Profile.Save(playerName, avatar);
            if (quickAfterProfile)
            {
                quickAfterProfile = false;
                PlayNow();
            }
            else if (browseAfterProfile)
            {
                browseAfterProfile = false;
                Show(ScreenId.Home);
                ((HomeScreen)current).Browse();
            }
            else if (isRoomWaiting) EnterRoom();
            else Show(ScreenId.Home);
        }

        /// <summary>Remembers the age group, and which kinds of chat go with it.</summary>
        public void UseBirthYear(int year)
        {
            AgeAnswer.Save(AgeAnswer.GroupOf(year, DateTime.Now.Year));
            RefreshAge();
            if (AgeAnswer.Current == AgeGroup.Under13) Toast(UiText.AgeUnder13);
        }

        private void EnterOrAsk()
        {
            isRoomWaiting = true;
            if (IsNewHere) Show(ScreenId.Name);
            else EnterRoom();
        }

        private void EnterRoom()
        {
            if (codeToJoin == null && HasRoomList)
            {
                isRoomWaiting = false;
                Show(ScreenId.Home);
                ChooseAccess(true);
                return;
            }
            OpenChosenRoom(false);
        }

        internal void ChooseAccess(bool creating)
        {
            bool initial = !creating && link.IsListed;
            var menu = new ChoiceMenu<bool>(initial, "access-list");
            var locked = new VisualElement();
            locked.AddToClassList("icon");
            locked.AddToClassList("icon-lock-simple");
            var people = new VisualElement();
            people.AddToClassList("icon");
            people.AddToClassList("icon-users");
            menu.AddOption(false, "Private", UiText.PrivateRoom, locked);
            menu.AddOption(true, "Public", UiText.ListRoom, people);
            string title = creating ? "Create room · " + UiText.GameName(gameToOpen ?? BoardGame.LastCard) : UiText.RoomAccess;
            string ActionLabel() => creating ? menu.Selected ? "Create public room" : "Create private room" : "Save changes";
            menu.Changed += () =>
            {
                Dialog.SetPrimary(ActionLabel());
                Dialog.Refresh();
            };
            Dialog.Show(title, string.Empty, ActionLabel(), () =>
            {
                if (creating) OpenChosenRoom(menu.Selected);
                else SetListed(menu.Selected);
            }, "Cancel", content: menu, canConfirm: () => creating || menu.Selected != initial);
        }

        private void OpenChosenRoom(bool listed)
        {
            OpenRoom(codeToJoin ?? NewCode(), Profile.Name, Profile.Avatar, codeToJoin != null);
            listOnCreate = listed;
            if (gameToOpen.HasValue) Room.SetGame(gameToOpen.Value);
            Show(ScreenId.Room);
        }

        /// <summary>Quick-play links default to Last Card. Home supplies the featured game.</summary>
        public void PlayNow(BoardGame game = BoardGame.LastCard)
        {
            OpenRoom(NewCode(), Profile.Name, Profile.Avatar);
            Room.PreparePractice(game);
            StartGame();
        }

        /// <summary>Starts the game for everyone who is ready.</summary>
        /// <param name="isWithoutThem">The host knows that somebody is not ready. Otherwise they are asked first.</param>
        public void StartGame(bool isWithoutThem = false)
        {
            string reason = WhyNoStart();
            if (!CanStart)
            {
                Toast(reason);
                return;
            }
            if (HasFriends())
            {
                List<DraftPlayer> notReady = Room.NotReady;
                if (notReady.Count > 0 && !isWithoutThem)
                {
                    Dialog.Show(UiText.StartWithout(notReady), UiText.StartWithoutText, UiText.Start, () => StartGame(true), UiText.Wait);
                    return;
                }
                // The answer opens the table for everyone. The roles of Full Moon are secret, so the server plays that one itself.
                if (Room.Game == BoardGame.FullMoon)
                {
                    ShareRoom();
                    link.StartMoon(Room.BotCount, RoomOptions.TalkSeconds[Room.Choice(RoomOptions.TalkTime)]);
                }
                else link.StartTable(Room.ToSetup(), Application.buildGUID);
                return;
            }
            ScreenId screen = ScreenFor(Room.Game);
            Show(screen);
            ((GameScreen)screens[screen]).Begin(Room, (ulong)DateTime.UtcNow.Ticks);
        }

        /// <summary>Empty when you can start the game now, otherwise what it waits for.</summary>
        public string WhyNoStart()
        {
            if (!HasFriends()) return Room.WaitingFor();
            if (!Room.You.IsHost)
            {
                foreach (DraftPlayer player in Room.Players)
                {
                    if (player.IsHost) return UiText.WaitForHost(player.Name);
                }
                return UiText.OnlyHost;
            }
            return link.Status != RoomStatus.Open ? UiText.LostConnection : Room.WaitingFor();
        }

        /// <summary>True when Start works: nothing is missing, or only people who are not ready.</summary>
        public bool CanStart => WhyNoStart().Length == 0 || HasFriends() && Room.You.IsHost && link.Status == RoomStatus.Open && Room.CanStartWithoutThem;

        /// <summary>You want the next game to start, or not yet.</summary>
        public void ToggleReady()
        {
            if (link.Status == RoomStatus.Open) link.SetReady(!Room.You.IsReady);
            else Toast(UiText.LostConnection);
        }

        /// <summary>True when you may change the game, its settings and the seats. Tells you when you may not.</summary>
        public bool MayChangeRoom()
        {
            if (Room.You.IsHost) return true;
            Toast(UiText.OnlyHost);
            return false;
        }

        private static ScreenId ScreenFor(BoardGame game) => game switch
        {
            BoardGame.HomeStretch => ScreenId.HomeStretch,
            BoardGame.BillionStreet => ScreenId.BillionStreet,
            BoardGame.FiveInARow => ScreenId.FiveInARow,
            BoardGame.ShortFuse => ScreenId.ShortFuse,
            BoardGame.FullMoon => ScreenId.FullMoon,
            _ => ScreenId.LastCard
        };

        /// <param name="title">For a game that a team wins. Null to name the winner.</param>
        public void ShowResults(List<ResultLine> lines, string title = null)
        {
            table = null;
            resultsScreen.Fill(lines, title);
            Show(ScreenId.Results);
            // Whoever only watched hears the winner's tune.
            bool hasLost = lines.Exists(line => line.Player.IsYou && line.Place > 1);
            Sounds.Play(hasLost ? SoundId.Lose : SoundId.Win);
        }

        public void ChangeGame()
        {
            Show(ScreenId.Room);
            if (Room.You.IsHost) roomScreen.PickGame();
        }

        /// <summary>Asks before you leave the room. The host can also end only the game.</summary>
        public void AskLeave()
        {
            Button other = null;
            if (table != null && Room.You.IsHost) other = ActionButton(UiText.EndForAll, "btn--secondary", link.StopTable);
            else if (IsInGame && table == null && onlineVillage == null) other = ActionButton(UiText.BackToRoom, "btn--secondary", () => Show(ScreenId.Room));
            Dialog.Show(UiText.LeaveTitle, WhatLeavingDoes(), "Leave", () => Show(ScreenId.Home), "Stay", danger: true, extraAction: other);
        }

        private string WhatLeavingDoes()
        {
            if (!HasFriends()) return IsInGame ? UiText.LeaveBots : UiText.LeaveEmpty;
            bool hasSeat = table != null ? table.YourSeat >= 0 : onlineVillage != null && onlineVillage.View.you >= 0;
            return hasSeat ? UiText.LeaveTable(RoomCode.Format(Room.Code)) : UiText.LeaveText;
        }

        /// <summary>What you can do about another player.</summary>
        public void ShowPlayer(DraftPlayer player)
        {
            var actions = new VisualElement();
            actions.AddToClassList("player-actions");
            actions.Add(ActionButton(player.IsMutedForMe ? "Hear them again" : "Mute for me", "btn--secondary", () => SetMutedForMe(player, !player.IsMutedForMe)));
            if (Room.You.IsHost)
            {
                actions.Add(ActionButton(UiText.MakeHost, "btn--secondary", () => link.MakeHost(player.Id)));
                actions.Add(ActionButton("Kick", "btn--danger", () => link.Kick(player.Id)));
            }
            Dialog.Show(player.Name, string.Empty, null, null, "Close", content: actions);
        }

        // ---- Panels ----

        public void ShowSettings() => settingsPanel.Show();

        internal void BindFullscreen(Button button)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var icon = button.Q(className: "icon");
            WebPage.FullscreenState? previous = null;
            void Refresh()
            {
                if (WebPage.BoardBoxPageFullscreenFailed()) Toast("Your browser blocked the full screen change.");
                var state = WebPage.BoardBoxPageFullscreen();
                if (state == previous) return;
                previous = state;
                button.style.display = state == WebPage.FullscreenState.Unavailable ? DisplayStyle.None : StyleKeyword.Null;
                button.tooltip = state == WebPage.FullscreenState.Fullscreen ? "Exit full screen" :
                    state == WebPage.FullscreenState.HomeScreenHelp ? "Full screen help" : "Full screen";
                if (icon == null) button.text = button.tooltip;
                else icon.MarkDirtyRepaint();
            }
            if (icon != null) icon.generateVisualContent += context =>
            {
                var pen = context.painter2D;
                pen.strokeColor = button.resolvedStyle.color;
                pen.lineWidth = 3.5f;
                pen.lineCap = LineCap.Round;
                pen.BeginPath();
                // Four corners point inward when the next tap will shrink the page.
                bool exit = previous == WebPage.FullscreenState.Fullscreen;
                float corner = exit ? 4 : 12;
                float end = exit ? 12 : 4;
                var center = icon.contentRect.center;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    pen.MoveTo(center + new Vector2(x * corner, y * end));
                    pen.LineTo(center + new Vector2(x * corner, y * corner));
                    pen.LineTo(center + new Vector2(x * end, y * corner));
                }
                pen.Stroke();
            };
            button.clicked += () =>
            {
                if (previous == WebPage.FullscreenState.HomeScreenHelp)
                    Dialog.Show("Play without browser bars", "In Safari, tap Share, then Add to Home Screen. Turn on Open as Web App if shown, tap Add, then open Board Box from your Home Screen.", null, null, "Got it");
                else WebPage.BoardBoxPageToggleFullscreen();
            };
            Refresh();
            // Browser gestures can exit fullscreen independently of either button.
            button.schedule.Execute(() =>
            {
                if (icon == null ? settingsPanel.IsOpen : Current == ScreenId.Home) Refresh();
            }).Every(250);
#else
            button.style.display = DisplayStyle.None;
#endif
        }

        /// <summary>How to play: the game of the room, or on Home every game.</summary>
        public void ShowGuide()
        {
            if (current.HasTopBar) guidePanel.Show(Room.Game, Room);
            else guidePanel.Show(current is HomeScreen home ? home.FeaturedGame : Room.Game, null);
            helpButton.RemoveFromClassList("icon-button--gold");
        }

        // Gold at the first table of a game.
        private void RefreshHelp() => helpButton.EnableInClassList("icon-button--gold", IsInGame && !Settings.KnowsGame(Room.Game.ToString()));

        public void Toast(string text)
        {
            toast.text = text;
            // On an upright screen the other players sit right under the top bar.
            bool isAtPlayers = Fit.IsUpright && !IsSideOpen && current is GameScreen;
            toast.style.marginTop = isAtPlayers ? ((GameScreen)current).FreeRowFor(toast.parent, ToastTop, ToastRow) : StyleKeyword.Null;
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

        /// <summary>The voice button: joins first, then mutes and unmutes. Joining asks for the microphone, on phones too.</summary>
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
                UseBirthYear(int.Parse(year.value));
                if (AgeAnswer.Current == AgeGroup.GrownUp) allowed();
            }, "Cancel", content: year, canConfirm: () => AgeAnswer.IsYear(year.value, DateTime.Now.Year, out _));
            year.schedule.Execute(() => year.Focus());
        }

        /// <summary>Host only: lets strangers find the room on the first screen, or not.</summary>
        public void SetListed(bool listed)
        {
            if (!Room.You.IsHost) Toast(UiText.OnlyHost);
            else if (link.Status != RoomStatus.Open) Toast(UiText.LostConnection);
            else link.SetListed(listed);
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

        public void SetHoldToTalk(bool on) => holdToTalk = on && !Application.isMobilePlatform;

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
#if UNITY_WEBGL && !UNITY_EDITOR
            WebTransport.BoardBoxForgetRooms();
#endif
            Settings.Forget();
            settingsPanel.Load();
            nameScreen.Randomize();
            AgeAnswer.Forget();
            isRoomWaiting = false;
            Show(ScreenId.Name);
            RefreshAge();
            Toast(UiText.Forgotten);
        }

        // ---- Building ----

        private void Build()
        {
            var document = GetComponent<UIDocument>();
            if (document.panelSettings == null || shell == null || home == null || nameEntry == null || room == null
                || lastCard == null || homeStretch == null || billionStreet == null || fiveInARow == null || shortFuse == null || fullMoon == null || results == null || sidePanel == null || settings == null || guide == null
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
            safeLayers = new[] { stage, app.Q("guide"), app.Q("settings"), app.Q("dialog"), app.Q("toast-place"), app.Q("bubbles") };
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
            dialogFrame = app.Q("dialog").Q(className: "dialog");
            promptFrame = app.Q("prompt").Q(className: "dialog");
            asleep = app.Q("asleep");
            sideContent = new SidePanel(this, Place(sidePanel, side));
            Numbers = new GameNumbers(timing, lastCardRules, homeStretchRules, billionStreetRules, shortFuseRules);
            guideFrame = Make(guide);
            guidePanel = new GuidePanel(this, app.Q("guide"), guideFrame);
            helpButton = app.Q("help");
            settingsFrame = Make(settings);
            settingsPanel = new SettingsPanel(this, app.Q("settings"), settingsFrame);
#if UNITY_WEBGL && !UNITY_EDITOR
            touchFields = new TouchFields(app, new WebPageFields(), side.Q<TextField>("entry"));
            touchFields.OnEscape += GoBack;
#endif

            VisualElement holder = app.Q("screen-list");
            screens[ScreenId.Home] = new HomeScreen(this, Place(home, holder), app.Q("spotlight"));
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
            app.Q<Button>("help").clicked += ShowGuide;
            app.Q<Button>("settings-button").clicked += settingsPanel.Show;
            app.Q<Button>("leave").clicked += AskLeave;

            // Focus rings only for people who use the keyboard or a gamepad.
            app.RegisterCallback<KeyDownEvent>(key => { if (key.keyCode == KeyCode.Tab) app.AddToClassList("kbd"); }, TrickleDown.TrickleDown);
            app.RegisterCallback<NavigationMoveEvent>(move =>
            {
                if (BelongsToGame(move))
                {
                    move.StopPropagation();
                    app.panel.focusController.IgnoreEvent(move);
                    // Otherwise Enter would also press the button that had the focus, for example Leave.
                    (app.panel.focusController.focusedElement as VisualElement)?.Blur();
                    app.RemoveFromClassList("kbd");
                    return;
                }
                app.AddToClassList("kbd");
                // Unity's default tab order includes the board behind the dimmed layer.
                if (move.direction is NavigationMoveEvent.Direction.Next or NavigationMoveEvent.Direction.Previous)
                {
                    VisualElement frame = Dialog.IsOpen ? dialogFrame : settingsPanel.IsOpen ? settingsFrame
                        : guidePanel.IsOpen ? guideFrame : Prompt.IsOpen && !IsSideOpen ? promptFrame : null;
                    if (frame == null) return;
                    var ring = new VisualElementFocusRing(frame);
                    var direction = move.direction == NavigationMoveEvent.Direction.Next
                        ? VisualElementFocusChangeDirection.right : VisualElementFocusChangeDirection.left;
                    var currentFocus = app.panel.focusController.focusedElement as VisualElement;
                    if (currentFocus != null && !frame.Contains(currentFocus)) currentFocus = null;
                    app.panel.focusController.IgnoreEvent(move);
                    move.StopImmediatePropagation();
                    ring.GetNextFocusable(currentFocus, direction)?.Focus();
                }
            }, TrickleDown.TrickleDown);
            app.RegisterCallback<NavigationSubmitEvent>(press =>
            {
                // Enter places the mark. It presses a button only for somebody who went there with Tab.
                if (IsAtBoard && !app.ClassListContains("kbd")) press.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            app.RegisterCallback<PointerDownEvent>(_ =>
            {
                app.RemoveFromClassList("kbd");
                Sounds.Unlock();
                ShowSignOfLife();
            }, TrickleDown.TrickleDown);
            app.RegisterCallback<KeyDownEvent>(_ =>
            {
                Sounds.Unlock();
                ShowSignOfLife();
            }, TrickleDown.TrickleDown);
            // A gamepad, and keys that no element has the focus for.
            app.RegisterCallback<NavigationMoveEvent>(_ => ShowSignOfLife(), TrickleDown.TrickleDown);
            app.RegisterCallback<NavigationSubmitEvent>(_ => ShowSignOfLife(), TrickleDown.TrickleDown);
            app.RegisterCallback<ClickEvent>(click => { if (IsButton(click.target as VisualElement)) Sounds.Play(SoundId.Tap); }, TrickleDown.TrickleDown);
            stage.RegisterCallback<GeometryChangedEvent>(_ => current?.OnLayoutChanged());

            Room.OnChanged += RefreshBar;
            link.OnMessage += ReadMessage;
            link.OnSpeakingChanged += Room.SetSpeaking;
            link.OnPeopleChanged += SyncPeople;
            link.OnHostAsked += AskIfHere;
            link.OnNotice += notice => Toast(UiText.Notice(notice));
            link.OnEnded += EndRoom;
            link.OnMoon += ShowMoon;
            link.OnMoonSaid += said => onlineVillage?.Hear(said);
            link.OnMoonOff += LeaveMoon;
            link.OnSetup += setup =>
            {
                shownSetup = JsonUtility.ToJson(setup);
                Room.Follow(setup);
            };
            link.OnTable += ShowTable;
            link.OnTableMove += move => table?.Hear(move);
            link.OnTableSeat += (id, seat, isAway) => table?.SetAway(id, seat, isAway);
            link.OnTableDriver += player => table?.SetDriver(player);
            link.OnTableOff += LeaveTable;
            link.OnStatusChanged += ShowConnection;
            Voice.OnChanged += RefreshVoice;
            Voice.OnProblem += ShowVoiceProblem;
            ClearUnread();
            settingsPanel.Load();
            RefreshAge();
            RefreshProfile();
            // Who is playing comes first, then the games or the room of the friend's link.
            // Show() rewrites the address. Capture one-shot links before opening the profile.
            string launch = Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var address)
                ? address.Query : string.Empty;
            string invitedTo = Page.RoomInAddress;
            Show(IsNewHere ? ScreenId.Name : ScreenId.Home);
            if (invitedTo != null) JoinRoom(invitedTo);
            else if (launch == "?browse")
            {
                if (IsNewHere) browseAfterProfile = true;
                else ((HomeScreen)current).Browse();
            }
            else if (launch == "?quick")
            {
                if (IsNewHere) quickAfterProfile = true;
                else PlayNow();
            }
            else if (launch == "?create") CreateRoom();
            else if (GameFromLink(launch) is BoardGame game) CreateRoom(game);
        }

        public static BoardGame? GameFromLink(string query)
        {
            return query switch
            {
                "?create=last-card" => BoardGame.LastCard,
                "?create=home-stretch" => BoardGame.HomeStretch,
                "?create=billion-street" => BoardGame.BillionStreet,
                "?create=five-in-a-row" => BoardGame.FiveInARow,
                "?create=short-fuse" => BoardGame.ShortFuse,
                "?create=full-moon" => BoardGame.FullMoon,
                _ => null
            };
        }

        private static bool IsButton(VisualElement tapped) =>
            tapped != null && (tapped is Button or SwitchToggle || tapped.GetFirstAncestorOfType<Button>() != null || tapped.GetFirstAncestorOfType<SwitchToggle>() != null);

        private bool IsAnyoneSpeaking()
        {
            foreach (DraftPlayer player in Room.Players)
            {
                if (player.IsSpeaking && !player.IsMutedForMe) return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            if (Voice != null)
            {
                Voice.OnChanged -= RefreshVoice;
                Voice.OnProblem -= ShowVoiceProblem;
                Voice.Leave();
            }
            if (link != null)
            {
                link.OnStatusChanged -= ShowConnection;
                link.OnEnded -= EndRoom;
                link.OnPeopleChanged -= SyncPeople;
            }
            link?.Close();
            OpenRooms?.Close();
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

        internal Button ActionButton(string text, string look, Action action)
        {
            var button = new Button(() => { Dialog.Hide(); action(); }) { text = text };
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList("btn");
            button.AddToClassList(look);
            return button;
        }

        // ---- Details ----

        private void OpenRoom(string code, string playerName, string avatar, bool isJoining = false, bool fromList = false)
        {
            listOnCreate = false;
            shownRevision = -1;
            codeRetries = isJoining ? 0 : 3;
            sideContent.ClearChat();
            sideContent.ShowVoice(false);
            ClearUnread();
            onlineVillage = null;
            table = null;
            shownSetup = null;
            hadFriends = hasSeenRoom = isAsked = false;
            sideContent.RefreshAudience();
            if (pretend == null) Room.Open(code, playerName, avatar);
            link.Open(code, playerName, avatar, AgeAnswer.Current == AgeGroup.GrownUp, isJoining, fromList);
        }

        private void SyncPeople()
        {
            int before = CountPeople();
            Room.Sync(link.People, link.YourId, link.IsLocked);
            int now = CountPeople();
            // Everyone who was here before you is no news.
            if (hasSeenRoom && now != before) Sounds.Play(now > before ? SoundId.Joined : SoundId.Left);
            if (hasSeenRoom) ShowNewHost();
            wasHost = Room.You.IsHost;
            hasSeenRoom = link.IsSettled;
            foreach (DraftPlayer player in Room.Players) ApplyVolume(player);
            sideContent.RefreshEmpty();
            bool hasFriends = HasFriends();
            if (hasFriends && !hadFriends) OfferToPlayTogether();
            hadFriends = hasFriends;
        }

        private void ShowNewHost()
        {
            if (Room.You.IsHost == wasHost) return;
            if (Room.You.IsHost)
            {
                Toast(UiText.YouAreHost);
                return;
            }
            if (isAsked) Dialog.Hide();
            isAsked = false;
            foreach (DraftPlayer player in Room.Players)
            {
                if (player.IsHost) Toast(UiText.IsHostNow(player.Name));
            }
        }

        // ---- Are you still there? ----

        /// <summary>You did nothing for a while, and a bot plays your seat.</summary>
        public bool IsBotInYourSeat => table != null ? table.IsBotInYourSeat && !table.Match.IsOver
            : onlineVillage != null && onlineVillage.View.IsAlive && onlineVillage.View.players[onlineVillage.View.you].away;

        // Your friends wait for you to start the next game.
        private void AskIfHere(string friend, float seconds)
        {
            isAsked = true;
            Sounds.Play(SoundId.YourTurn);
            if (Settings.Vibration) Page.Vibrate(AskedBuzz);
            Dialog.Show(UiText.StillThere, UiText.HostAsked(friend, Mathf.CeilToInt(seconds)), UiText.ImHere, () => { }, null);
        }

        // Any tap or key says that somebody is there.
        private void ShowSignOfLife()
        {
            if (!isAsked && !IsBotInYourSeat || Time.unscaledTime - saidHereAt < SayHereAgain) return;
            saidHereAt = Time.unscaledTime;
            link.SayHere();
            if (isAsked) Dialog.Hide();
            isAsked = false;
        }

        private int CountPeople()
        {
            int count = 0;
            foreach (DraftPlayer player in Room.Players) count += player.IsBot ? 0 : 1;
            return count;
        }

        // The first friend comes while you play against bots, on this device only.
        private void OfferToPlayTogether()
        {
            if (!IsInGame || table != null || onlineVillage != null) return;
            foreach (DraftPlayer player in Room.Players)
            {
                if (player.IsYou || player.IsBot) continue;
                Dialog.Show(UiText.FriendIsHere(player.Name), UiText.PlayTogether, UiText.BackToRoom, () => Show(ScreenId.Room), UiText.KeepPlaying);
                return;
            }
        }

        // The host's room is the one that counts. Everyone else is shown it after every change.
        private void ShareRoom()
        {
            if (Room.Revision == shownRevision || !link.IsSettled || !Room.You.IsHost) return;
            shownRevision = Room.Revision;
            RoomSetup setup = Room.ToSetup();
            string text = JsonUtility.ToJson(setup);
            if (text == shownSetup) return;
            shownSetup = text;
            link.SendSetup(setup);
            if (listOnCreate)
            {
                link.SetListed(true);
                listOnCreate = false;
            }
        }

        // ---- A game with friends ----

        // A game starts for everyone, or it was running already when you came in or came back.
        private void ShowTable(RoomTable news)
        {
            if (!current.HasTopBar) return;
            if (table != null && table.Id == news.id)
            {
                table.CatchUp(news);
                ((GameScreen)current).AskAgain();
                return;
            }
            Dialog.Hide();
            table = new OnlineTable(link, news);
            table.OnSeatChanged += seat => ((GameScreen)current).ShowSeat(seat);
            shownSetup = JsonUtility.ToJson(news.setup);
            Room.Follow(news.setup);
            Show(ScreenFor(Room.Game));
            ((GameScreen)current).Join(Room, table);
            if (news.build != Application.buildGUID) Toast(UiText.OtherVersion);
            else if (table.YourSeat < 0) Toast(UiText.YouWatch);
        }

        private void KeepInStep()
        {
            if (table == null) return;
            if (table.IsGone && !table.Match.IsOver && table.Match.Waiting == 0)
            {
                CloseTable(UiText.GameEnded);
            }
            else if (table.Match.Waiting > MostMovesBehind)
            {
                Prompt.Hide();
                ((GameScreen)current).Join(Room, table);
            }
        }

        private void LeaveTable(bool isStopped)
        {
            if (table == null) return;
            if (isStopped) CloseTable(UiText.HostEnded);
            // The last moves may still have to be shown.
            else table.IsGone = true;
        }

        private void CloseTable(string why)
        {
            table = null;
            Dialog.Hide();
            Show(ScreenId.Room);
            Toast(why);
        }

        private void EndRoom(RoomEnd reason)
        {
            if (reason == RoomEnd.CodeTaken && codeRetries > 0)
            {
                codeRetries--;
                Room.ReplaceCode(NewCode());
                Page.ShowRoom(Room.Code);
                link.Open(Room.Code, Profile.Name, Profile.Avatar, AgeAnswer.Current == AgeGroup.GrownUp);
                return;
            }
            string code = Room.Code;
            BoardGame game = Room.Game;
            Show(ScreenId.Home);
            if (reason == RoomEnd.StaleListing)
            {
                ((HomeScreen)current).Browse();
                Toast(UiText.Ended(reason));
            }
            else if (reason == RoomEnd.NoRoom) ((HomeScreen)current).AskCode(code);
            else if (reason == RoomEnd.CodeTaken)
                Dialog.Show(UiText.RoomEnded, UiText.Ended(reason), "Create again", () => CreateRoom(game), "Close");
            else if (reason == RoomEnd.Full || reason == RoomEnd.Locked)
                Dialog.Show(UiText.RoomEnded, UiText.Ended(reason), "Try again", () => JoinRoom(code), "Close");
            else if (reason == RoomEnd.OpenedElsewhere || reason == RoomEnd.Error)
                Dialog.Show(UiText.RoomEnded, UiText.Ended(reason), reason == RoomEnd.OpenedElsewhere ? "Play here" : "Retry", () => JoinRoom(code), "Close");
            else Dialog.Show(UiText.RoomEnded, UiText.Ended(reason), null, null, "OK");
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
            : link.Status == RoomStatus.Reconnecting && current.HasTopBar ? UiText.LostConnection : null;

        private void ShowConnection(RoomStatus status)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (status == RoomStatus.Reconnecting) reloadAt = Time.realtimeSinceStartup + 10f;
            else
            {
                reloadAt = float.PositiveInfinity;
                if (Dialog.IsShowing(WebTransport.BoardBoxReload)) Dialog.Hide();
            }
#endif
            if (LastingHint == UiText.LostConnection) Toast(UiText.LostConnection);
            else if (status == RoomStatus.Open && toast.text == UiText.LostConnection) Toast(UiText.Connected);
        }

        /// <summary>True when somebody else is in the room. Bots do not count.</summary>
        public bool HasFriends()
        {
            if (pretend != null) return false;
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

        private void ShowVoiceProblem(VoiceProblem problem)
        {
            isMicBlocked = problem == VoiceProblem.NoMicrophone;
            Toast(UiText.Problem(problem));
        }

        // Says what changed, because voice can also change by itself.
        private void RefreshVoice()
        {
            bool isOn = Voice.State == VoiceState.On;
            if (!Voice.IsMuted) isMicBlocked = false;
            if (isOn && lastVoice != VoiceState.On)
            {
                Toast(isMicBlocked ? UiText.Problem(VoiceProblem.NoMicrophone) : holdToTalk ? UiText.HoldVoice : Voice.IsMuted ? UiText.VoiceJoinedMuted : UiText.VoiceJoined);
            }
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
            voiceLabel.text = Voice.State == VoiceState.Joining ? UiText.Joining : !inVoice ? UiText.JoinVoice : holdToTalk ? "Hold V" : Voice.IsMuted ? UiText.Muted : UiText.MicOn;
            hangUp.EnableInClassList("hang-up--on", inVoice);
            app.EnableInClassList("app--in-voice", inVoice);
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
            if (message.Kind != RoomMessageKind.System && message.SenderId != link.YourId) Sounds.Play(SoundId.Chat);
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
            else if (guidePanel.IsOpen) guidePanel.Hide();
            else if (tray.IsOpen) tray.Hide();
            else if (IsSideOpen && (Fit.IsDrawer || IsInGame)) KeepSideOpen(false);
            else if (Prompt.IsOpen && Prompt.CanDismiss) Prompt.Cancel();
            else settingsPanel.Show();
        }

        // Browsers can refuse to copy. Then the text itself is shown, to type or write down.
        private void Copy(string text, string message) => Page.Copy(text, worked => Toast(worked ? message : UiText.CopyFailed(text)));

        /// <summary>Phones open their own share menu. Everywhere else the link is copied, and a QR code brings it to a phone.</summary>
        public void Invite()
        {
            string link = Page.LinkTo(Room.Code);
            if (!Page.CanShare)
            {
                var content = new VisualElement();
                content.AddToClassList("invite");
                content.style.alignItems = Align.Center;
                if (link.Length <= QrCode.MaxLength) content.Add(new QrView(link));
                var code = new Label(RoomCode.Format(Room.Code));
                code.AddToClassList("h2");
                code.AddToClassList("invite__code");
                content.Add(code);
                Page.Copy(link, worked => Dialog.Show(UiText.InviteFriends, worked ? UiText.InviteText : UiText.ScanText, null, null, null, content: content, closeOnly: true));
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
            Vector2 available = Fit.Size - new Vector2(left + right, top + bottom);
            Vector2 guideSize = Fit.GuideSize(available);
            Vector2 settingsSize = Fit.SettingsSize(available);
            guideFrame.style.width = guideSize.x;
            guideFrame.style.height = guideSize.y;
            settingsFrame.style.width = settingsSize.x;
            settingsFrame.style.maxHeight = settingsSize.y;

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
