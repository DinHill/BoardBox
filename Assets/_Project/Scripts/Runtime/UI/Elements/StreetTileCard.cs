using System.Collections.Generic;
using BaseGame.Rules.BillionStreet;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A property's rents: one column for each building level of a city, or for each number of resorts.</summary>
    public sealed class StreetTileCard : VisualElement
    {
        private readonly List<VisualElement> columns = new List<VisualElement>();

        /// <param name="level">The buildings to highlight. A resort highlights how many its owner has.</param>
        public StreetTileCard(BillionStreetGame game, int tile, int level)
        {
            StreetTile info = game.Config.Tiles[tile];
            AddToClassList("rent");
            var band = new VisualElement();
            band.AddToClassList("rent__band");
            band.style.backgroundColor = StreetBoardView.GroupColour(info);
            Add(band);
            var row = new VisualElement();
            row.AddToClassList("rent__row");
            Add(row);
            if (info.IsCity)
            {
                for (int i = 0; i <= BillionStreetState.Landmark; i++) AddColumn(row, new BuildingsView(i), game.CityRent(tile, i));
                Highlight(level);
                return;
            }
            for (int i = 0; i < game.Config.ResortRents.Count; i++)
            {
                var count = new Label((i + 1).ToString());
                count.AddToClassList("rent__picture");
                count.AddToClassList("rent__count");
                AddColumn(row, count, game.Config.ResortRents[i]);
            }
            int owner = game.State.Owner[tile];
            Highlight(owner >= 0 ? game.ResortsOf(owner) - 1 : -1);
        }

        /// <summary>Lights up one column, for example while the player picks houses.</summary>
        public void Highlight(int level)
        {
            for (int i = 0; i < columns.Count; i++) columns[i].EnableInClassList("rent__column--on", i == level);
        }

        private void AddColumn(VisualElement row, VisualElement picture, int amount)
        {
            var column = new VisualElement();
            column.AddToClassList("rent__column");
            var number = new Label(StreetText.Coins(amount));
            number.AddToClassList("rent__number");
            column.Add(picture);
            column.Add(number);
            columns.Add(column);
            row.Add(column);
        }
    }
}
