using System.Collections.Generic;

namespace BaseGame.Rules.HomeStretch
{
    /// <summary>The computer player and the safe moves (design doc: Home Stretch, Bots, and Timers and safe moves).</summary>
    public static class HomeStretchBot
    {
        private const int DieFaces = 6;

        /// <summary>The move a bot makes when it has to decide.</summary>
        public static HomeStretchMove Choose(HomeStretchGame game, int seat)
        {
            if (game.State.Step == HomeStretchStep.Roll) return new HomeStretchMove(seat, HomeStretchAction.Roll);
            return Best(game, seat, (horse, target) => Score(game, seat, horse, target));
        }

        /// <summary>What the game does for a player whose time is up.</summary>
        public static HomeStretchMove SafeMove(HomeStretchGame game, int seat)
        {
            if (game.State.Step == HomeStretchStep.Roll) return new HomeStretchMove(seat, HomeStretchAction.Roll);
            return Best(game, seat, (horse, target) =>
            {
                if (IsHomeMove(game, target)) return 2000 + target;
                return target == 0 ? 1000 : target;
            });
        }

        // The first horse with the highest score, so ties go to the lowest number.
        private static HomeStretchMove Best(HomeStretchGame game, int seat, System.Func<int, int, int> score)
        {
            var choices = new List<int>();
            HomeStretchMove best = default;
            int bestScore = int.MinValue;
            for (int i = 0; i < (game.Config.TwoDice ? 2 : 1); i++)
            {
                bool second = i == 1;
                if (!game.CanUse(second)) continue;
                int face = game.State.Face(second);
                game.Choices(seat, face, choices);
                foreach (int horse in choices)
                {
                    int value = score(horse, game.TargetOf(seat, horse, face));
                    if (value <= bestScore) continue;
                    best = new HomeStretchMove(seat, second ? HomeStretchAction.MoveSecond : HomeStretchAction.Move, horse);
                    bestScore = value;
                }
            }
            return best;
        }

        // Each priority of the design doc is a step of 1000. Inside one, the horse that is furthest along.
        private static int Score(HomeStretchGame game, int seat, int horse, int target)
        {
            if (IsHomeMove(game, target)) return 6000 + target;
            if (game.CapturesAt(seat, target) > 0) return 5000 + game.CapturesAt(seat, target) * 100 + target;
            if (target == 0) return 4000;
            bool isSafeThere = !IsInDanger(game, seat, target);
            if (isSafeThere && IsInDanger(game, seat, game.State.Steps[seat, horse])) return 3000 + target;
            return (isSafeThere ? 2000 : 1000) + target;
        }

        private static bool IsHomeMove(HomeStretchGame game, int target) =>
            game.Config.IsVietnamese ? target > HomeStretchBoard.Gate : target == HomeStretchBoard.Home;

        /// <summary>True when an opponent could land on this step with their next roll.</summary>
        private static bool IsInDanger(HomeStretchGame game, int seat, int step)
        {
            if (step < 0 || step > HomeStretchBoard.Gate) return false;
            int index = HomeStretchBoard.IndexOf(game.ColourOf(seat), step);
            if (!game.Config.IsVietnamese && HomeStretchBoard.IsSafe(index)) return false;
            for (int other = 0; other < game.Players; other++)
            {
                if (other == seat) continue;
                bool isTheirStart = game.Config.IsVietnamese && index == HomeStretchBoard.StartIndex(game.ColourOf(other));
                for (int horse = 0; horse < game.Config.Horses; horse++)
                {
                    int theirs = game.State.Steps[other, horse];
                    if (theirs == HomeStretchBoard.Stable && isTheirStart) return true;
                    int behind = game.IndexOf(other, horse);
                    if (behind < 0) continue;
                    int away = (index - behind + HomeStretchBoard.TrackLength) % HomeStretchBoard.TrackLength;
                    // An opponent who turns into their own column first is no danger.
                    if (away >= 1 && away <= DieFaces && theirs + away <= HomeStretchBoard.Gate) return true;
                }
            }
            return false;
        }
    }
}
