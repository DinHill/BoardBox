using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.FullMoon;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// The village of Full Moon: everyone round it, and in the middle the time of the day, what there is to do and what
    /// was said. It shows a <see cref="MoonView"/>, so it cannot give away what the player may not know.
    /// </summary>
    public sealed class FullMoonScreen : GameScreen
    {
        private const int LogLines = 9;
        private const int HurrySeconds = 5;
        private const float OverPause = 3.5f;

        // The morning is heard first, and then who is gone.
        private const float OutPause = 0.6f;
        private const float LargestCard = 240f;
        private const float SmallestCard = 70f;

        private readonly VillageLayout layout = new VillageLayout();
        private readonly EffectsLayer effects = new EffectsLayer();
        private readonly ShoutLabel shout = new ShoutLabel();
        private readonly VisualElement area;
        private readonly VisualElement village;
        private readonly VisualElement middle;
        private readonly VisualElement log;
        private readonly VisualElement yourRole;
        private readonly VisualElement yourRoleIcon;
        private readonly VisualElement buttons;
        private readonly VillageSky sky;
        private readonly RoleCardView card;
        private readonly Label title;
        private readonly Label time;
        private readonly Label line;
        private readonly Label yourRoleName;
        private readonly Button seer;
        private readonly Button skipTalk;
        private readonly Button voteNow;
        private readonly Button skip;
        private readonly VisualElement about = new VisualElement();
        private readonly List<DraftPlayer> seated = new List<DraftPlayer>();
        private readonly Queue<Label> lines = new Queue<Label>();
        private readonly List<string> voters = new List<string>();
        private readonly HashSet<(MoonLine, int)> saidToday = new HashSet<(MoonLine, int)>();
        private IVillage game;
        private MoonPhase shownPhase;
        private int shownDay;
        private int shownTime = -1;
        private int asking = MoonGame.None;
        private int aimed = MoonGame.None;
        private string roleIcon;
        private float overTimer;
        private float untilOut;
        private int outSeat = -1;

        public FullMoonScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            area = root.Q("area");
            village = root.Q("village");
            middle = root.Q("middle");
            log = root.Q("log");
            yourRole = root.Q("your-role");
            yourRoleIcon = root.Q("your-role-icon");
            yourRoleName = root.Q<Label>("your-role-name");
            buttons = root.Q("buttons");
            sky = root.Q<VillageSky>("sky");
            card = root.Q<RoleCardView>("card");
            title = root.Q<Label>("title");
            time = root.Q<Label>("time");
            line = root.Q<Label>("line");
            line.enableRichText = false;
            seer = root.Q<Button>("seer");
            skipTalk = root.Q<Button>("skip-talk");
            voteNow = root.Q<Button>("vote-now");
            skip = root.Q<Button>("skip");

            VisualElement players = root.Q("players");
            for (int place = 0; place < VillageLayout.MaxPlayers; place++)
            {
                var plate = new PlayerPlate(null);
                plate.AddToClassList("plate--opponent");
                plate.AddToClassList("plate--villager");
                plate.SetSecond(string.Empty);
                Plates.Add(plate);
                players.Add(plate);
            }
            for (int i = 0; i < LogLines; i++)
            {
                var text = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
                text.AddToClassList("village__said");
                lines.Enqueue(text);
                log.Add(text);
            }
            VisualElement front = root.Q("effects");
            front.Add(effects);
            front.Add(shout);
            MakeAbout();

            seer.clicked += () => Say(MoonLine.Seer, MoonGame.None);
            skipTalk.clicked += () => Say(MoonLine.Skip, MoonGame.None);
            voteNow.clicked += () => game?.WantVote();
            skip.clicked += () => game?.Pick(View.Phase == MoonPhase.Potions ? MoonGame.Heal : MoonGame.Skip);
            area.RegisterCallback<GeometryChangedEvent>(_ => OnLayoutChanged());
            middle.RegisterCallback<GeometryChangedEvent>(_ => FitCard());
        }

        /// <summary>The running game. Null before the first one.</summary>
        public IVillage Game => game;

        private MoonView View => game.View;

        /// <summary>Practice against bots. A game with real people comes in through <see cref="Follow"/>.</summary>
        public override void Begin(DraftRoom room, ulong seed)
        {
            TakeSeats(room);
            Follow(new PracticeVillage(Players, Ui.Timing, RoomOptions.TalkSeconds[room.Choice(RoomOptions.TalkTime)], seed,
                deck: room.Deck));
        }

        /// <summary>Shows a game from its start, or from wherever it is when somebody comes in later.</summary>
        public void Follow(IVillage village)
        {
            if (game != null)
            {
                game.OnChanged -= Refresh;
                game.OnSaid -= ShowSaid;
            }
            game = village;
            game.OnChanged += Refresh;
            game.OnSaid += ShowSaid;
            overTimer = 0f;
            shownDay = 0;
            shownTime = -1;
            asking = MoonGame.None;
            saidToday.Clear();
            effects.Stop();
            ClearLog();
            sky.Show(View.Phase, atOnce: true);
            SeatVillage();
            Refresh();
            OnLayoutChanged();
        }

        public override void Tick(float deltaTime)
        {
            if (game == null) return;
            game.Tick(deltaTime);
            sky.Tick(deltaTime);
            if (outSeat >= 0 && (UiMotion.Reduced || (untilOut -= deltaTime) <= 0f))
            {
                PlayerPlate plate = Plates[outSeat];
                Sound(SoundId.Capture);
                plate.Shake();
                effects.Pop(effects.CentreOf(plate.Portrait), layout.Avatar, UiPalette.Danger, UiPalette.Gold);
                if (outSeat == View.you && Ui.Settings.Vibration) Ui.Page.Vibrate(200);
                outSeat = -1;
            }
            ShowLive(MoonGame.None, 0f);
            ShowTime();
            // Not at night: people in the same room would hear who has something to do then.
            CountDown(View.IsAlive && View.Phase is MoonPhase.Vote or MoonPhase.Talk ? game.TimeLeft : -1f);
            if (overTimer > 0f && (overTimer -= deltaTime) <= 0f)
            {
                ShowResults();
                return;
            }
            if (!Ui.IsBusy && !Ui.Prompt.IsOpen) ReadKeys();
        }

        public override void OnLayoutChanged()
        {
            Vector2 size = SizeOf(area);
            if (size == Vector2.zero || game == null) return;
            layout.Compute(size, View.players.Length, Ui.Fit.IsCompact);
            for (int seat = 0; seat < layout.PlayerCount; seat++)
            {
                Place(Plates[seat], layout.Players[seat]);
                Plates[seat].SetAvatarSize(layout.Avatar);
            }
            Place(village, layout.Village);
            shout.style.left = layout.Village.center.x;
            shout.style.top = layout.Village.center.y;
        }

        // The card takes the height the text and the buttons leave.
        private void FitCard()
        {
            float room = middle.resolvedStyle.height;
            if (!float.IsNaN(room)) card.SetHeight(Mathf.Clamp(room - 8f, SmallestCard, LargestCard));
        }

        // ---- The players ----

        // People keep their place in the room's list, with voice and mute. Bots get a stand-in.
        private void SeatVillage()
        {
            seated.Clear();
            for (int seat = 0; seat < View.players.Length; seat++)
            {
                MoonSeatView shown = View.players[seat];
                DraftPlayer known = Ui.Room.ById(shown.id);
                seated.Add(known ?? new DraftPlayer { Id = shown.id, Name = shown.name, Avatar = shown.avatar, Seat = seat, IsBot = shown.bot });
            }
            SetPlayers(seated);
            for (int seat = 0; seat < seated.Count; seat++) Plates[seat].Show(seated[seat], seat);
        }

        // Somebody who left and came back is a new person in the room's list.
        private void KeepPeople()
        {
            bool changed = false;
            for (int seat = 0; seat < seated.Count; seat++)
            {
                DraftPlayer known = Ui.Room.ById(View.players[seat].id);
                if (known == null) seated[seat].IsSpeaking = false;
                if (known == null || known == seated[seat]) continue;
                seated[seat] = known;
                changed = true;
            }
            if (!changed) return;
            SetPlayers(seated);
            for (int seat = 0; seat < seated.Count; seat++) Plates[seat].Show(seated[seat], seat);
        }

        private string NameOf(int seat) => seat == View.you ? "You" : View.players[seat].name;

        private void Refresh()
        {
            MoonView view = View;
            bool isNew = view.Phase != shownPhase || view.day != shownDay;
            KeepPeople();
            if (isNew) StartPhase(view);
            for (int seat = 0; seat < view.players.Length; seat++) ShowSeat(view, seat);

            MoonRole yours = view.YourRole;
            yourRole.style.display = view.IsWatching || view.Phase == MoonPhase.Roles ? DisplayStyle.None : DisplayStyle.Flex;
            yourRoleName.text = !view.IsWatching && !view.IsAlive ? UiText.Out : UiText.RoleName(yours);
            Swap(view.IsWatching || view.IsAlive ? RoleCardView.IconOf(yours) : "icon-ghost-fill");
            title.text = UiText.MoonTitle(view.Phase, view.day);
            // Only count the public ready flags. Never reveal progress at night.
            if (view.Phase == MoonPhase.Vote)
            {
                int voted = 0, alive = 0;
                foreach (MoonSeatView seat in view.players)
                {
                    if (!seat.alive) continue;
                    alive++;
                    if (seat.done) voted++;
                }
                title.text += " · " + voted + "/" + alive;
            }
            line.text = aimed < 0 ? UiText.MoonNews(view, NameOf) : view.Phase == MoonPhase.Night
                ? UiText.CheckThem(NameOf(aimed)) : "Tap " + NameOf(aimed) + " again to " + (view.Phase == MoonPhase.Shot ? "shoot" : "poison");
            ShowMiddle(view);

            bool canTalk = view.Phase == MoonPhase.Talk && view.IsAlive;
            Toggle(seer, canTalk && Ui.Room.IsOn(RoomOptions.Seer));
            Toggle(skipTalk, canTalk);
            Toggle(voteNow, canTalk);
            seer.EnableInClassList("btn--off", saidToday.Contains((MoonLine.Seer, MoonGame.None)));
            skipTalk.EnableInClassList("btn--off", saidToday.Contains((MoonLine.Skip, MoonGame.None)));
            voteNow.EnableInClassList("btn--off", canTalk && view.players[view.you].done);
            Toggle(skip, view.canHeal || (view.Phase == MoonPhase.Vote && view.IsAlive));
            skip.EnableInClassList("btn--off", view.YourPick == MoonGame.Skip);
            skip.text = view.canHeal ? "Heal" : view.YourPick == MoonGame.Skip ? "Skipped" : "Skip";
            Toggle(buttons, view.canHeal || (view.IsAlive && view.Phase is MoonPhase.Talk or MoonPhase.Vote));
            if (asking >= 0 && (!canTalk || !view.IsLiving(asking))) CloseAbout();
        }

        private void ShowSeat(MoonView view, int seat)
        {
            int target = seat;
            PlayerPlate plate = Plates[seat];
            MoonSeatView shown = view.players[seat];
            plate.EnableInClassList("plate--out", !shown.alive && view.Phase != MoonPhase.Over);
            plate.EnableInClassList("plate--picked", (view.IsAlive || view.Phase == MoonPhase.Shot) && (view.YourPick == seat || aimed == seat));
            plate.SetSecond(SecondLine(view, seat));
            string shownName = NameOf(seat);
            if (view.CanPick(seat)) plate.SetTap(shownName, () => Choose(target));
            else if (view.Phase == MoonPhase.Talk && view.IsAlive && seat != view.you && shown.alive) plate.SetTap(shownName, () => AskAbout(target));
            else plate.SetTap(null, null);
        }

        // What the seer learns cannot be taken back, so the first tap only points.
        private void Choose(int seat)
        {
            bool isFinal = View.Phase is MoonPhase.Potions or MoonPhase.Shot || (View.Phase == MoonPhase.Night && View.YourRole == MoonRole.Seer);
            if (isFinal && aimed != seat)
            {
                aimed = seat;
                Refresh();
                return;
            }
            aimed = MoonGame.None;
            game.Pick(seat);
        }

        // The most useful thing you may know about somebody now.
        private static string SecondLine(MoonView view, int seat)
        {
            MoonSeatView shown = view.players[seat];
            if (seat == view.partner && shown.alive && view.Phase != MoonPhase.Over) return "Your love";
            if (view.Phase == MoonPhase.Match && System.Array.IndexOf(view.lovers, seat) >= 0) return "Linked";
            if (view.Phase == MoonPhase.Potions && seat == view.victim) return "Attacked";
            if (view.Phase == MoonPhase.Verdict)
            {
                int votes = 0;
                foreach (MoonSeatView other in view.players) votes += other.pick == seat ? 1 : 0;
                if (votes > 0) return UiText.Votes(votes);
            }
            if (view.Phase == MoonPhase.Night && view.YourRole == MoonRole.Wolf && view.IsAlive)
            {
                int hunters = 0;
                foreach (MoonSeatView other in view.players) hunters += other.pick == seat ? 1 : 0;
                if (hunters > 0) return UiText.Hunted(hunters);
            }
            if (!shown.alive || view.Phase == MoonPhase.Over) return UiText.RoleName(shown.Role);
            if (view.Phase == MoonPhase.Vote && shown.done) return UiText.Voted;
            if (view.Phase == MoonPhase.Talk && shown.done) return UiText.WantsVote;
            if (seat != view.you && shown.Role != MoonRole.Unknown) return UiText.RoleName(shown.Role);
            if (shown.found.Length > 0) return shown.found == "wolf" ? UiText.RoleName(MoonRole.Wolf) : UiText.NotWolf;
            if (view.IsAlive && view.guarded == seat) return UiText.ProtectedLastNight;
            return shown.away ? UiText.BotPlays : string.Empty;
        }

        // ---- The village ----

        private void StartPhase(MoonView view)
        {
            outSeat = -1;
            bool isFirst = shownDay == 0;
            shownPhase = view.Phase;
            shownDay = view.day;
            shownTime = -1;
            aimed = MoonGame.None;
            sky.Show(view.Phase);
            if (view.Phase == MoonPhase.Night) Sound(SoundId.Night);
            else if (view.Phase == MoonPhase.Morning) Sound(SoundId.Day);
            else if (view.Phase == MoonPhase.Vote) Sound(SoundId.Vote);
            if (view.Phase == MoonPhase.Talk)
            {
                ClearLog();
                saidToday.Clear();
            }
            else if (view.Phase == MoonPhase.Verdict) ShowVotes(view);
            if (view.Phase == MoonPhase.Night && !isFirst) shout.Show(UiText.Awoo, UiPalette.Seat(4));
            else if (view.Phase == MoonPhase.Vote) shout.Show(UiText.VoteShout, UiPalette.Seat(5));
            else if (view.Phase == MoonPhase.Over)
            {
                overTimer = OverPause;
                shout.Show(UiText.TeamWins(view.winner), view.winner == "wolves" ? UiPalette.Danger : UiPalette.Seat(2));
            }
            if (view.Phase is not (MoonPhase.Morning or MoonPhase.Verdict) || view.@out < 0) return;
            // Let the morning or verdict read first, then land all three cues together.
            outSeat = view.@out;
            untilOut = OutPause;
        }

        private void ShowMiddle(MoonView view)
        {
            MoonRole role = view.Phase switch
            {
                MoonPhase.Roles or MoonPhase.Night or MoonPhase.Match or MoonPhase.Potions => view.YourRole,
                MoonPhase.Shot => MoonRole.Hunter,
                MoonPhase.Morning or MoonPhase.Verdict when view.@out >= 0 => view.players[view.@out].Role,
                _ => MoonRole.Unknown
            };
            bool isTalking = view.Phase is MoonPhase.Talk or MoonPhase.Vote or MoonPhase.Verdict;
            Toggle(card, role != MoonRole.Unknown);
            Toggle(log, isTalking);
            log.EnableInClassList("village__log--votes", view.Phase == MoonPhase.Verdict);
            if (role != MoonRole.Unknown) card.Show(role);
        }

        private void ShowTime()
        {
            int seconds = View.Phase == MoonPhase.Over ? 0 : Mathf.CeilToInt(game.TimeLeft);
            if (seconds == shownTime) return;
            shownTime = seconds;
            time.text = UiText.Clock(seconds);
            time.style.visibility = View.Phase == MoonPhase.Over ? Visibility.Hidden : Visibility.Visible;
            time.EnableInClassList("village__time--hurry", seconds <= HurrySeconds && View.Phase is MoonPhase.Night or MoonPhase.Vote or MoonPhase.Talk);
        }

        // ---- Talking ----

        private void MakeAbout()
        {
            about.AddToClassList("village-about");
            foreach (MoonLine one in new[] { MoonLine.Suspect, MoonLine.Trust, MoonLine.Wolf, MoonLine.Clear })
            {
                MoonLine said = one;
                var button = new Button(() =>
                {
                    int target = asking;
                    CloseAbout();
                    Say(said, target);
                }) { text = UiText.AboutButton(one) };
                button.RemoveFromClassList(Button.ussClassName);
                button.AddToClassList("btn");
                button.AddToClassList("btn--secondary");
                about.Add(button);
            }
        }

        private void AskAbout(int seat)
        {
            asking = seat;
            Ui.Prompt.Show(NameOf(seat), string.Empty, null, null, "Close", content: about, onSecondary: () => asking = MoonGame.None);
        }

        private void CloseAbout()
        {
            asking = MoonGame.None;
            Ui.Prompt.Hide();
        }

        // The same thing twice would only push out what the others said.
        private void Say(MoonLine what, int target)
        {
            if (saidToday.Contains((what, target))) Ui.Toast(UiText.SaidAlready);
            else game?.Say(what, target);
        }

        private void ShowSaid(MoonSaid said)
        {
            if (said.Seat < 0 || said.Seat >= View.players.Length) return;
            if (said.Seat == View.you)
            {
                saidToday.Add((said.Line, said.About));
                Refresh();
            }
            string target = said.About >= 0 ? NameOf(said.About) : string.Empty;
            if (said.Seat != View.you) Sound(SoundId.Chat, said.Seat);
            Plates[said.Seat].Say(UiText.SaidShort(said.Line, target));
            AddLine(NameOf(said.Seat) + ": " + UiText.SaidLong(said.Line, target));
        }

        // Who voted for whom: the best clue there is.
        private void ShowVotes(MoonView view)
        {
            ClearLog();
            for (int target = MoonGame.Skip; target < view.players.Length; target++)
            {
                voters.Clear();
                for (int seat = 0; seat < view.players.Length; seat++)
                {
                    if (target != MoonGame.None && view.players[seat].pick == target) voters.Add(NameOf(seat));
                }
                if (voters.Count > 0) AddLine((target == MoonGame.Skip ? UiText.Skip : NameOf(target)) + ": " + string.Join(", ", voters));
            }
        }

        private void AddLine(string text)
        {
            Label oldest = lines.Dequeue();
            oldest.text = text;
            oldest.style.display = DisplayStyle.Flex;
            oldest.BringToFront();
            lines.Enqueue(oldest);
        }

        private void ClearLog()
        {
            foreach (Label one in lines) one.style.display = DisplayStyle.None;
        }

        private void ReadKeys()
        {
            MoonView view = View;
            if (!view.IsAlive && view.Phase != MoonPhase.Shot) return;
            if (GameInput.DrawPressed)
            {
                if (view.canHeal) game.Pick(MoonGame.Heal);
                else if (view.Phase == MoonPhase.Talk) game.WantVote();
                else if (view.Phase == MoonPhase.Vote) game.Pick(MoonGame.Skip);
                return;
            }
            int nth = 0;
            for (int seat = 0; seat < view.players.Length; seat++)
            {
                bool isAbout = view.Phase == MoonPhase.Talk && seat != view.you && view.IsLiving(seat);
                if (!isAbout && !view.CanPick(seat)) continue;
                if (!GameInput.ChoicePressed(nth++, false)) continue;
                if (isAbout) AskAbout(seat);
                else Choose(seat);
                return;
            }
        }

        protected override void ShowResults()
        {
            var results = new List<ResultLine>();
            for (int seat = 0; seat < View.players.Length; seat++)
            {
                MoonRole role = View.players[seat].Role;
                bool lover = System.Array.IndexOf(View.lovers, seat) >= 0;
                bool mixed = lover && (View.players[View.lovers[0]].Role == MoonRole.Wolf) != (View.players[View.lovers[1]].Role == MoonRole.Wolf);
                bool won = View.winner == "lovers" ? lover : View.winner != "draw" && !mixed && (role == MoonRole.Wolf) == (View.winner == "wolves");
                results.Add(new ResultLine(seated[seat], won ? 1 : 2, seat, UiText.RoleName(role) + (lover ? " + Lover" : "")));
            }
            Ui.ShowResults(results, UiText.TeamWins(View.winner));
        }

        private void Swap(string icon)
        {
            if (icon == roleIcon) return;
            if (roleIcon != null) yourRoleIcon.RemoveFromClassList(roleIcon);
            roleIcon = icon;
            yourRoleIcon.AddToClassList(icon);
        }

        private static void Toggle(VisualElement element, bool on) => element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
