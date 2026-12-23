using System.Collections.Generic;
using System.Linq;
using BaseGame.Rules;
using BaseGame.Rules.ShortFuse;
using NUnit.Framework;

namespace BaseGame.Tests
{
    /// <summary>The rules of Short Fuse and its bots (design doc: Next games).</summary>
    public class ShortFuseRulesTests
    {
        private const int Nobody = ShortFuseState.None;

        // Player 0 has the turn. The deck is given with its top card first.
        private static ShortFuseGame Start(int players, FuseCard[] hand, params FuseCard[] deck)
        {
            var game = new ShortFuseGame(new ShortFuseConfig(), players, 1);
            ShortFuseState s = game.State;
            s.Turn = 0;
            foreach (List<FuseCard> cards in s.Hands) cards.Clear();
            s.Hands[0].AddRange(hand);
            for (int seat = 1; seat < players; seat++) s.Hands[seat].AddRange(new[] { FuseCard.WaterBucket, FuseCard.Pizza });
            if (deck.Length == 0) deck = new[] { FuseCard.Cookie, FuseCard.Popcorn, FuseCard.Pizza, FuseCard.Burger, FuseCard.Firecracker };
            s.Deck.Clear();
            s.Deck.AddRange(deck.Reverse());
            return game;
        }

        private static FuseCard[] Cards(params FuseCard[] cards) => cards;
        private static bool Play(ShortFuseGame game, FuseCard card, int target = Nobody) => game.Apply(new ShortFuseMove(game.State.Turn, ShortFuseAction.Play, card, target));
        private static bool NoWay(ShortFuseGame game, int seat) => game.Apply(new ShortFuseMove(seat, ShortFuseAction.NoWay));
        private static void Close(ShortFuseGame game) => Assert.IsTrue(game.Apply(new ShortFuseMove(Nobody, ShortFuseAction.CloseWindow)));
        private static bool Draw(ShortFuseGame game) => game.Apply(new ShortFuseMove(game.State.Turn, ShortFuseAction.Draw));
        private static bool Hide(ShortFuseGame game, int above) => game.Apply(new ShortFuseMove(game.State.Turn, ShortFuseAction.Hide, target: above));

        private static void PlayOut(ShortFuseGame game, FuseCard card, int target = Nobody)
        {
            Assert.IsTrue(Play(game, card, target), card.ToString());
            Close(game);
        }

        [Test]
        public void Setup_EveryoneGetsSevenCardsAndABucket([Range(2, 6)] int players)
        {
            var game = new ShortFuseGame(new ShortFuseConfig(), players, 7);
            ShortFuseState s = game.State;
            foreach (List<FuseCard> hand in s.Hands)
            {
                Assert.AreEqual(8, hand.Count);
                Assert.AreEqual(1, hand.Count(card => card == FuseCard.WaterBucket));
                Assert.IsFalse(hand.Contains(FuseCard.Firecracker));
            }
            Assert.AreEqual(players - 1, s.Deck.Count(card => card == FuseCard.Firecracker));
            Assert.AreEqual(players == 6 ? 3 : players == 5 ? 1 : 2, s.Deck.Count(card => card == FuseCard.WaterBucket));
            Assert.AreEqual(players - 1, game.Firecrackers);
        }

        [Test]
        public void Draw_GivesTheTopCardAndEndsTheTurn()
        {
            ShortFuseGame game = Start(3, Cards());
            Assert.IsTrue(Draw(game));
            CollectionAssert.AreEqual(Cards(FuseCard.Cookie), game.State.Hands[0]);
            Assert.AreEqual(1, game.State.Turn);
        }

        [Test]
        public void Firecracker_WithoutABucketPutsYouOut()
        {
            ShortFuseGame game = Start(3, Cards(FuseCard.Shake), FuseCard.Firecracker, FuseCard.Cookie, FuseCard.Firecracker);
            Draw(game);
            Assert.IsTrue(game.IsOut(0));
            Assert.IsEmpty(game.State.Hands[0]);
            Assert.AreEqual(1, game.State.Turn);
            Assert.AreEqual(1, game.Firecrackers);
            Assert.AreEqual(3, game.PlaceOf(0));
        }

        [Test]
        public void Firecracker_TheLastPlayerLeftWins()
        {
            ShortFuseGame game = Start(2, Cards(), FuseCard.Firecracker);
            Draw(game);
            Assert.IsTrue(game.IsOver);
            Assert.AreEqual(1, game.PlaceOf(1));
            Assert.AreEqual(2, game.PlaceOf(0));
            Assert.IsFalse(Draw(game));
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(4)]
        public void Bucket_SavesYouAndTheFirecrackerGoesWhereYouHideIt(int above)
        {
            ShortFuseGame game = Start(2, Cards(FuseCard.WaterBucket), FuseCard.Firecracker, FuseCard.Cookie, FuseCard.Popcorn, FuseCard.Pizza, FuseCard.Burger);
            Draw(game);
            Assert.AreEqual(ShortFuseStep.Hide, game.State.Step);
            Assert.IsFalse(game.State.Hands[0].Contains(FuseCard.WaterBucket));
            Assert.IsFalse(Hide(game, 5));
            Assert.IsTrue(Hide(game, above));
            Assert.AreEqual(1, game.State.Turn);
            for (int i = 0; i < above; i++) Assert.AreNotEqual(FuseCard.Firecracker, game.State.Deck[game.State.Deck.Count - 1 - i]);
            Assert.AreEqual(FuseCard.Firecracker, game.State.Deck[game.State.Deck.Count - 1 - above]);
        }

        [Test]
        public void PassTheBox_NextPlayerTakesTwoTurnsAndItStacks()
        {
            ShortFuseGame game = Start(3, Cards(FuseCard.PassTheBox));
            game.State.Hands[1].AddRange(Cards(FuseCard.PassTheBox, FuseCard.PassTheBox));
            PlayOut(game, FuseCard.PassTheBox);
            Assert.AreEqual((1, 2), (game.State.Turn, game.State.TurnsLeft));
            Draw(game);
            Assert.AreEqual((1, 1), (game.State.Turn, game.State.TurnsLeft));
            PlayOut(game, FuseCard.PassTheBox);
            Assert.AreEqual((2, 3), (game.State.Turn, game.State.TurnsLeft), "The turn that was left goes along.");
        }

        [Test]
        public void Tiptoe_EndsOneTurnWithoutDrawing()
        {
            ShortFuseGame game = Start(2, Cards(FuseCard.Tiptoe, FuseCard.Tiptoe));
            game.State.TurnsLeft = 2;
            game.State.IsBoxed = true;
            int deck = game.State.Deck.Count;
            PlayOut(game, FuseCard.Tiptoe);
            Assert.AreEqual((0, 1), (game.State.Turn, game.State.TurnsLeft));
            PlayOut(game, FuseCard.Tiptoe);
            Assert.AreEqual((1, 1), (game.State.Turn, game.State.TurnsLeft));
            Assert.AreEqual(deck, game.State.Deck.Count);
        }

        [Test]
        public void Peek_ShowsTheTopThreeToYouOnly()
        {
            ShortFuseGame game = Start(2, Cards(FuseCard.Peek));
            PlayOut(game, FuseCard.Peek);
            CollectionAssert.AreEqual(Cards(FuseCard.Cookie, FuseCard.Popcorn, FuseCard.Pizza), game.State.Known[0]);
            Assert.IsEmpty(game.State.Known[1]);
            Assert.AreEqual(0, game.State.Turn);
            Draw(game);
            CollectionAssert.AreEqual(Cards(FuseCard.Popcorn, FuseCard.Pizza), game.State.Known[0]);
        }

        [Test]
        public void Shake_KeepsTheCardsAndForgetsWhatWasPeeked()
        {
            ShortFuseGame game = Start(2, Cards(FuseCard.Peek, FuseCard.Shake));
            List<FuseCard> before = game.State.Deck.ToList();
            PlayOut(game, FuseCard.Peek);
            PlayOut(game, FuseCard.Shake);
            Assert.IsEmpty(game.State.Known[0]);
            CollectionAssert.AreEquivalent(before, game.State.Deck);
        }

        [Test]
        public void Gimme_TheOtherPlayerChoosesTheCard()
        {
            ShortFuseGame game = Start(3, Cards(FuseCard.Gimme));
            PlayOut(game, FuseCard.Gimme, 2);
            Assert.AreEqual(2, game.Decider);
            Assert.IsFalse(game.Apply(new ShortFuseMove(1, ShortFuseAction.Give, FuseCard.Pizza)));
            Assert.IsFalse(game.Apply(new ShortFuseMove(2, ShortFuseAction.Give, FuseCard.Shake)));
            Assert.IsTrue(game.Apply(new ShortFuseMove(2, ShortFuseAction.Give, FuseCard.Pizza)));
            CollectionAssert.AreEqual(Cards(FuseCard.Pizza), game.State.Hands[0]);
            Assert.AreEqual((0, ShortFuseStep.Turn), (game.State.Turn, game.State.Step));
        }

        [Test]
        public void Snacks_NeedTwoOfTheSameAndTakeARandomCard()
        {
            ShortFuseGame game = Start(2, Cards(FuseCard.Cookie, FuseCard.Popcorn, FuseCard.Popcorn));
            Assert.IsFalse(Play(game, FuseCard.Cookie, 1));
            Assert.IsFalse(Play(game, FuseCard.Popcorn, 0));
            PlayOut(game, FuseCard.Popcorn, 1);
            Assert.AreEqual(2, game.State.Hands[0].Count);
            Assert.AreEqual(1, game.State.Hands[1].Count);
            Assert.AreEqual(2, game.State.Discard.Count);
        }

        [Test]
        public void NoWay_CancelsTheCard()
        {
            ShortFuseGame game = Start(3, Cards(FuseCard.Tiptoe));
            game.State.Hands[2].Add(FuseCard.NoWay);
            Play(game, FuseCard.Tiptoe);
            Assert.IsFalse(NoWay(game, 1), "Nobody can say it without the card.");
            Assert.IsTrue(NoWay(game, 2));
            Close(game);
            Assert.AreEqual((0, ShortFuseStep.Turn), (game.State.Turn, game.State.Step));
            Assert.IsEmpty(game.State.Hands[0]);
        }

        [Test]
        public void NoWay_CanBeCancelledByAnother()
        {
            ShortFuseGame game = Start(3, Cards(FuseCard.Tiptoe, FuseCard.NoWay));
            game.State.Hands[2].AddRange(Cards(FuseCard.NoWay, FuseCard.NoWay));
            Play(game, FuseCard.Tiptoe);
            Assert.IsFalse(NoWay(game, 0), "Not against your own card.");
            Assert.IsTrue(NoWay(game, 2));
            Assert.IsFalse(NoWay(game, 2), "Not against your own No Way.");
            Assert.IsTrue(NoWay(game, 0));
            Close(game);
            Assert.AreEqual(1, game.State.Turn);
        }

        [Test]
        public void NoWay_WorksOnEveryCardButNotOnDrawing()
        {
            foreach (FuseCard card in Cards(FuseCard.PassTheBox, FuseCard.Tiptoe, FuseCard.Shake, FuseCard.Peek, FuseCard.Gimme, FuseCard.Cookie))
            {
                ShortFuseGame game = Start(2, Cards(card, card));
                game.State.Hands[1].Add(FuseCard.NoWay);
                Assert.IsFalse(NoWay(game, 1));
                Assert.IsTrue(Play(game, card, 1));
                Assert.IsTrue(NoWay(game, 1), card.ToString());
                Close(game);
                Assert.AreEqual((0, 1), (game.State.Turn, game.State.TurnsLeft));
                Assert.AreEqual(2, game.State.Hands[1].Count);
                Assert.IsEmpty(game.State.Known[0]);
            }
        }

        [Test]
        public void Gimme_WhenTheTargetPlayedTheirLastCardNothingHappens()
        {
            ShortFuseGame game = Start(2, Cards(FuseCard.Gimme, FuseCard.NoWay));
            game.State.Hands[1].Clear();
            game.State.Hands[1].Add(FuseCard.NoWay);
            Play(game, FuseCard.Gimme, 1);
            NoWay(game, 1);
            NoWay(game, 0);
            Close(game);
            Assert.AreEqual(ShortFuseStep.Turn, game.State.Step);
        }

        [Test]
        public void Ghosts_SendACardOnceARoundButNeverABucket()
        {
            ShortFuseGame game = Start(3, Cards(FuseCard.WaterBucket), Enumerable.Repeat(FuseCard.Cookie, 20).ToArray());
            game.State.Out.Add(1);
            game.State.Hands[1].Clear();
            game.State.Discard.AddRange(Cards(FuseCard.WaterBucket, FuseCard.Peek));
            Assert.IsFalse(game.Apply(new ShortFuseMove(0, ShortFuseAction.Vote, target: 2)), "The living do not vote.");
            Assert.IsFalse(game.Apply(new ShortFuseMove(1, ShortFuseAction.Vote, target: 1)));
            Assert.IsTrue(game.Apply(new ShortFuseMove(1, ShortFuseAction.Vote, target: 2)));
            Assert.IsFalse(game.Apply(new ShortFuseMove(1, ShortFuseAction.Vote, target: 0)));
            Draw(game);
            Draw(game);
            Assert.IsTrue(game.State.Hands[2].Contains(FuseCard.Peek));
            CollectionAssert.AreEqual(Cards(FuseCard.WaterBucket), game.State.Discard);
            Assert.IsTrue(game.Apply(new ShortFuseMove(1, ShortFuseAction.Vote, target: 0)), "A new round, a new vote.");
        }

        // ---- Bots ----

        private static ShortFuseGame BotGame(int players, ulong seed)
        {
            var game = new ShortFuseGame(new ShortFuseConfig(), players, seed);
            var random = new Pcg32(seed + 77);
            int total = game.State.Deck.Count + game.State.Hands.Sum(hand => hand.Count);
            for (int i = 0; i < 5000 && !game.IsOver; i++)
            {
                if (game.State.Step == ShortFuseStep.Window)
                {
                    int says = Enumerable.Range(0, players).FirstOrDefault(seat => ShortFuseBot.WantsNoWay(game, seat, random));
                    if (!game.Apply(new ShortFuseMove(says, ShortFuseAction.NoWay)) || random.Next(3) == 0) Close(game);
                    continue;
                }
                foreach (int ghost in game.State.Out.ToArray()) game.Apply(new ShortFuseMove(ghost, ShortFuseAction.Vote, target: ShortFuseBot.VoteFor(game, random)));
                ShortFuseMove move = ShortFuseBot.Choose(game, game.Decider, random);
                Assert.IsTrue(game.Apply(move), move + " in " + game.State.Step);
                int now = game.State.Deck.Count + game.State.Hands.Sum(hand => hand.Count) + game.State.Discard.Count + game.State.Out.Count + (game.State.Step == ShortFuseStep.Hide ? 1 : 0);
                Assert.AreEqual(total, now, "No card gets lost or appears.");
            }
            return game;
        }

        [Test]
        public void Bots_TwoHundredGamesFinishAndNoSeatWinsFarMoreThanItsShare([Range(2, 6)] int players)
        {
            const int games = 200;
            var wins = new int[players];
            for (ulong seed = 0; seed < games; seed++)
            {
                ShortFuseGame game = BotGame(players, seed);
                Assert.IsTrue(game.IsOver);
                wins[Enumerable.Range(0, players).First(seat => game.PlaceOf(seat) == 1)]++;
            }
            float share = games / (float)players;
            Assert.Less(wins.Max(), share * 1.5f, string.Join(", ", wins));
            Assert.Greater(wins.Min(), share * 0.5f, string.Join(", ", wins));
        }

        [Test]
        public void Bots_EscapeAFirecrackerTheyHaveSeen()
        {
            ShortFuseGame game = Start(3, Cards(FuseCard.Tiptoe, FuseCard.WaterBucket), FuseCard.Firecracker, FuseCard.Cookie, FuseCard.Firecracker);
            game.State.Known[0].Add(FuseCard.Firecracker);
            Assert.AreEqual(FuseCard.Tiptoe, ShortFuseBot.Choose(game, 0, new Pcg32(1)).Card);
        }

        [Test]
        public void Bots_DoNotKnowWhatTheyHaveNotSeen()
        {
            // The same choice whether the next card is a Firecracker or not.
            for (ulong seed = 0; seed < 50; seed++)
            {
                ShortFuseGame safe = Start(3, Cards(FuseCard.Tiptoe, FuseCard.WaterBucket), FuseCard.Cookie, FuseCard.Firecracker, FuseCard.Firecracker);
                ShortFuseGame danger = Start(3, Cards(FuseCard.Tiptoe, FuseCard.WaterBucket), FuseCard.Firecracker, FuseCard.Firecracker, FuseCard.Cookie);
                Assert.AreEqual(ShortFuseBot.Choose(safe, 0, new Pcg32(seed)).ToString(), ShortFuseBot.Choose(danger, 0, new Pcg32(seed)).ToString());
            }
        }

        [Test]
        public void Bots_GiveAwayASnackAndKeepTheBucket()
        {
            ShortFuseGame game = Start(2, Cards(FuseCard.Gimme));
            PlayOut(game, FuseCard.Gimme, 1);
            Assert.AreEqual(FuseCard.Pizza, ShortFuseBot.Choose(game, 1, new Pcg32(1)).Card);
        }
    }
}
