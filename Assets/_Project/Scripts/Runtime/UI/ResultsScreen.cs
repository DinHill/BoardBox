using System.Collections.Generic;
using BaseGame.Gameplay.Draft;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>One player's line on the results screen.</summary>
    public readonly struct ResultLine
    {
        /// <param name="colour">The seat colour the player had in the game.</param>
        /// <param name="detail">What they ended with, for example "3 cards left".</param>
        public ResultLine(DraftPlayer player, int place, int colour, string detail)
        {
            Player = player;
            Place = place;
            Colour = colour;
            Detail = detail;
        }

        public DraftPlayer Player { get; }
        public int Place { get; }
        public int Colour { get; }
        public string Detail { get; }
    }

    /// <summary>Places from first to last, and what to do next.</summary>
    public sealed class ResultsScreen : UiScreen
    {
        private const int RowsInColumn = 4;
        private const int HeroMs = 120;
        private const int FirstRowMs = 160;
        private const int NextRowMs = 70;

        private readonly ScrollView places;
        private readonly Label winner;
        private readonly VisualElement hero;
        private readonly AvatarView heroAvatar;
        private readonly ConfettiView confetti;
        private readonly Button rematch;
        private readonly Button change;
        private readonly Label note;

        public ResultsScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            places = root.Q<ScrollView>("places");
            winner = root.Q<Label>("winner");
            hero = root.Q("hero");
            heroAvatar = root.Q<AvatarView>("hero-avatar");
            confetti = root.Q<ConfettiView>();
            root.Q<Button>("leave").clicked += ui.AskLeave;
            change = root.Q<Button>("change");
            change.clicked += ui.ChangeGame;
            note = root.Q<Label>("note");
            rematch = root.Q<Button>("rematch");
            rematch.clicked += () =>
            {
                if (ui.Room.You.IsHost) ui.StartGame();
                else ui.ToggleReady();
            };
            ui.Room.OnChanged += ShowNext;
        }

        public override bool HasTopBar => true;

        // The winner pops up first, then the places, one after the other.
        public override void OnShow()
        {
            ShowNext();
            confetti.Play();
            if (UiMotion.Reduced) return;
            Enter(hero, "results__hero--entering", HeroMs);
            for (int i = 0; i < places.childCount; i++) Enter(places[i], "place--entering", FirstRowMs + i * NextRowMs);
        }

        // Only the host starts the next game. Everybody else reads who they are waiting for. Whoever played is still ready.
        private void ShowNext()
        {
            bool isHost = Ui.Room.You.IsHost;
            string reason = Ui.WhyNoStart();
            change.text = isHost ? UiText.ChangeGame : UiText.BackToRoom;
            rematch.text = isHost ? UiText.Rematch : UiText.Ready;
            rematch.style.display = isHost || !Ui.Room.You.IsReady ? DisplayStyle.Flex : DisplayStyle.None;
            rematch.EnableInClassList("btn--off", isHost && !Ui.CanStart);
            note.text = reason;
            note.style.display = reason.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Enter(VisualElement element, string from, int delay)
        {
            element.AddToClassList(from);
            element.schedule.Execute(() => element.RemoveFromClassList(from)).StartingIn(delay);
        }

        // A wide, low window has no height for eight rows: 1 to 4 on the left, 5 to 8 on the right.
        public override void OnLayoutChanged() =>
            Root.EnableInClassList("results--two-columns", places.childCount > RowsInColumn && !Ui.Fit.IsUpright && (Ui.Fit.IsCompact || Ui.Fit.IsShort));

        public override void OnHide() => confetti.Stop();

        /// <summary>Fills the list, first place at the top.</summary>
        /// <param name="title">For a game that a team wins. Null to name the winner.</param>
        public void Fill(List<ResultLine> lines, string title = null)
        {
            lines.Sort((a, b) => a.Place != b.Place ? a.Place.CompareTo(b.Place) : a.Player.Seat.CompareTo(b.Player.Seat));
            bool isTie = lines.Count > 1 && lines[1].Place == 1;
            winner.text = title ?? (isTie ? UiText.Tie : UiText.Wins(lines[0].Player.Name, lines[0].Player.IsYou));
            // Nobody wears the crown in a tie or in a team.
            hero.style.display = isTie || title != null ? DisplayStyle.None : DisplayStyle.Flex;
            heroAvatar.Avatar = lines[0].Player.Avatar;
            heroAvatar.Seat = lines[0].Colour;
            places.Clear();
            foreach (ResultLine line in lines)
            {
                DraftPlayer player = line.Player;
                var row = new VisualElement();
                row.AddToClassList("row");
                row.AddToClassList("place");
                row.EnableInClassList("place--first", line.Place == 1);
                row.Add(Text(line.Place.ToString(), "place__number"));
                row.Add(new AvatarView { Avatar = player.Avatar, Seat = line.Colour });
                row.Add(Text(player.IsYou ? player.Name + " (you)" : player.Name, "h3", "grow"));
                row.Add(Text(line.Detail, "body-text"));
                places.Add(row);
            }
        }

        private static Label Text(string text, params string[] classes)
        {
            var label = new Label(text);
            foreach (string name in classes) label.AddToClassList(name);
            return label;
        }
    }
}
