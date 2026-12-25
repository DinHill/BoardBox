using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.BillionStreet;
using BaseGame.Rules.HomeStretch;
using BaseGame.Rules.LastCard;
using BaseGame.Rules.ShortFuse;
using UnityEngine;

namespace BaseGame.UI
{
    /// <summary>
    /// The numbers that the guides and the lines under the room's settings mention. They come from the same rules as the
    /// games, so a text never says 7 cards when the game deals 6.
    /// </summary>
    public sealed class GameNumbers
    {
        private readonly MatchTiming timing;
        private readonly BillionStreetRules street;
        private readonly HomeStretchRules horses;

        public GameNumbers(MatchTiming timing, LastCardRules cards, HomeStretchRules horses, BillionStreetRules street, ShortFuseRules fuse)
        {
            this.timing = timing;
            this.horses = horses;
            this.street = street;
            Cards = cards.ToConfig();
            Fuse = fuse.ToConfig();
        }

        public LastCardConfig Cards { get; }
        public ShortFuseConfig Fuse { get; }

        /// <summary>The seconds to say No Way.</summary>
        public int StopSeconds => Mathf.RoundToInt(timing.FuseWindow);

        /// <summary>The extra seconds of a whole game of Billion Street.</summary>
        public int ReserveSeconds(TurnSpeed speed) => Mathf.RoundToInt(timing.StreetReserve * timing.Factor(speed));

        public BillionStreetConfig Street(bool isClassic) => street.ToConfig(isClassic);
        public HomeStretchConfig Horses(bool isQuick) => horses.ToConfig(isQuick);

        /// <summary>The seconds of one turn, or 0 without a timer.</summary>
        public int TurnSeconds(BoardGame game, TurnSpeed speed) => Mathf.RoundToInt(timing.Factor(speed) * game switch
        {
            BoardGame.HomeStretch => timing.HorseTurn,
            BoardGame.BillionStreet => timing.StreetTurn,
            BoardGame.FiveInARow => timing.RowTurn,
            BoardGame.ShortFuse => timing.FuseTurn,
            _ => timing.CardTurn
        });
    }
}
