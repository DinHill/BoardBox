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
        private const int LogLines = 5;
        private const int HurrySeconds = 5;
        private const float OverPause = 3.5f;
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
        private IVillage game;
        private MoonPhase shownPhase;
        private int shownDay;
        private int shownTime = -1;
        private int asking = MoonGame.None;
        private string roleIcon;
        private float overTimer;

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

            seer.clicked += () => game?.Say(MoonLine.Seer, MoonGame.None);
            skipTalk.clicked += () => game?.Say(MoonLine.Skip, MoonGame.None);
            voteNow.clicked += () => game?.WantVote();
            skip.clicked += () => game?.Pick(MoonGame.Skip);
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
            Follow(new PracticeVillage(Players, Ui.Timing, RoomOptions.TalkSeconds[room.Choice(RoomOptions.TalkTime)], seed));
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
            ShowLive(MoonGame.None, 0f);
            ShowTime();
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

        private string NameOf(int seat) => seat == View.you ? "You" : View.players[seat].name;

        private void Refresh()
        {
            MoonView view = View;
            bool isNew = view.Phase != shownPhase || view.day != shownDay;
            if (isNew) StartPhase(view);
            for (int seat = 0; seat < view.players.Length; seat++) ShowSeat(view, seat);

            MoonRole yours = view.YourRole;
            yourRole.style.display = view.IsWatching || view.Phase == MoonPhase.Roles ? DisplayStyle.None : DisplayStyle.Flex;
            yourRoleName.text = !view.IsWatching && !view.IsAlive ? UiText.Out : UiText.RoleName(yours);
            Swap(view.IsWatching || view.IsAlive ? RoleCardView.IconOf(yours) : "icon-ghost-fill");
            title.text = UiText.MoonTitle(view.Phase, view.day);
            line.text = UiText.MoonNews(view, NameOf);
            ShowMiddle(view);

            bool canTalk = view.Phase == MoonPhase.Talk && view.IsAlive;
            Toggle(seer, canTalk);
            Toggle(skipTalk, canTalk);
            Toggle(voteNow, canTalk);
            voteNow.EnableInClassList("btn--off", canTalk && view.players[view.you].done);
            Toggle(skip, view.Phase == MoonPhase.Vote && view.IsAlive);
            skip.EnableInClassList("btn--off", view.YourPick == MoonGame.Skip);
            Toggle(buttons, view.IsAlive && view.Phase is MoonPhase.Talk or MoonPhase.Vote);
            if (asking >= 0 && (!canTalk || !view.IsLiving(asking))) CloseAbout();
        }

        private void ShowSeat(MoonView view, int seat)
        {
            int target = seat;
            PlayerPlate plate = Plates[seat];
            MoonSeatView shown = view.players[seat];
            plate.EnableInClassList("plate--out", !shown.alive && view.Phase != MoonPhase.Over);
            plate.EnableInClassList("plate--picked", view.IsAlive && view.YourPick == seat);
            plate.SetSecond(SecondLine(view, seat));
            string shownName = NameOf(seat);
            if (view.CanPick(seat)) plate.SetTap(shownName, () => game.Pick(target));
            else if (view.Phase == MoonPhase.Talk && view.IsAlive && seat != view.you && shown.alive) plate.SetTap(shownName, () => AskAbout(target));
            else plate.SetTap(null, null);
        }

        // The most useful thing you may know about somebody now.
        private static string SecondLine(MoonView view, int seat)
        {
            MoonSeatView shown = view.players[seat];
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
            return shown.found == "wolf" ? UiText.RoleName(MoonRole.Wolf) : shown.found == "clear" ? UiText.NotWolf : string.Empty;
        }

        // ---- The village ----

        private void StartPhase(MoonView view)
        {
            bool isFirst = shownDay == 0;
            shownPhase = view.Phase;
            shownDay = view.day;
            shownTime = -1;
            sky.Show(view.Phase);
            if (view.Phase == MoonPhase.Talk) ClearLog();
            else if (view.Phase == MoonPhase.Verdict) ShowVotes(view);
            if (view.Phase == MoonPhase.Night && !isFirst) shout.Show(UiText.Awoo, UiPalette.Seat(4));
            else if (view.Phase == MoonPhase.Vote) shout.Show(UiText.VoteShout, UiPalette.Seat(5));
            else if (view.Phase == MoonPhase.Over)
            {
                overTimer = OverPause;
                shout.Show(UiText.TeamWins(view.winner), view.winner == "wolves" ? UiPalette.Danger : UiPalette.Seat(2));
            }
            if (view.Phase is not (MoonPhase.Morning or MoonPhase.Verdict) || view.@out < 0) return;
            PlayerPlate plate = Plates[view.@out];
            plate.Shake();
            effects.Pop(effects.CentreOf(plate.Portrait), layout.Avatar, UiPalette.Danger, UiPalette.Gold);
            if (view.@out == view.you && Ui.Settings.Vibration) Ui.Page.Vibrate(200);
        }

        private void ShowMiddle(MoonView view)
        {
            MoonRole role = view.Phase switch
            {
                MoonPhase.Roles or MoonPhase.Night => view.YourRole,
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
                    game.Say(said, target);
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

        private void ShowSaid(MoonSaid said)
        {
            if (said.Seat < 0 || said.Seat >= View.players.Length) return;
            string target = said.About >= 0 ? NameOf(said.About) : string.Empty;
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
            oldest.BringToFront();
            lines.Enqueue(oldest);
        }

        private void ClearLog()
        {
            foreach (Label one in lines) one.text = string.Empty;
        }

        private void ReadKeys()
        {
            MoonView view = View;
            if (!view.IsAlive) return;
            if (GameInput.DrawPressed)
            {
                if (view.Phase == MoonPhase.Talk) game.WantVote();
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
                else game.Pick(seat);
                return;
            }
        }

        private void ShowResults()
        {
            var results = new List<ResultLine>();
            for (int seat = 0; seat < View.players.Length; seat++)
            {
                MoonRole role = View.players[seat].Role;
                bool won = role == MoonRole.Wolf == (View.winner == "wolves");
                results.Add(new ResultLine(seated[seat], won ? 1 : 2, seat, UiText.RoleName(role)));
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
