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

        private readonly ScrollView places;
        private readonly Label winner;
        private readonly ConfettiView confetti;

        public ResultsScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            places = root.Q<ScrollView>("places");
            winner = root.Q<Label>("winner");
            confetti = root.Q<ConfettiView>();
            root.Q<Button>("leave").clicked += ui.AskLeave;
            root.Q<Button>("change").clicked += ui.ChangeGame;
            root.Q<Button>("rematch").clicked += () => ui.StartGame();
        }

        public override bool HasTopBar => true;

        public override void OnShow() => confetti.Play();

        // A wide, low window has no height for eight rows: 1 to 4 on the left, 5 to 8 on the right.
        public override void OnLayoutChanged() =>
            Root.EnableInClassList("results--two-columns", places.childCount > RowsInColumn && !Ui.Fit.IsUpright && (Ui.Fit.IsCompact || Ui.Fit.IsShort));

        public override void OnHide() => confetti.Stop();

        /// <summary>Fills the list, first place at the top.</summary>
        public void Fill(List<ResultLine> lines)
        {
            lines.Sort((a, b) => a.Place != b.Place ? a.Place.CompareTo(b.Place) : a.Player.Seat.CompareTo(b.Player.Seat));
            bool isTie = lines.Count > 1 && lines[1].Place == 1;
            winner.text = isTie ? UiText.Tie : UiText.Wins(lines[0].Player.Name, lines[0].Player.IsYou);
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
