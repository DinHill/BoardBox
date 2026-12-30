using static BaseGame.Gameplay.Draft.RoomOptions;
using System.Collections.Generic;
using System.Linq;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.FullMoon;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>Seats, the chosen game and its settings, and Start.</summary>
    public sealed class RoomScreen : UiScreen
    {
        private readonly List<(DraftOption Option, ChoiceMenu<int> Menu)> choices = new();
        private readonly List<(DraftOption Option, SwitchToggle Toggle)> switches = new List<(DraftOption, SwitchToggle)>();
        private const int SeatCount = 8;
        private const int SeatsInRow = 4;

        // A host who only takes a moment is not asked whether they are there.
        private const float AskAfter = 15f;

        private readonly DraftRoom room;
        private readonly SeatTile[] seats = new SeatTile[SeatCount];
        private readonly ScrollView options;
        private readonly Label deck = new Label();
        private readonly Button start;
        private readonly Button fillBots;
        private readonly Button askHost;
        private readonly Button changeGame;
        private readonly Label waiting;
        private readonly Label count;
        private readonly VisualElement[] rows;
        private readonly VisualElement listRow = new VisualElement();
        private readonly Button access = new Button();
        private readonly Label watching = new Label();
        private bool? wasWatching;
        private readonly Label listWhy = new Label();
        private readonly VisualElement guideRow = new VisualElement();
        private readonly Button guideButton = new Button { text = GuideText.Open };
        private readonly List<(DraftOption Option, Label Line)> lines = new List<(DraftOption, Label)>();
        private readonly List<(Label Value, DraftOption[] Settings)> summaries = new();
        private readonly VisualElement settingsGrid = new VisualElement();
        private BoardGame? shownGame;
        private float waitedForHost;
        private string gameIcon;
        private string gameArt;

        public RoomScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            room = ui.Room;
            options = root.Q<ScrollView>("options");
            options.RegisterCallback<GeometryChangedEvent>(e =>
                settingsGrid.EnableInClassList("setup-grid--tall", e.newRect.height >= 470f));
            start = root.Q<Button>("start");
            fillBots = root.Q<Button>("fill-bots");
            fillBots.clicked += () =>
            {
                if (Ui.MayChangeRoom()) room.FillMissingSeats();
            };
            waiting = root.Q<Label>("waiting");
            count = root.Q<Label>("count");

            rows = new[] { root.Q("seats-0"), root.Q("seats-1") };
            for (int i = 0; i < SeatCount; i++)
            {
                int seat = i;
                seats[i] = new SeatTile(seat, () => TapSeat(seat));
                rows[i / SeatsInRow].Add(seats[i]);
            }

            root.Q<Button>("lock").clicked += () => ui.SetLocked(!room.IsLocked);
            changeGame = root.Q<Button>("change-game");
            changeGame.clicked += PickGame;
            start.clicked += () =>
            {
                if (room.You.IsHost) ui.StartGame();
                else ui.ToggleReady();
            };
            askHost = root.Q<Button>("ask-host");
            askHost.clicked += () =>
            {
                waitedForHost = 0f;
                ui.Link.AskHost();
                ShowAsk();
            };

            guideRow.AddToClassList("option");
            guideRow.AddToClassList("room__setup-header");
            guideRow.AddToClassList("row");
            var settingsTitle = new Label("Game settings");
            settingsTitle.AddToClassList("h3");
            settingsTitle.AddToClassList("option__label");
            guideRow.Add(settingsTitle);
            guideButton.RemoveFromClassList(Button.ussClassName);
            guideButton.AddToClassList("btn");
            guideButton.AddToClassList("room__guide");
            guideButton.AddToClassList("btn--secondary");
            guideButton.clicked += () =>
            {
                ui.ShowGuide();
                Refresh();
            };
            guideRow.Add(guideButton);

            listRow.AddToClassList("option");
            listRow.AddToClassList("row");
            var words = new VisualElement();
            words.AddToClassList("option__label");
            var name = new Label("Room access");
            name.AddToClassList("body-text");
            words.Add(name);
            listWhy.AddToClassList("caption");
            listWhy.AddToClassList("option__why");
            words.Add(listWhy);
            listRow.Add(words);
            access.RemoveFromClassList(Button.ussClassName);
            access.AddToClassList("btn");
            access.AddToClassList("btn--secondary");
            access.AddToClassList("room__guide");
            access.clicked += () => ui.ChooseAccess(false);
            listRow.Add(access);
            room.OnChanged += Refresh;
        }

        public override bool HasTopBar => true;
        public override bool IsAtTable => true;
        public override void OnShow()
        {
            waitedForHost = 0f;
            wasWatching = null;
            Refresh();
        }

        public override void Tick(float deltaTime)
        {
            foreach (SeatTile seat in seats) seat.RefreshSpeaking();
            bool isWaiting = !room.You.IsHost && room.You.IsReady;
            waitedForHost = isWaiting ? waitedForHost + deltaTime : 0f;
            ShowAsk();
        }

        private void ShowAsk()
        {
            bool canAsk = waitedForHost >= AskAfter;
            askHost.style.display = canAsk ? DisplayStyle.Flex : DisplayStyle.None;
            askHost.parent.EnableInClassList("room__buttons--two", canAsk);
        }

        public override void ShowEmote(string playerId, string emote)
        {
            DraftPlayer player = room.ById(playerId);
            if (player != null && player.Seat >= 0) seats[player.Seat].ShowEmote(emote);
        }

        public override VisualElement PortraitOf(string playerId)
        {
            DraftPlayer player = room.ById(playerId);
            return player != null && player.Seat >= 0 ? seats[player.Seat].Portrait : null;
        }

        public void PickGame()
        {
            if (!Ui.MayChangeRoom()) return;
            BoardGame initial = room.Game;
            var menu = new ChoiceMenu<BoardGame>(initial, "game-list");
            foreach (BoardGame game in DraftRoom.Games)
            {
                string details = UiText.GameLine(game).Replace(", ", "\n");
                menu.AddOption(game, UiText.GameName(game), details, new GameCover { Game = game });
            }
            var hint = new Label();
            hint.AddToClassList("game-list__hint");
            menu.Add(hint);
            void Preview()
            {
                int capacity = DraftRoom.SeatsFor(menu.Selected);
                hint.text = Ui.Link.People.Count > capacity + 10 ? "Too many people for this game. Only ten can watch."
                    : room.Players.Count(p => p.Seat >= 0) > capacity
                        ? $"Only {capacity} seats. Extra players will watch and extra bots will leave."
                        : menu.Selected == initial ? "Choose another game to switch." : GuideText.Goal(menu.Selected);
                Ui.Dialog.Refresh();
            }
            menu.Changed += Preview;
            Ui.Dialog.Show("Change game", string.Empty, "Switch game", () =>
            {
                if (!Ui.MayChangeRoom()) return;
                if (Ui.Link.People.Count > DraftRoom.SeatsFor(menu.Selected) + 10)
                    Ui.Toast("Too many people for this game. Only ten can watch.");
                else room.SetGame(menu.Selected);
            }, "Cancel", content: menu, canConfirm: () => menu.Selected != initial &&
                Ui.Link.People.Count <= DraftRoom.SeatsFor(menu.Selected) + 10);
            Preview();
        }

        private void Refresh()
        {
            // Keep a six-seat table balanced, with seat order unchanged.
            int firstRow = room.MaxSeats == 6 ? 3 : SeatsInRow;
            if (rows[0].childCount != firstRow)
            {
                if (firstRow == 3) rows[1].Insert(0, seats[3]);
                else rows[0].Add(seats[3]);
            }
            for (int i = 0; i < SeatCount; i++)
            {
                seats[i].style.display = i < room.MaxSeats ? DisplayStyle.Flex : DisplayStyle.None;
                seats[i].Show(room.AtSeat(i), room.You.IsHost);
            }
            // Seats this game does not use are left out, so an empty seat always means "someone can sit here".
            rows[1].style.display = room.MaxSeats > SeatsInRow ? DisplayStyle.Flex : DisplayStyle.None;
            var queue = new List<string>();
            foreach (var person in Ui.Link.People)
            {
                var player = room.ById(person.id);
                if (player != null && player.Seat < 0) queue.Add(player.Name);
            }
            watching.text = "Watching in order: " + string.Join(", ", queue);
            watching.style.display = queue.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            int seated = 0;
            for (int i = 0; i < room.MaxSeats; i++) if (room.AtSeat(i) != null) seated++;
            count.text = UiText.PlayerCount(seated, room.MaxSeats);
            bool nowWatching = room.You.Seat < 0;
            if (Ui.Current == ScreenId.Room && wasWatching != nowWatching && (nowWatching || wasWatching == true))
                Ui.Toast(nowWatching ? "You're watching. The next free seat goes to the first person waiting." : "A seat opened up. You're playing now.");
            wasWatching = nowWatching;

            Root.Q<Label>("game-name").text = UiText.GameName(room.Game);
            Root.Q<Label>("game-line").text = UiText.GameLine(room.Game).Replace(", ", "\n");
            Swap(Root.Q("game-icon"), ref gameIcon, IconClass(room.Game));
            Swap(Root.Q("game-art"), ref gameArt, ArtClass(room.Game));

            Root.Q<Label>("lock-text").text = room.IsLocked ? "Unlock" : "Lock";
            VisualElement lockIcon = Root.Q("lock-icon");
            lockIcon.EnableInClassList("icon-lock-simple", room.IsLocked);
            lockIcon.EnableInClassList("icon-lock-simple-open", !room.IsLocked);

            string reason = Ui.WhyNoStart();
            bool isHost = room.You.IsHost;
            changeGame.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            Root.Q("lock").style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
            int missing = room.MissingPlayers;
            fillBots.style.display = isHost && missing > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            fillBots.text = missing == 1 ? "Add 1 bot" : $"Add {missing} bots";
            waiting.text = reason;
            if (isHost && missing > 0 && Ui.Link.Status == BaseGame.Core.RoomStatus.Open)
                waiting.text = missing == 1 ? "Invite a friend or add a bot to start." : $"Invite friends or add {missing} bots to start.";
            waiting.style.display = waiting.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            bool isReady = room.You.IsReady;
            start.text = isHost ? UiText.Start : isReady ? UiText.NotReady : UiText.Ready;
            start.EnableInClassList("btn--primary", isHost || !isReady);
            start.EnableInClassList("btn--secondary", !isHost && isReady);
            start.SetEnabled(!isHost || missing == 0);
            start.EnableInClassList("btn--off", isHost && missing == 0 && !Ui.CanStart);

            listRow.style.display = Ui.HasRoomList ? DisplayStyle.Flex : DisplayStyle.None;
            access.text = Ui.Link.IsListed ? "Public" : "Private";
            access.SetEnabled(isHost);
            listWhy.text = room.IsLocked ? UiText.HiddenByLock
                : Ui.Link.IsListed && room.Players.Count >= room.MaxSeats ? UiText.HiddenByCapacity
                : UiText.WhoCanJoin(Ui.Link.IsListed);
            // The room can change a setting by itself, for example when a fourth player makes a race too long.
            foreach ((DraftOption option, ChoiceMenu<int> menu) in choices)
            {
                menu.SetWithoutNotify(option.Selected);
                menu.SetEnabled(isHost);
            }
            foreach ((DraftOption option, SwitchToggle toggle) in switches)
            {
                toggle.SetWithoutNotify(option.IsOn);
                toggle.SetEnabled(isHost && CanChange(option));
            }
            if (shownGame != room.Game)
            {
                shownGame = room.Game;
                BuildOptions();
            }
            Explain();
        }

        private void BuildOptions()
        {
            if (Ui.Dialog.IsShowing(FinishEditing)) Ui.Dialog.Hide();
            options.Clear();
            settingsGrid.Clear();
            summaries.Clear();
            choices.Clear();
            switches.Clear();
            lines.Clear();
            watching.AddToClassList("body-text");
            watching.style.whiteSpace = WhiteSpace.Normal;
            options.Add(watching);
            options.Add(guideRow);
            options.scrollOffset = UnityEngine.Vector2.zero;
            settingsGrid.AddToClassList("setup-grid");
            options.Add(settingsGrid);
            options.Add(listRow);
            switch (room.Game)
            {
                case BoardGame.HomeStretch:
                    Group("Race rules", "horse-fill", RuleSet);
                    Group("Horses & dice", "dice-five", Horses, Dice);
                    TimerGroup();
                    Group("Moves & rolls", "footprints-fill", AutoMove, ExtraAfterCapture, ExtraAfterHome);
                    break;
                case BoardGame.LastCard:
                    Group("Game length", "trophy", GameLength);
                    TimerGroup();
                    Group("Draw rules", "cards-three-fill", Stacking, Mix, DrawUntilPlay, NoChallenge);
                    Group("Special plays", "shuffle", DoublePlay, SevenZero, JumpIn);
                    break;
                case BoardGame.BillionStreet:
                    Group("Match type", "buildings-fill", Match);
                    TimerGroup();
                    Group("Instant wins", "trophy", WinBySide, WinByGroups, WinByResorts);
                    Group("Property deals", "arrows-left-right", Trading, Auctions, Buyouts);
                    break;
                case BoardGame.FiveInARow:
                    Group("Bot difficulty", "robot", BotLevel);
                    TimerGroup();
                    Group("Wins needed", "trophy", WinsNeeded);
                    Group("Board rules", "hash-straight-fill", BlockedEnds, Swap2);
                    break;
                case BoardGame.ShortFuse:
                    TimerGroup();
                    Group("Ghost voting", "ghost-fill", Ghosts);
                    break;
                case BoardGame.FullMoon:
                    Group("Talk time", "chat-circle-dots", TalkTime);
                    Group("Village roles", "moon-stars-fill", Seer, Guard, Witch, Hunter, Cupid);
                    deck.AddToClassList("room__deck");
                    deck.style.whiteSpace = WhiteSpace.Normal;
                    options.Add(deck);
                    break;
            }
        }

        private void TimerGroup() => Group("Turn timer", "timer", TurnSpeed);

        private void Group(string title, string icon, params string[] keys)
        {
            var settings = keys.Select(key => room.Options.Single(o => o.Label == key)).ToArray();
            var tile = new Button(() => EditGroup(title, settings)) { name = "setup-" + icon };
            tile.RemoveFromClassList(Button.ussClassName);
            tile.AddToClassList("setup-tile");
            var symbol = new VisualElement { pickingMode = PickingMode.Ignore };
            symbol.AddToClassList("icon");
            symbol.AddToClassList("icon-" + icon);
            symbol.AddToClassList("setup-tile__art");
            symbol.AddToClassList("setup-tile__art--" + settingsGrid.childCount);
            tile.Add(symbol);
            var arrow = new VisualElement { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("icon");
            arrow.AddToClassList("icon-caret-right");
            arrow.AddToClassList("setup-tile__arrow");
            tile.Add(arrow);
            var heading = new Label(title) { pickingMode = PickingMode.Ignore };
            heading.AddToClassList("setup-tile__heading");
            tile.Add(heading);
            var value = new Label { pickingMode = PickingMode.Ignore };
            value.AddToClassList("setup-tile__value");
            tile.Add(value);
            summaries.Add((value, settings));
            settingsGrid.Add(tile);
        }

        private string Summary(DraftOption[] settings)
        {
            DraftOption first = settings[0];
            if (first.Label == TurnSpeed)
            {
                int seconds = Ui.Numbers.TurnSeconds(room.Game, (BaseGame.Data.TurnSpeed)first.Selected);
                return seconds == 0 ? "No limit" : seconds + " sec";
            }
            if (first.Label == Horses)
                return first.Choices[first.Selected] + " horses · " + settings[1].Choices[settings[1].Selected];
            if (first.Label == WinsNeeded) return "First to " + first.Choices[first.Selected];
            if (first.Choices != null) return first.Choices[first.Selected];
            if (settings.Length == 1) return first.IsOn ? "On" : "Off";
            int active = settings.Count(o => o.IsOn);
            if (active == 0) return "All off";
            if (active == settings.Length) return "All on";
            if (active == 1)
            {
                string key = settings.First(o => o.IsOn).Label;
                if (key == AutoMove) return "Auto-move";
                if (key.Length <= 12) return key;
            }
            return active + " of " + settings.Length + " on";
        }

        // Room options are live. Done, Back and the close button all keep changes.
        private void FinishEditing()
        {
            choices.Clear();
            switches.Clear();
            lines.Clear();
        }

        private void EditGroup(string title, DraftOption[] settings)
        {
            choices.Clear();
            switches.Clear();
            lines.Clear();
            var detail = new VisualElement();
            detail.AddToClassList("setup-detail");
            foreach (DraftOption option in settings)
            {
                if (option.Choices != null)
                {
                    if (settings.Length > 1)
                    {
                        var heading = new Label(option.Label == Horses ? "Horses per player" : "Dice per turn");
                        heading.AddToClassList("h3");
                        detail.Add(heading);
                    }
                    var menu = new ChoiceMenu<int>(option.Selected, "setup-choices");
                    if (settings.Length > 1) menu.AddToClassList("setup-choices--pair");
                    for (int i = 0; i < option.Choices.Length; i++)
                    {
                        var preview = new DraftOption { Label = option.Label, Selected = i, Choices = option.Choices };
                        string caption = GuideText.About(preview, room.Game, Ui.Numbers);
                        string name = option.Choices[i];
                        if (option.Label == Horses)
                        {
                            name += " horses";
                            caption = i == 0 ? "Full race" : "Short race";
                        }
                        if (option.Label == Dice) caption = i == 0 ? "One move" : "Move once per die";
                        if (option.Label == WinsNeeded) name = "First to " + name;
                        if (option.Label == TalkTime) caption = "Discussion before each vote";
                        menu.AddOption(i, name, caption, Picture(option.Label, i));
                    }
                    menu.Changed += () =>
                    {
                        room.SetChoice(option, menu.Selected);
                        Explain();
                    };
                    menu.SetEnabled(room.You.IsHost);
                    choices.Add((option, menu));
                    detail.Add(menu);
                    continue;
                }

                var row = new VisualElement();
                row.AddToClassList("option");
                row.AddToClassList("row");
                var words = new VisualElement();
                words.AddToClassList("option__label");
                words.AddToClassList("grow");
                var label = new Label(option.Label switch
                {
                    Mix => "Mix +2 and +4 cards",
                    AutoMove => "Automatic moves",
                    ExtraAfterCapture => "Capture bonus",
                    ExtraAfterHome => "Home bonus",
                    Ghosts => "Eliminated players vote",
                    Trading => "Trading",
                    _ => option.Label
                });
                label.AddToClassList("body-text");
                words.Add(label);
                var line = new Label();
                line.AddToClassList("caption");
                line.AddToClassList("option__why");
                words.Add(line);
                lines.Add((option, line));
                var art = Picture(option.Label, 0);
                row.Add(art);
                row.Add(words);
                var toggle = new SwitchToggle();
                toggle.SetWithoutNotify(option.IsOn);
                toggle.OnChanged += on => { room.SetSwitch(option, on); Explain(); };
                toggle.SetEnabled(room.You.IsHost && CanChange(option));
                switches.Add((option, toggle));
                words.RegisterCallback<ClickEvent>(_ => toggle.Toggle());
                row.Add(toggle);
                detail.Add(row);
            }
            Explain();
            Ui.Dialog.Show(title, room.You.IsHost ? string.Empty : "Only the host can change these settings.",
                "Done", FinishEditing, null, content: detail, closeOnly: true, onSecondary: FinishEditing);
        }

        private static VisualElement Picture(string key, int index)
        {
            if (key == Horses)
            {
                var pieces = new VisualElement { pickingMode = PickingMode.Ignore };
                pieces.AddToClassList("guide-art");
                pieces.AddToClassList("setup-horses");
                int count = index == 0 ? 4 : 2;
                for (int i = 0; i < count; i++) pieces.Add(new HorseView());
                return pieces;
            }
            GuidePicture picture = key switch
            {
                AutoMove => GuidePicture.Horse,
                Dice => index == 0 ? GuidePicture.Die : GuidePicture.Dice,
                RuleSet => index == 0 ? GuidePicture.Star : GuidePicture.Home,
                ExtraAfterCapture => GuidePicture.Sent,
                ExtraAfterHome => GuidePicture.Home,
                Stacking or Mix or NoChallenge => GuidePicture.CardWild,
                DoublePlay or JumpIn => GuidePicture.CardOne,
                SevenZero => GuidePicture.CardSeven,
                DrawUntilPlay or GameLength => GuidePicture.CardBack,
                Seer => GuidePicture.Seer,
                Witch => GuidePicture.Witch,
                Guard => GuidePicture.Guard,
                Hunter => GuidePicture.Hunter,
                Cupid => GuidePicture.Cupid,
                TalkTime => GuidePicture.Talk,
                Match or Buyouts => GuidePicture.Buy,
                Auctions => GuidePicture.Coin,
                Trading or Swap2 => GuidePicture.Swap,
                BlockedEnds => GuidePicture.Blocked,
                Ghosts => GuidePicture.Firecracker,
                BotLevel => GuidePicture.Cross,
                _ => GuidePicture.Trophy
            };
            if (key != TurnSpeed) return new GuideArt(picture);
            var clock = new VisualElement { pickingMode = PickingMode.Ignore };
            clock.AddToClassList("icon");
            clock.AddToClassList(index == 3 ? "icon-prohibit" : "icon-timer");
            clock.AddToClassList("setup-clock");
            return clock;
        }

        private bool CanChange(DraftOption option) =>
            option.Label != RoomOptions.Trading || Ui.Room.Choice(RoomOptions.Match) == 1;

        // One line under every setting. It follows the choice.
        private void Explain()
        {
            if (room.Game == BoardGame.FullMoon)
            {
                int seats = 0;
                foreach (DraftPlayer player in room.Players) if (player.Seat >= 0) seats++;
                int count = System.Math.Max(seats, room.Deck.Minimum);
                var roles = MoonGame.RolesFor(count, room.Deck);
                int villagers = roles.Count(role => role == MoonRole.Villager);
                var cards = new List<string> { roles.Count(role => role == MoonRole.Wolf) == 1 ? "1 wolf" : "2 wolves" };
                if (roles.Contains(MoonRole.Seer)) cards.Add("1 seer");
                if (roles.Contains(MoonRole.Guard)) cards.Add("1 guard");
                if (roles.Contains(MoonRole.Witch)) cards.Add("1 witch");
                if (roles.Contains(MoonRole.Hunter)) cards.Add("1 hunter");
                if (roles.Contains(MoonRole.Cupid)) cards.Add("1 cupid");
                cards.Add(villagers + (villagers == 1 ? " villager" : " villagers"));
                string opening = room.Deck.StartsWithTalk(count) ? "Discussion first" : room.Deck.QuietOpening(count) ? "Quiet first night" : "Attack on night one";
                deck.text = (seats < count ? "Deck needs " : "Secret deal for ") + count + " players\n" + string.Join(" · ", cards) + "\n" + opening;
            }
            foreach (var summary in summaries) summary.Value.text = Summary(summary.Settings);
            foreach ((DraftOption option, Label line) in lines) line.text = GuideText.About(option, room.Game, Ui.Numbers);
        }

        private void TapSeat(int seat)
        {
            if (seat >= room.MaxSeats) return;
            DraftPlayer player = room.AtSeat(seat);
            if (player == null)
            {
                if (room.You.IsHost) room.AddBot(seat);
                else Ui.Link.TakeSeat(seat);
                return;
            }
            if (player.IsBot)
            {
                if (!Ui.MayChangeRoom()) return;
                room.Remove(player);
            }
            else if (!player.IsYou) Ui.ShowPlayer(player);
        }

        internal static string IconClass(BoardGame game) => game switch
        {
            BoardGame.HomeStretch => "icon-horse-fill",
            BoardGame.BillionStreet => "icon-buildings-fill",
            BoardGame.FiveInARow => "icon-hash-straight-fill",
            BoardGame.ShortFuse => "icon-bomb-fill",
            BoardGame.FullMoon => "icon-moon-stars-fill",
            _ => "icon-cards-three-fill"
        };

        internal static string ArtClass(BoardGame game) => game switch
        {
            BoardGame.HomeStretch => "game-tile__art--green",
            BoardGame.BillionStreet => "game-tile__art--blue",
            BoardGame.FiveInARow => "game-tile__art--teal",
            BoardGame.ShortFuse => "game-tile__art--orange",
            BoardGame.FullMoon => "game-tile__art--purple",
            _ => "game-tile__art--red"
        };

        private static void Swap(VisualElement element, ref string current, string next)
        {
            if (current == next) return;
            if (current != null) element.RemoveFromClassList(current);
            current = next;
            element.AddToClassList(next);
        }

        /// <summary>One seat in the room: a person, a bot or an empty chair.</summary>
        private sealed class SeatTile : Button
        {
            private readonly int seat;
            private readonly AvatarView avatar = new AvatarView();
            private readonly Label playerName = new Label();
            private readonly Label status = new Label();
            private readonly VisualElement crown = new VisualElement();
            private readonly VisualElement tick = new VisualElement();
            private readonly VisualElement voice = new VisualElement();
            private readonly VisualElement plus = new VisualElement();
            private readonly DashedLine edge = new DashedLine();
            private DraftPlayer player;

            public SeatTile(int seat, System.Action tapped) : base(tapped)
            {
                this.seat = seat;
                RemoveFromClassList(ussClassName);
                AddToClassList("seat-tile");
                playerName.AddToClassList("seat-tile__name");
                status.AddToClassList("seat-tile__status");
                edge.AddToClassList("seat-tile__edge");
                Add(edge);
                AddIcon(plus, "icon-user-plus", "seat-tile__plus");
                Add(avatar);
                AddIcon(crown, "icon-crown", "seat-tile__crown");
                AddIcon(tick, "icon-check", "seat-tile__tick");
                Add(playerName);
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.AddToClassList("row");
                line.Add(status);
                Add(line);
                AddIcon(voice, "icon-microphone", "seat-tile__voice");
                line.Add(voice);
            }

            /// <param name="canChange">You are the host, so a tap adds or removes a bot.</param>
            public void Show(DraftPlayer who, bool canChange)
            {
                player = who;
                bool taken = who != null;
                EnableInClassList("seat-tile--empty", !taken);
                Toggle(avatar, taken);
                Toggle(edge, !taken);
                Toggle(plus, !taken && canChange);
                Toggle(crown, taken && who.IsHost);
                Toggle(tick, taken && who.IsReady && !who.IsHost);
                Toggle(voice, taken && who.InVoice);
                playerName.text = taken ? who.Name : canChange ? "Add bot" : "Sit here";
                Toggle(playerName, true);
                Toggle(status, taken);
                if (!taken) return;
                status.text = who.IsYou ? "You" : who.IsBot ? canChange ? "Remove" : "Bot" : who.IsHost ? "Host" : who.IsReady ? "Ready" : "Not ready";
                avatar.Avatar = who.Avatar;
                avatar.Seat = seat;
                bool silent = who.IsMuted || who.IsMutedForMe;
                voice.EnableInClassList("icon-microphone-slash", silent);
                voice.EnableInClassList("icon-microphone", !silent);
                RefreshSpeaking();
            }

            public void RefreshSpeaking() => avatar.Speaking = player != null && player.IsSpeaking && !player.IsMutedForMe;
            public VisualElement Portrait => avatar;
            public void ShowEmote(string emote) => avatar.ShowEmote(emote);

            private void AddIcon(VisualElement icon, string iconClass, string placeClass)
            {
                icon.pickingMode = PickingMode.Ignore;
                icon.AddToClassList("icon");
                icon.AddToClassList(iconClass);
                icon.AddToClassList(placeClass);
                Add(icon);
            }

            private static void Toggle(VisualElement element, bool on) => element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
