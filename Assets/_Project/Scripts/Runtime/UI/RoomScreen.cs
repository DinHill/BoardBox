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
        private readonly List<(DraftOption Option, SegmentedChoice Pills)> choices = new List<(DraftOption, SegmentedChoice)>();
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
        private readonly Button askHost;
        private readonly Button changeGame;
        private readonly Label waiting;
        private readonly Label count;
        private readonly VisualElement[] rows;
        private readonly VisualElement listRow = new VisualElement();
        private readonly SwitchToggle listToggle = new SwitchToggle();
        private readonly Label watching = new Label();
        private bool? wasWatching;
        private readonly Label listWhy = new Label();
        private readonly VisualElement guideRow = new VisualElement();
        private readonly Button guideButton = new Button { text = GuideText.Open };
        private readonly List<(DraftOption Option, Label Line)> lines = new List<(DraftOption, Label)>();
        private BoardGame? shownGame;
        private float waitedForHost;
        private string gameIcon;
        private string gameArt;

        public RoomScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            room = ui.Room;
            options = root.Q<ScrollView>("options");
            start = root.Q<Button>("start");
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
            guideRow.AddToClassList("row");
            var newHere = new Label(GuideText.NewHere);
            newHere.AddToClassList("body-text");
            newHere.AddToClassList("option__label");
            guideRow.Add(newHere);
            guideButton.RemoveFromClassList(Button.ussClassName);
            guideButton.AddToClassList("btn");
            guideButton.AddToClassList("room__guide");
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
            var name = new Label(UiText.ShowInList);
            name.AddToClassList("body-text");
            words.Add(name);
            listWhy.AddToClassList("caption");
            listWhy.AddToClassList("option__why");
            words.Add(listWhy);
            listRow.Add(words);
            listRow.Add(listToggle);
            listToggle.OnChanged += on =>
            {
                ui.SetListed(on);
                // It moves when the server says so.
                listToggle.SetWithoutNotify(ui.Link.IsListed);
            };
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
            var list = new VisualElement();
            list.AddToClassList("game-list");
            foreach (BoardGame game in DraftRoom.Games)
            {
                var button = new Button(() =>
                {
                    Ui.Dialog.Hide();
                    if (Ui.Link.People.Count > DraftRoom.SeatsFor(game) + 10)
                        Ui.Toast("Too many people for this game. Only ten can watch.");
                    else room.SetGame(game);
                });
                button.RemoveFromClassList(Button.ussClassName);
                button.AddToClassList("game-choice");
                button.EnableInClassList("game-choice--on", game == room.Game);
                var art = new VisualElement();
                art.AddToClassList("room__game-art");
                art.AddToClassList(ArtClass(game));
                var icon = new VisualElement();
                icon.AddToClassList("icon");
                icon.AddToClassList(IconClass(game));
                art.Add(icon);
                button.Add(art);
                var name = new Label(UiText.GameName(game));
                name.AddToClassList("h3");
                var words = new VisualElement();
                words.AddToClassList("game-choice__words");
                words.Add(name);
                button.Add(words);
                var line = new Label(UiText.GameLine(game).Replace(", ", "\n"));
                line.AddToClassList("caption");
                words.Add(line);
                list.Add(button);
            }
            Ui.Dialog.Show("Change game", string.Empty, null, null, "Cancel", content: list);
        }

        private void Refresh()
        {
            for (int i = 0; i < SeatCount; i++) seats[i].Show(room.AtSeat(i), room.You.IsHost);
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
            waiting.text = reason;
            waiting.style.display = reason.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            bool isReady = room.You.IsReady;
            start.text = isHost ? UiText.Start : isReady ? UiText.NotReady : UiText.Ready;
            start.EnableInClassList("btn--primary", isHost || !isReady);
            start.EnableInClassList("btn--secondary", !isHost && isReady);
            start.EnableInClassList("btn--off", isHost && !Ui.CanStart);

            // Gold until this device has seen how the game works.
            bool isKnown = Ui.Settings.KnowsGame(room.Game.ToString());
            guideButton.EnableInClassList("btn--primary", !isKnown);
            guideButton.EnableInClassList("btn--secondary", isKnown);
            listRow.style.display = Ui.HasRoomList ? DisplayStyle.Flex : DisplayStyle.None;
            listToggle.SetWithoutNotify(Ui.Link.IsListed);
            listToggle.SetEnabled(isHost);
            listWhy.text = room.IsLocked ? UiText.HiddenByLock
                : Ui.Link.IsListed && room.Players.Count >= room.MaxSeats ? UiText.HiddenByCapacity
                : UiText.WhoCanJoin(Ui.Link.IsListed);
            // The room can change a setting by itself, for example when a fourth player makes a race too long.
            foreach ((DraftOption option, SegmentedChoice pills) in choices)
            {
                pills.Select(option.Selected);
                pills.SetEnabled(isHost);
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
            options.Clear();
            choices.Clear();
            switches.Clear();
            lines.Clear();
            watching.AddToClassList("body-text");
            watching.style.whiteSpace = WhiteSpace.Normal;
            options.Add(watching);
            options.Add(guideRow);
            options.Add(listRow);
            if (room.Game == BoardGame.FullMoon)
            {
                deck.AddToClassList("body-text");
                deck.style.whiteSpace = WhiteSpace.Normal;
                options.Add(deck);
            }
            foreach (DraftOption option in room.Options)
            {
                DraftOption current = option;
                var row = new VisualElement();
                row.AddToClassList("option");
                var words = new VisualElement();
                words.AddToClassList("option__label");
                var label = new Label(option.Label);
                label.AddToClassList("body-text");
                words.Add(label);
                var line = new Label();
                line.AddToClassList("caption");
                line.AddToClassList("option__why");
                words.Add(line);
                lines.Add((option, line));
                row.Add(words);
                if (option.Choices != null)
                {
                    row.AddToClassList("option--stacked");
                    var choice = new SegmentedChoice();
                    choice.SetChoices(option.Choices, option.Selected);
                    choice.OnPicked += index =>
                    {
                        room.SetChoice(current, index);
                        // One choice can change another.
                        foreach ((DraftOption other, SegmentedChoice pills) in choices) pills.Select(other.Selected);
                        foreach ((DraftOption other, SwitchToggle toggle) in switches)
                        {
                            toggle.SetWithoutNotify(other.IsOn);
                            toggle.SetEnabled(room.You.IsHost && CanChange(other));
                        }
                        Explain();
                    };
                    choice.SetEnabled(room.You.IsHost);
                    choices.Add((option, choice));
                    row.Add(choice);
                }
                else
                {
                    row.AddToClassList("row");
                    var toggle = new SwitchToggle();
                    toggle.SetWithoutNotify(option.IsOn);
                    toggle.OnChanged += on => room.SetSwitch(current, on);
                    toggle.SetEnabled(room.You.IsHost && CanChange(option));
                    switches.Add((option, toggle));
                    row.Add(toggle);
                }
                options.Add(row);
            }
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
            foreach ((DraftOption option, Label line) in lines) line.text = GuideText.About(option, room.Game, Ui.Numbers);
        }

        private void TapSeat(int seat)
        {
            if (seat >= room.MaxSeats) return;
            DraftPlayer player = room.AtSeat(seat);
            if (player == null)
            {
                if (!room.You.IsHost) Ui.Link.TakeSeat(seat);
                else Ui.Dialog.Show("Empty seat", "Add a bot to this seat?", "Add bot", () => room.AddBot(seat),
                    null, closeOnly: true);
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
                status.text = !taken ? "Empty seat"
                    : who.IsYou ? "You" : who.IsBot ? canChange ? "Remove" : "Bot" : who.IsHost ? "Host" : who.IsReady ? "Ready" : "Not ready";
                if (!taken) return;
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
