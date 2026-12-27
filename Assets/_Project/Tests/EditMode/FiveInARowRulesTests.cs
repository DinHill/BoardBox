using System.Collections.Generic;
using BaseGame.Rules.FiveInARow;
using NUnit.Framework;

namespace BaseGame.Tests
{
    /// <summary>The rules of Five in a Row and its bots (design doc: Next games).</summary>
    public class FiveInARowRulesTests
    {
        private const int Size = 15;
        private const int X = 0;
        private const int O = 1;

        private static int At(int column, int row) => column + row * Size;

        // A row of the paper as text: X, O or a dot.
        private static void Write(FiveInARowGame game, int column, int row, string marks, int stepX = 1, int stepY = 0)
        {
            for (int i = 0; i < marks.Length; i++)
            {
                if (marks[i] != '.') game.State.Board.Set(At(column + i * stepX, row + i * stepY), marks[i] == 'X' ? X : O);
            }
        }

        private static FiveInARowGame Start(int players = 2, bool blocked = true, int wins = 2) =>
            new FiveInARowGame(new FiveInARowConfig { IsBlockedRule = blocked, WinsNeeded = wins }, players, 1);

        private static bool XWins(FiveInARowGame game, int square)
        {
            Assert.IsTrue(game.Place(game.State.Playing[X], square));
            return game.State.GameWinner == game.State.Playing[X];
        }

        [TestCase(1, 0)]
        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(1, -1)]
        public void Five_InEveryDirectionWins(int stepX, int stepY)
        {
            FiveInARowGame game = Start();
            Write(game, 6, 6, "XX.XX", stepX, stepY);
            Assert.IsTrue(XWins(game, At(6 + 2 * stepX, 6 + 2 * stepY)));
            Assert.AreEqual(2, game.Events.Count);
            CollectionAssert.AreEquivalent(new[] { At(6, 6), At(6 + 4 * stepX, 6 + 4 * stepY) }, new[] { game.State.LineFrom, game.State.LineTo });
        }

        [Test]
        public void Four_DoesNotWin()
        {
            FiveInARowGame game = Start();
            Write(game, 4, 4, "X.XX");
            Assert.IsFalse(XWins(game, At(5, 4)));
            Assert.AreEqual(O, game.State.Turn);
        }

        [TestCase("OXX.XXO", 3, true, false)]
        [TestCase("OXX.XXO", 3, false, true)]
        [TestCase("OXX.XX.", 3, true, true)]
        [TestCase(".XX.XXO", 3, true, true)]
        [TestCase("OXX.XXXO", 3, true, true)]
        [TestCase("OXX.XXXXO", 3, true, true)]
        public void BlockedAtBothEnds_OnlyStopsExactlyFive(string row, int gap, bool rule, bool wins)
        {
            FiveInARowGame game = Start(blocked: rule);
            Write(game, 3, 7, row);
            Assert.AreEqual(wins, XWins(game, At(3 + gap, 7)));
        }

        [TestCase(0)]
        [TestCase(10)]
        public void TheEdgeIsNotABlock(int column)
        {
            FiveInARowGame game = Start();
            Write(game, column, 0, "XX.XX");
            Write(game, column == 0 ? 5 : 9, 0, "O");
            Assert.IsTrue(XWins(game, At(column + 2, 0)));
        }

        [Test]
        public void LinesDoNotGoAroundTheEdge()
        {
            FiveInARowGame game = Start();
            Write(game, 12, 3, "XXX");
            Write(game, 0, 4, "X");
            Assert.IsFalse(XWins(game, At(1, 4)));
        }

        [Test]
        public void Place_NeedsYourTurnAndAnEmptySquare()
        {
            FiveInARowGame game = Start();
            int first = game.State.Playing[X];
            Assert.IsFalse(game.Place(1 - first, 0));
            Assert.IsFalse(game.Place(first, -1));
            Assert.IsFalse(game.Place(first, Size * Size));
            Assert.IsTrue(game.Place(first, 0));
            Assert.IsFalse(game.Place(1 - first, 0));
            Assert.AreEqual(1 - first, game.Decider);
        }

        // Pairs of marks that shift every row: nobody ever has three in a line of any use.
        private static void FillButOne(FiveInARowGame game)
        {
            for (int row = 0; row < Size; row++)
            {
                for (int column = 0; column < Size; column++) game.State.Board.Set(At(column, row), (column / 2 + row) % 2);
            }
            game.State.Board.Set(0, FiveInARowBoard.Empty);
        }

        [Test]
        public void AFullPaperIsADrawAndTheOtherPlayerStarts()
        {
            FiveInARowGame game = Start();
            int first = game.State.Playing[X];
            FillButOne(game);
            Assert.IsFalse(XWins(game, 0));
            Assert.AreEqual(1, game.State.Draws);
            Assert.AreEqual(FiveInARowStep.BetweenGames, game.State.Step);
            Assert.IsTrue(game.StartNext());
            Assert.AreEqual(1 - first, game.State.Playing[X]);
            Assert.AreEqual(0, game.State.Board.Count);
        }

        [Test]
        public void WhenNobodyCanMakeFiveAnyMore_ItIsADrawBeforeThePaperIsFull()
        {
            FiveInARowGame game = Start();
            FillButOne(game);
            for (int row = 1; row < 4; row++) game.State.Board.Set(At(14, row * 4), FiveInARowBoard.Empty);
            XWins(game, 0);
            Assert.AreEqual(1, game.State.Draws);
            Assert.Less(game.State.Board.Count, game.State.Board.Squares);
        }

        [Test]
        public void ThreeDrawsEndTheMatch()
        {
            FiveInARowGame game = Start();
            for (int i = 0; i < 3; i++)
            {
                game.StartNext();
                FillButOne(game);
                XWins(game, 0);
            }
            Assert.IsTrue(game.IsOver);
            Assert.AreEqual(1, game.PlaceOf(0));
            Assert.AreEqual(1, game.PlaceOf(1));
        }

        [Test]
        public void ThreeDrawsDoNotEndTheMatchWhenOthersWait()
        {
            FiveInARowGame game = Start(3);
            for (int i = 0; i < 3; i++)
            {
                game.StartNext();
                FillButOne(game);
                XWins(game, 0);
            }
            Assert.AreEqual(3, game.State.Draws);
            Assert.IsFalse(game.IsOver);
            Assert.IsTrue(game.StartNext());
        }

        private static void Win(FiveInARowGame game, int mark)
        {
            if (game.State.Turn != mark) game.Place(game.Decider, At(14, 14));
            Write(game, 3, 3, mark == X ? "XXXX" : "OOOO");
            Assert.IsTrue(game.Place(game.Decider, At(7, 3)));
        }

        [Test]
        public void TwoPlayers_TheLoserStartsAndTwoWinsEndTheMatch()
        {
            FiveInARowGame game = Start();
            int winner = game.State.Playing[X];
            Win(game, X);
            Assert.IsFalse(game.IsOver);
            game.StartNext();
            Assert.AreEqual(1 - winner, game.State.Playing[X]);
            Win(game, O);
            Assert.IsTrue(game.IsOver);
            Assert.AreEqual(1, game.PlaceOf(winner));
            Assert.AreEqual(2, game.PlaceOf(1 - winner));
            Assert.IsFalse(game.StartNext());
        }

        [Test]
        public void MorePlayers_TheWinnerStaysAndTheNewcomerStarts()
        {
            FiveInARowGame game = Start(4);
            int winner = game.State.Playing[O];
            int loser = game.State.Playing[X];
            int next = game.State.Queue[0], waiting = game.State.Queue[1];
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, new[] { winner, loser, next, waiting });
            CollectionAssert.AreEqual(Start(4).State.Queue, game.State.Queue);
            Win(game, O);
            game.StartNext();
            Assert.AreEqual(next, game.State.Playing[X]);
            Assert.AreEqual(winner, game.State.Playing[O]);
            CollectionAssert.AreEqual(new[] { waiting, loser }, game.State.Queue);
            Assert.AreEqual(FiveInARowState.None, game.MarkOf(waiting));
        }

        [Test]
        public void MorePlayers_AfterADrawTheOneWhoWasThereLongerLeaves()
        {
            FiveInARowGame game = Start(3);
            int next = game.State.Queue[0];
            int leaves = game.State.Playing[O];
            int stays = game.State.Playing[X];
            FillButOne(game);
            XWins(game, 0);
            game.StartNext();
            Assert.AreEqual(next, game.State.Playing[X]);
            Assert.AreEqual(stays, game.State.Playing[O]);
            CollectionAssert.AreEqual(new[] { leaves }, game.State.Queue);
        }

        // ---- Bots ----

        [Test]
        public void Bots_NormalAndHardTakeAWinAndBlockOne([Values(FiveInARowLevel.Normal, FiveInARowLevel.Hard)] FiveInARowLevel level)
        {
            for (ulong seed = 0; seed < 20; seed++)
            {
                FiveInARowGame game = Start();
                Write(game, 3, 3, "OOOO.");
                Write(game, 2, 3, "X");
                var bot = new FiveInARowBot(game.Config, seed);
                Assert.AreEqual(At(7, 3), bot.Choose(game.State.Board, X, level), "It has to block.");
                Write(game, 0, 9, "XXXX.");
                Assert.AreEqual(At(4, 9), bot.Choose(game.State.Board, X, level), "Its own win comes first.");
            }
        }

        [Test]
        public void Bots_DoNotBlockAFiveThatWouldNotWin()
        {
            FiveInARowGame game = Start();
            Write(game, 2, 3, "XOOOO.X");
            var found = new List<int>();
            game.State.Board.WinningSquares(O, found);
            Assert.IsEmpty(found);
        }

        [Test]
        public void Bots_HardFindsAForcedWin()
        {
            // A four one way makes the three the other way open at both ends.
            FiveInARowGame game = Start();
            Write(game, 2, 7, "OXXX");
            Write(game, 6, 8, "XX", 0, 1);
            Write(game, 6, 4, "X", 0, 1);
            Write(game, 1, 1, "O.O.O");
            var bot = new FiveInARowBot(game.Config, 1);
            int square = bot.Choose(game.State.Board, X, FiveInARowLevel.Hard);
            game.State.Board.Set(square, X);
            var found = new List<int>();
            game.State.Board.WinningSquares(X, found);
            Assert.IsNotEmpty(found, "The first move of the win is a four.");
        }

        [Test]
        public void Bots_LeaveTheBoardAsItWas()
        {
            FiveInARowGame game = PlayOut(FiveInARowLevel.Normal, FiveInARowLevel.Normal, 5, 20);
            int count = game.State.Board.Count;
            var before = new List<int>();
            for (int i = 0; i < game.State.Board.Squares; i++) before.Add(game.State.Board[i]);
            new FiveInARowBot(game.Config, 1).Choose(game.State.Board, game.State.Turn, FiveInARowLevel.Hard);
            for (int i = 0; i < before.Count; i++) Assert.AreEqual(before[i], game.State.Board[i]);
            Assert.AreEqual(count, game.State.Board.Count);
        }

        // Seat 0 plays at one level, seat 1 at the other. One game.
        private static FiveInARowGame PlayOut(FiveInARowLevel seat0, FiveInARowLevel seat1, ulong seed, int moves = int.MaxValue)
        {
            var game = new FiveInARowGame(new FiveInARowConfig { WinsNeeded = 1, DrawLimit = 1 }, 2, seed);
            var bot = new FiveInARowBot(game.Config, seed + 1000);
            while (!game.IsOver && moves-- > 0)
                Assert.IsTrue(game.Place(game.Decider, bot.Choose(game.State.Board, game.State.Turn, game.Decider == 0 ? seat0 : seat1)));
            return game;
        }

        // Hard thinks about half a second a game. 200 of its games were run once by hand on 2026-12-23.
        [TestCase(FiveInARowLevel.Easy, 200)]
        [TestCase(FiveInARowLevel.Normal, 200)]
        [TestCase(FiveInARowLevel.Hard, 8)]
        public void Bots_GamesFinishAtEveryLevel(FiveInARowLevel level, int games)
        {
            for (ulong seed = 0; seed < (ulong)games; seed++) Assert.IsTrue(PlayOut(level, level, seed).IsOver);
        }

        [TestCase(FiveInARowLevel.Hard, FiveInARowLevel.Normal, 16)]
        [TestCase(FiveInARowLevel.Normal, FiveInARowLevel.Easy, 100)]
        public void Bots_TheBetterLevelWinsMostGames(FiveInARowLevel better, FiveInARowLevel worse, int games)
        {
            int won = 0, lost = 0;
            for (ulong seed = 0; seed < (ulong)games; seed++)
            {
                FiveInARowGame game = PlayOut(better, worse, seed);
                if (game.State.GameWinner == 0) won++;
                else if (game.State.GameWinner == 1) lost++;
            }
            Assert.Greater(won, games / 2, "Won " + won + ", lost " + lost);
        }
    }
}
