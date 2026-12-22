using System.Collections.Generic;
using BaseGame.Gameplay.Draft;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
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

        /// <summary>Fills the list. Fewest cards left comes first.</summary>
        public void Fill(IReadOnlyList<DraftPlayer> players, IReadOnlyList<int> cardsLeft)
        {
            var order = new List<int>();
            for (int i = 0; i < players.Count; i++) order.Add(i);
            order.Sort((a, b) => cardsLeft[a] != cardsLeft[b] ? cardsLeft[a].CompareTo(cardsLeft[b]) : a.CompareTo(b));

            winner.text = UiText.Wins(players[order[0]].Name, players[order[0]].IsYou);
            places.Clear();
            for (int place = 0; place < order.Count; place++)
            {
                DraftPlayer player = players[order[place]];
                var row = new VisualElement();
                row.AddToClassList("row");
                row.AddToClassList("place");
                row.EnableInClassList("place--first", place == 0);
                row.Add(Text((place + 1).ToString(), "place__number"));
                row.Add(new AvatarView { Avatar = player.Avatar, Seat = player.Seat });
                row.Add(Text(player.IsYou ? player.Name + " (you)" : player.Name, "h3", "grow"));
                row.Add(Text(place == 0 ? "Winner" : UiText.Cards(cardsLeft[order[place]]) + " left", "body-text"));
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
