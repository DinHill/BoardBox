using System.Collections.Generic;
using System.Linq;
using BaseGame.Rules;
using BaseGame.Rules.HomeStretch;
using NUnit.Framework;

namespace BaseGame.Tests
{
    /// <summary>Every rule and worked example of the design doc's Home Stretch tab.</summary>
    public class HomeStretchRulesTests
    {
        private const int S = HomeStretchBoard.Stable, Gate = HomeStretchBoard.Gate, Home = HomeStretchBoard.Home;
        private const int H1 = Gate + 1, H2 = Gate + 2, H3 = Gate + 3, H4 = Gate + 4, H5 = Gate + 5, H6 = Home;
        private const int Red = 0, Green = 1;
        private static readonly int[] AllStable = { S, S, S, S };

        private static HomeStretchConfig Viet() => new HomeStretchConfig { IsVietnamese = true };
        private static HomeStretchConfig Inter() => new HomeStretchConfig();

        /// <summary>Two players, red and green, with red to move this roll. Green counts steps from track square 26.</summary>
        private static HomeStretchGame Table(HomeStretchConfig config, int roll, int[] red, int[] green = null)
        {
            var game = new HomeStretchGame(config, 2, 1);
            HomeStretchState s = game.State;
            for (int horse = 0; horse < config.Horses; horse++)
            {
                s.Steps[Red, horse] = red[horse];
                s.Steps[Green, horse] = (green ?? AllStable)[horse];
            }
            s.Turn = Red;
            s.Roll = roll;
            s.Step = HomeStretchStep.Move;
            return game;
        }

        // Green's step for a track square.
        private static int G(int index) => (index - 26 + 52) % 52;

        private static int[] Targets(HomeStretchGame game) =>
            Enumerable.Range(0, game.Config.Horses).Select(horse => game.TargetOf(Red, horse, game.State.Roll)).ToArray();

        private static void Move(HomeStretchGame game, int horse) =>
            Assert.IsTrue(game.Apply(new HomeStretchMove(game.State.Turn, HomeStretchAction.Move, horse)), "Refused: horse " + horse);

        private static void AreTargets(HomeStretchGame game, params int[] expected) => CollectionAssert.AreEqual(expected, Targets(game));

        // Plays rolls until the die shows these numbers in a row, by looking for a seed that gives them.
        private static HomeStretchGame WithRolls(HomeStretchConfig config, params int[] rolls)
        {
            for (ulong seed = 0; seed < 2000000; seed++)
            {
                var random = new Pcg32(seed);
                random.Next(2);
                if (rolls.All(roll => random.RollDie() == roll)) return new HomeStretchGame(config, 2, seed);
            }
            Assert.Fail("No seed gives these rolls.");
            return null;
        }

        // ---- What the screen tells the player ----

        [Test]
        public void WhyNot_NamesTheReason()
        {
            HomeStretchGame game = Table(Inter(), 3, new[] { S, 0, 55, Home });
            Assert.AreEqual(HomeStretchBlock.NeedsBonus, game.WhyNot(Red, 0, 3));
            Assert.AreEqual(HomeStretchBlock.None, game.WhyNot(Red, 1, 3));
            Assert.AreEqual(HomeStretchBlock.TooFar, game.WhyNot(Red, 2, 3));
            Assert.AreEqual(HomeStretchBlock.AlreadyHome, game.WhyNot(Red, 3, 3));

            game = Table(Viet(), 3, new[] { S, 0, H1, 5 }, new[] { G(7), S, S, S });
            Assert.AreEqual(HomeStretchBlock.StartTaken, game.WhyNot(Red, 0, 6));
            Assert.AreEqual(HomeStretchBlock.NeedsNextNumber, game.WhyNot(Red, 2, 5));
            Assert.AreEqual(HomeStretchBlock.InTheWay, game.WhyNot(Red, 3, 3));
        }

        [Test]
        public void WhyNot_IsNoneExactlyWhenTheHorseCanMove([Values] bool isVietnamese)
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var random = new Pcg32(seed);
                HomeStretchGame game = Table(isVietnamese ? Viet() : Inter(), 1, new[] { S, random.Next(50), H1 + random.Next(3), H4 + random.Next(3) }, new[] { S, random.Next(50), S, S });
                for (int horse = 0; horse < 4; horse++)
                {
                    for (int roll = 1; roll <= 6; roll++)
                        Assert.AreEqual(game.TargetOf(Red, horse, roll) != HomeStretchGame.NoTarget, game.WhyNot(Red, horse, roll) == HomeStretchBlock.None);
                }
            }
        }

        [Test]
        public void HorsesDone_InVietnameseRulesCountsFromTheTopOfTheColumn()
        {
            Assert.AreEqual(2, Table(Viet(), 1, new[] { H6, H5, H3, 0 }).HorsesDone(Red));
            Assert.AreEqual(0, Table(Viet(), 1, new[] { H5, H4, H3, 0 }).HorsesDone(Red));
            Assert.AreEqual(1, Table(Inter(), 1, new[] { Home, 55, 54, 0 }).HorsesDone(Red));
        }

        // ---- The board ----

        [Test]
        public void Board_TrackIsALoopOf52DifferentCells()
        {
            var cells = Enumerable.Range(0, 52).Select(HomeStretchBoard.TrackCell).ToList();
            Assert.AreEqual(52, cells.Distinct().Count());
            for (int i = 0; i < 52; i++)
            {
                (int x, int y) = cells[i];
                (int nextX, int nextY) = cells[(i + 1) % 52];
                // The track cuts the inner corners, so a step may be diagonal there.
                Assert.IsTrue(System.Math.Abs(nextX - x) <= 1 && System.Math.Abs(nextY - y) <= 1, "Gap after " + i);
            }
        }

        [Test]
        public void Board_StartsGatesAndStarsAreWhereTheDocSays()
        {
            CollectionAssert.AreEqual(new[] { (0, 6), (8, 0), (14, 8), (6, 14) }, Enumerable.Range(0, 4).Select(c => HomeStretchBoard.CellOf(c, 0)));
            CollectionAssert.AreEqual(new[] { (0, 7), (7, 0), (14, 7), (7, 14) }, Enumerable.Range(0, 4).Select(c => HomeStretchBoard.CellOf(c, Gate)));
            CollectionAssert.AreEqual(new[] { 9, 22, 35, 48 }, Enumerable.Range(0, 52).Where(HomeStretchBoard.IsStar));
            CollectionAssert.AreEqual(new[] { 0, 9, 13, 22, 26, 35, 39, 48 }, Enumerable.Range(0, 52).Where(HomeStretchBoard.IsSafe));
            CollectionAssert.AreEqual(new[] { (6, 7), (7, 6), (8, 7), (7, 8) }, Enumerable.Range(0, 4).Select(c => HomeStretchBoard.CellOf(c, Home)));
        }

        [Test]
        public void Board_EachColourVisitsEveryTrackSquareAndTurnsAtItsGate()
        {
            for (int colour = 0; colour < 4; colour++)
            {
                var cells = Enumerable.Range(0, Gate + 1).Select(i => HomeStretchBoard.CellOf(colour, i)).ToArray();
                Assert.AreEqual(52, cells.Distinct().Count());
                var gate = cells[Gate];
                var first = HomeStretchBoard.CellOf(colour, H1);
                Assert.AreEqual(1, System.Math.Abs(first.X - gate.X) + System.Math.Abs(first.Y - gate.Y));
            }
        }

        [TestCase(false, 2, 6, true, false)]
        [TestCase(false, 4, 4, true, true)]
        [TestCase(false, 1, 5, false, false)]
        [TestCase(true, 1, 6, true, true)]
        [TestCase(true, 6, 1, true, true)]
        [TestCase(true, 3, 3, true, true)]
        [TestCase(true, 2, 6, false, false)]
        public void Pair_StableAndBonus(bool viet, int first, int second, bool leaves, bool bonus)
        {
            var game = WithRolls(new HomeStretchConfig { TwoDice = true, IsVietnamese = viet }, first, second);
            int seat = game.State.Turn;
            Assert.IsTrue(game.Apply(new HomeStretchMove(seat, HomeStretchAction.Roll)));
            Assert.AreEqual(leaves, game.State.Step == HomeStretchStep.Move);
            if (!leaves) return;
            Assert.IsTrue(game.Apply(new HomeStretchMove(seat, HomeStretchAction.MoveSecond, 0)));
            Assert.AreEqual(0, game.State.Steps[seat, 0]);
            Assert.IsFalse(game.Apply(new HomeStretchMove(seat, HomeStretchAction.MoveSecond, 0)));
            Assert.IsTrue(game.Apply(new HomeStretchMove(seat, HomeStretchAction.Move, 0)));
            Assert.AreEqual(first, game.State.Steps[seat, 0]);
            Assert.AreEqual(bonus, game.State.Turn == seat);
        }

        [Test]
        public void Pair_GateThenClimb()
        {
            var game = Table(new HomeStretchConfig { TwoDice = true, IsVietnamese = true }, 4, new[] { Gate - 2, S, S, S });
            game.State.SecondRoll = 2;
            Assert.IsFalse(game.CanUse(false));
            Assert.IsTrue(game.Apply(new HomeStretchMove(Red, HomeStretchAction.MoveSecond)));
            Assert.AreEqual(Gate, game.State.Steps[Red, 0]);
            Move(game, 0);
            Assert.AreEqual(H4, game.State.Steps[Red, 0]);
        }

        [Test]
        public void Pair_SplitAndKeepCaptureBonusUntilBothMovesFinish()
        {
            var game = Table(new HomeStretchConfig { TwoDice = true, ExtraAfterCapture = true }, 2, new[] { 8, 25, S, S }, new[] { G(10), S, S, S });
            game.State.SecondRoll = 4;
            Move(game, 0);
            Assert.AreEqual(S, game.State.Steps[Green, 0]);
            Assert.AreEqual(HomeStretchStep.Move, game.State.Step);
            Assert.IsTrue(game.Apply(new HomeStretchMove(Red, HomeStretchAction.MoveSecond, 1)));
            Assert.AreEqual(29, game.State.Steps[Red, 1]);
            Assert.AreEqual(Red, game.State.Turn);
            Assert.AreEqual(HomeStretchStep.Roll, game.State.Step);
        }

        // ---- Vietnamese rules ----

        [Test]
        public void Viet_GateWithABlockedColumn_OnlyTheClimberMoves() =>
            AreTargets(Table(Viet(), 4, new[] { Gate, H3, S, S }), -1, H4, -1, -1);

        [Test]
        public void Viet_GateGoesStraightToItsSquare() => AreTargets(Table(Viet(), 2, new[] { Gate, H3, S, S }), H2, -1, -1, -1);

        [Test]
        public void Viet_OneEntersTheColumnOrLeavesTheStable() => AreTargets(Table(Viet(), 1, new[] { Gate, H3, S, S }), H1, -1, 0, 0);

        [Test]
        public void Viet_OwnHorseOnTheStartBlocksLeaving()
        {
            AreTargets(Table(Viet(), 6, new[] { H5, 0, S, S }), H6, 6, -1, -1);
            AreTargets(Table(Viet(), 1, new[] { H1, 0, S, S }), -1, 1, -1, -1);
        }

        [TestCase(4, Gate)]
        [TestCase(5, -1)]
        public void Viet_TheGateNeedsAnExactRoll(int roll, int expected) => Assert.AreEqual(expected, Table(Viet(), roll, new[] { Gate - 4, S, S, S }).TargetOf(Red, 0, roll));

        [Test]
        public void Viet_AHorseOnItsGateCanBeCaptured()
        {
            // Green comes from square 48 and lands on red's gate, square 51.
            HomeStretchGame game = Table(Viet(), 3, new[] { Gate, S, S, S }, new[] { G(48), S, S, S });
            game.State.Turn = Green;
            Move(game, 0);
            Assert.AreEqual(S, game.State.Steps[Red, 0]);
            Assert.AreEqual(1, game.State.Captures[Green]);
        }

        [Test]
        public void Viet_LeavingCapturesOnTheStartSquare()
        {
            HomeStretchGame game = Table(Viet(), 1, AllStable, new[] { G(0), S, S, S });
            Move(game, 0);
            Assert.AreEqual(0, game.State.Steps[Red, 0]);
            Assert.AreEqual(S, game.State.Steps[Green, 0]);
        }

        [TestCase(3, -1)]
        [TestCase(2, 13)]
        public void Viet_NoPassingButLandingCaptures(int roll, int expected)
        {
            // Red on 11, green on 13.
            HomeStretchGame game = Table(Viet(), roll, new[] { 11, S, S, S }, new[] { G(13), S, S, S });
            Assert.AreEqual(expected, game.TargetOf(Red, 0, roll));
        }

        [Test]
        public void Viet_StarsAreNotSafe()
        {
            HomeStretchGame game = Table(Viet(), 3, new[] { 6, S, S, S }, new[] { G(9), S, S, S });
            Move(game, 0);
            Assert.AreEqual(S, game.State.Steps[Green, 0]);
        }

        [Test]
        public void Viet_CannotLandOnOrPassYourOwnHorse()
        {
            Assert.AreEqual(-1, Table(Viet(), 3, new[] { 5, 8, S, S }).TargetOf(Red, 0, 3));
            Assert.AreEqual(-1, Table(Viet(), 4, new[] { 5, 8, S, S }).TargetOf(Red, 0, 4));
        }

        [TestCase(new[] { H2, H4, H5, H6 }, 3, 0)]
        [TestCase(new[] { Gate, H4, H5, H6 }, 3, 0)]
        public void Viet_FillingTheTopFourWins(int[] red, int roll, int horse)
        {
            HomeStretchGame game = Table(Viet(), roll, red);
            Move(game, horse);
            Assert.AreEqual(Red, game.State.Winner);
        }

        [Test]
        public void Viet_QuickModeNeedsTheTopTwo()
        {
            HomeStretchGame game = Table(new HomeStretchConfig { IsVietnamese = true, Horses = 2 }, 5, new[] { H4, H6 });
            Move(game, 0);
            Assert.AreEqual(Red, game.State.Winner);
        }

        // ---- International rules ----

        [Test]
        public void Inter_PassesItsGateIntoTheColumn() => AreTargets(Table(Inter(), 5, new[] { Gate - 4, S, S, S }), H1, -1, -1, -1);

        [Test]
        public void Inter_CapturesEveryHorseOnTheSquare()
        {
            HomeStretchGame game = Table(Inter(), 3, new[] { 7, S, S, S }, new[] { G(10), G(10), 3, S });
            Move(game, 0);
            CollectionAssert.AreEqual(new[] { S, S, 3, S }, Enumerable.Range(0, 4).Select(h => game.State.Steps[Green, h]));
            Assert.AreEqual(2, game.State.Captures[Red]);
        }

        [TestCase(5, 35, 30)]
        [TestCase(6, 26, 20)]
        public void Inter_SafeSquaresAreShared(int roll, int square, int from)
        {
            HomeStretchGame game = Table(Inter(), roll, new[] { from, S, S, S }, new[] { G(square), S, S, S });
            Move(game, 0);
            Assert.AreEqual(G(square), game.State.Steps[Green, 0]);
            Assert.AreEqual(square, game.IndexOf(Red, 0));
        }

        [Test]
        public void Inter_LeavesOnASixOnly()
        {
            HomeStretchGame game = Table(Inter(), 6, AllStable, new[] { G(0), S, S, S });
            AreTargets(game, 0, 0, 0, 0);
            Move(game, 0);
            Assert.AreEqual(G(0), game.State.Steps[Green, 0], "The start square is safe.");
            AreTargets(Table(Inter(), 1, AllStable), -1, -1, -1, -1);
        }

        [Test]
        public void Inter_HomeNeedsAnExactRoll()
        {
            AreTargets(Table(Inter(), 5, new[] { H2, Home, Home, Home }), -1, -1, -1, -1);
            HomeStretchGame game = Table(Inter(), 4, new[] { H2, Home, Home, Home });
            Move(game, 0);
            Assert.IsTrue(game.IsOver);
            Assert.AreEqual(Red, game.State.Winner);
        }

        [Test]
        public void Inter_HorsesPassEachOther() => Assert.AreEqual(28, Table(Inter(), 3, new[] { 25, 26, S, S }, new[] { G(27), S, S, S }).TargetOf(Red, 0, 3));

        [Test]
        public void Inter_AGateIsNotSafe()
        {
            HomeStretchGame game = Table(Inter(), 3, new[] { 22, S, S, S }, new[] { Gate, S, S, S });
            Assert.AreEqual(25, HomeStretchBoard.IndexOf(2, Gate));
            Move(game, 0);
            Assert.AreEqual(S, game.State.Steps[Green, 0]);
        }

        // ---- Turns and extra rolls ----

        [Test]
        public void Turn_ThirdSixInARowIsNotPlayed()
        {
            HomeStretchGame game = WithRolls(Inter(), 6, 6, 6);
            int seat = game.State.Turn;
            for (int i = 0; i < 2; i++)
            {
                Assert.IsTrue(game.Apply(new HomeStretchMove(seat, HomeStretchAction.Roll)));
                Move(game, 0);
                Assert.AreEqual(seat, game.State.Turn);
            }
            game.Apply(new HomeStretchMove(seat, HomeStretchAction.Roll));
            Assert.IsTrue(game.Events.Any(e => e.Kind == HomeStretchEventKind.TooManyBonus));
            Assert.AreNotEqual(seat, game.State.Turn);
            Assert.AreEqual(6, game.State.Steps[seat, 0]);
        }

        [Test]
        public void Turn_VietnameseOnesAndSixesCountTogether()
        {
            HomeStretchGame game = WithRolls(Viet(), 1, 6, 1);
            int seat = game.State.Turn;
            for (int i = 0; i < 2; i++)
            {
                game.Apply(new HomeStretchMove(seat, HomeStretchAction.Roll));
                Move(game, 0);
            }
            game.Apply(new HomeStretchMove(seat, HomeStretchAction.Roll));
            Assert.AreNotEqual(seat, game.State.Turn);
        }

        [Test]
        public void Turn_IdenticalMovesAreOneChoice()
        {
            var choices = new List<int>();
            HomeStretchGame game = Table(Inter(), 6, new[] { S, 10, S, 10 });
            game.Choices(Red, 6, choices);
            CollectionAssert.AreEqual(new[] { 0, 1 }, choices);
        }

        [Test]
        public void Turn_NoMovePassesOnUnlessItIsABonusNumber()
        {
            HomeStretchGame game = WithRolls(Inter(), 3);
            int seat = game.State.Turn;
            game.Apply(new HomeStretchMove(seat, HomeStretchAction.Roll));
            Assert.AreNotEqual(seat, game.State.Turn);

            HomeStretchGame bonus = WithRolls(Inter(), 6);
            seat = bonus.State.Turn;
            for (int horse = 0; horse < 4; horse++) bonus.State.Steps[seat, horse] = horse == 0 ? H4 : Home;
            bonus.Apply(new HomeStretchMove(seat, HomeStretchAction.Roll));
            Assert.AreEqual(seat, bonus.State.Turn);
            Assert.AreEqual(HomeStretchStep.Roll, bonus.State.Step);
        }

        [TestCase(false, 3, false)]
        [TestCase(true, 3, true)]
        public void Turn_ExtraRollAfterACaptureIsAnOption(bool option, int roll, bool again)
        {
            HomeStretchGame game = Table(new HomeStretchConfig { ExtraAfterCapture = option }, roll, new[] { 7, S, S, S }, new[] { G(10), S, S, S });
            Move(game, 0);
            Assert.AreEqual(again, game.State.Turn == Red);
        }

        [Test]
        public void Turn_OneRollGivesAtMostOneExtraRoll()
        {
            HomeStretchGame game = Table(new HomeStretchConfig { ExtraAfterCapture = true }, 6, new[] { 4, S, S, S }, new[] { G(10), S, S, S });
            Move(game, 0);
            Assert.AreEqual(1, game.Events.Count(e => e.Kind == HomeStretchEventKind.RollAgain));
            Assert.AreEqual(Red, game.State.Turn);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Turn_ExtraRollAfterReachingHomeIsAnOption(bool option)
        {
            HomeStretchGame game = Table(new HomeStretchConfig { ExtraAfterHome = option }, 4, new[] { H2, S, S, S });
            Move(game, 0);
            Assert.AreEqual(option, game.State.Turn == Red);
        }

        [Test]
        public void Turn_GoesClockwiseAndRefusesOthers()
        {
            var game = new HomeStretchGame(Inter(), 4, 5);
            int seat = game.State.Turn;
            Assert.IsFalse(game.Apply(new HomeStretchMove((seat + 1) % 4, HomeStretchAction.Roll)));
            Assert.IsFalse(game.Apply(new HomeStretchMove(seat, HomeStretchAction.Move)));
            Assert.AreEqual(0, game.History.Count);
            CollectionAssert.AreEqual(new[] { 0, 2 }, new[] { HomeStretchBoard.ColourOf(0, 2), HomeStretchBoard.ColourOf(1, 2) });
        }

        [Test]
        public void Places_CountEveryStep()
        {
            var game = new HomeStretchGame(Inter(), 4, 5);
            int[,] steps = { { Home, Home, Home, Home }, { 10, S, S, S }, { 5, 5, S, S }, { 0, S, S, S } };
            for (int seat = 0; seat < 4; seat++)
                for (int horse = 0; horse < 4; horse++) game.State.Steps[seat, horse] = steps[seat, horse];
            game.State.Winner = 0;
            CollectionAssert.AreEqual(new[] { 1, 2, 2, 4 }, Enumerable.Range(0, 4).Select(game.PlaceOf));
        }

        // ---- Bots, safe moves and whole games ----

        [Test]
        public void Bot_FollowsItsPriorities()
        {
            Assert.AreEqual(1, HomeStretchBot.Choose(Table(Inter(), 2, new[] { 8, H4, S, S }, new[] { G(10), S, S, S }), Red).Horse, "Home before a capture.");
            Assert.AreEqual(1, HomeStretchBot.Choose(Table(Inter(), 6, new[] { S, 4, S, S }, new[] { G(10), S, S, S }), Red).Horse, "A capture before leaving.");
            Assert.AreEqual(0, HomeStretchBot.Choose(Table(Inter(), 6, new[] { S, 20, S, S }), Red).Horse, "Leaving before moving on.");
            Assert.AreEqual(1, HomeStretchBot.Choose(Table(Inter(), 3, new[] { 40, 19, S, S }, new[] { G(16), S, S, S }), Red).Horse, "Out of danger, onto a star.");
            Assert.AreEqual(0, HomeStretchBot.Choose(Table(Inter(), 3, new[] { 30, 15, S, S }), Red).Horse, "The horse that is furthest along.");
        }

        [Test]
        public void SafeMove_HomeThenLeaveThenFurthest()
        {
            Assert.AreEqual(2, HomeStretchBot.SafeMove(Table(Inter(), 6, new[] { S, 30, Gate, S }), Red).Horse);
            Assert.AreEqual(0, HomeStretchBot.SafeMove(Table(Inter(), 6, new[] { S, 30, H1, S }), Red).Horse);
            Assert.AreEqual(1, HomeStretchBot.SafeMove(Table(Inter(), 3, new[] { S, 30, 12, S }), Red).Horse);
            Assert.AreEqual(1, HomeStretchBot.SafeMove(Table(Viet(), 1, new[] { S, Gate, 30, S }), Red).Horse);
        }

        [Test]
        public void BotGames_AllFinishAndReplayTheSame([Values(2, 3, 4)] int players, [Values] bool vietnamese, [Values(2, 4)] int horses, [Values] bool pair)
        {
            for (ulong seed = 0; seed < 25; seed++)
            {
                var config = new HomeStretchConfig { TwoDice = pair, IsVietnamese = vietnamese, Horses = horses, ExtraAfterCapture = seed % 2 == 0, ExtraAfterHome = seed % 3 == 0 };
                var game = new HomeStretchGame(config, players, seed);
                for (int i = 0; i < 100000 && !game.IsOver; i++)
                {
                    int seat = game.State.Turn;
                    HomeStretchMove move = seed % 2 == 0 ? HomeStretchBot.Choose(game, seat) : HomeStretchBot.SafeMove(game, seat);
                    Assert.IsTrue(game.Apply(move), "Refused: " + move);
                    CheckBoard(game);
                }
                Assert.IsTrue(game.IsOver, "Never ended: seed " + seed);
                var replay = new HomeStretchGame(config, players, seed);
                foreach (HomeStretchMove move in game.History) Assert.IsTrue(replay.Apply(move));
                CollectionAssert.AreEqual(game.State.Steps, replay.State.Steps);
                Assert.AreEqual(game.State.Winner, replay.State.Winner);
            }
        }

        private static void CheckBoard(HomeStretchGame game)
        {
            var taken = new HashSet<int>();
            for (int seat = 0; seat < game.Players; seat++)
            {
                for (int horse = 0; horse < game.Config.Horses; horse++)
                {
                    int step = game.State.Steps[seat, horse];
                    Assert.IsTrue(step >= S && step <= Home);
                    if (game.Config.IsVietnamese && step >= 0) Assert.IsTrue(taken.Add(step <= Gate ? game.IndexOf(seat, horse) : 100 * (seat + 1) + step), "Two horses on one square.");
                }
            }
        }
    }
}
