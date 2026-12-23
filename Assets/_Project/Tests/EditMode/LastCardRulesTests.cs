using System.Collections.Generic;
using System.Linq;
using BaseGame.Rules;
using BaseGame.Rules.LastCard;
using NUnit.Framework;

namespace BaseGame.Tests
{
    /// <summary>Every rule of the design doc's Last Card tab. Each test sets the table up by hand, then plays.</summary>
    public class LastCardRulesTests
    {
        private const CardColour R = CardColour.Red, B = CardColour.Blue, G = CardColour.Green, Y = CardColour.Yellow;
        private static readonly PlayingCard Wild = new PlayingCard(CardColour.Wild, CardKind.Wild);
        private static readonly PlayingCard WildFour = new PlayingCard(CardColour.Wild, CardKind.WildDrawFour);

        private static PlayingCard N(CardColour colour, int number) => new PlayingCard(colour, CardKind.Number, number);
        private static PlayingCard Skip(CardColour colour) => new PlayingCard(colour, CardKind.Skip);
        private static PlayingCard Reverse(CardColour colour) => new PlayingCard(colour, CardKind.Reverse);
        private static PlayingCard Two(CardColour colour) => new PlayingCard(colour, CardKind.DrawTwo);

        /// <summary>Seat 0 to move, clockwise, on this top card. Seats without a hand here get two cards that fit nothing useful.</summary>
        private static LastCardGame Table(LastCardConfig config, int players, PlayingCard top, params PlayingCard[][] hands)
        {
            var game = new LastCardGame(config, players, 7);
            LastCardState s = game.State;
            for (int seat = 0; seat < players; seat++)
            {
                s.Hands[seat].Clear();
                s.Hands[seat].AddRange(seat < hands.Length ? hands[seat] : new[] { N(G, 1), N(G, 2), N(G, 3) });
            }
            s.Discard.Clear();
            s.Discard.Add(top);
            s.Colour = top.Colour;
            s.Turn = 0;
            s.Direction = 1;
            s.TurnsPlayed = 1;
            return game;
        }

        private static PlayingCard[] Hand(params PlayingCard[] cards) => cards;
        private static LastCardConfig NoStacking() => new LastCardConfig { Stacking = false };

        private static void Do(LastCardGame game, int seat, LastCardAction action, PlayingCard card = default, CardColour colour = default, int target = -1) =>
            Assert.IsTrue(game.Apply(new LastCardMove(seat, action, card, colour, target)), "Refused: " + seat + " " + action + " " + card);

        private static void Refused(LastCardGame game, int seat, LastCardAction action, PlayingCard card = default, CardColour colour = default, int target = -1) =>
            Assert.IsFalse(game.Apply(new LastCardMove(seat, action, card, colour, target)), "Should be refused: " + seat + " " + action + " " + card);

        private static int Cards(LastCardGame game, int seat) => game.State.Hands[seat].Count;

        // ---- Setting up ----

        [Test]
        public void Deck_Has108CardsWorth1240Points()
        {
            var config = new LastCardConfig();
            var game = new LastCardGame(config, 4, 1);
            var all = game.State.Hands.SelectMany(hand => hand).Concat(game.State.Deck).Concat(game.State.Discard).ToList();
            Assert.AreEqual(108, all.Count);
            Assert.AreEqual(1240, config.Deck.Sum(line => line.Points * line.Copies * (line.Kind is CardKind.Wild or CardKind.WildDrawFour ? 1 : 4)));
            Assert.AreEqual(8, all.Count(card => card.IsWild));
        }

        [Test]
        public void Deal_GivesSevenEachAndStartsWithANumberLeftOfTheDealer([Values(2, 5, 8)] int players)
        {
            for (ulong seed = 0; seed < 50; seed++)
            {
                var game = new LastCardGame(new LastCardConfig(), players, seed);
                for (int seat = 0; seat < players; seat++) Assert.AreEqual(7, Cards(game, seat));
                Assert.AreEqual(CardKind.Number, game.Top.Kind);
                Assert.AreEqual((game.State.Dealer + 1) % players, game.State.Turn);
            }
        }

        [Test]
        public void Deal_SameSeedSameCards()
        {
            var a = new LastCardGame(new LastCardConfig(), 4, 99);
            var b = new LastCardGame(new LastCardConfig(), 4, 99);
            for (int seat = 0; seat < 4; seat++) CollectionAssert.AreEqual(a.State.Hands[seat], b.State.Hands[seat]);
            Assert.AreEqual(a.Top, b.Top);
        }

        // ---- A turn ----

        [Test]
        public void Play_MatchesByColourNumberOrSymbol()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5));
            Assert.IsTrue(game.Fits(N(R, 9)));
            Assert.IsTrue(game.Fits(N(B, 5)));
            Assert.IsTrue(game.Fits(Wild));
            Assert.IsFalse(game.Fits(N(B, 6)));
            Assert.IsTrue(Table(new LastCardConfig(), 3, Skip(R)).Fits(Skip(B)));
        }

        [Test]
        public void Play_OutOfTurnOrNotInHandIsRefusedAndChangesNothing()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5), Hand(N(B, 1), N(B, 2)), Hand(N(R, 1), N(R, 2)));
            Refused(game, 1, LastCardAction.Play, N(R, 1));
            Refused(game, 0, LastCardAction.Play, N(R, 1));
            Refused(game, 0, LastCardAction.Play, N(B, 1));
            Assert.AreEqual(0, game.State.Turn);
            Assert.AreEqual(0, game.History.Count);
        }

        [Test]
        public void Draw_PlayableCardMayBePlayedOrKept()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5), Hand(N(B, 1), N(B, 2)));
            game.State.Deck.Add(N(R, 8));
            Do(game, 0, LastCardAction.Draw);
            Assert.AreEqual(LastCardStep.DrawnCard, game.State.Step);
            Refused(game, 0, LastCardAction.Play, N(B, 1));
            Do(game, 0, LastCardAction.Keep);
            Assert.AreEqual(1, game.State.Turn);
            Assert.AreEqual(3, Cards(game, 0));
        }

        [Test]
        public void Draw_CardThatDoesNotFitEndsTheTurn()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5), Hand(N(R, 1), N(B, 2)));
            game.State.Deck.Add(N(G, 8));
            Do(game, 0, LastCardAction.Draw);
            Assert.AreEqual(1, game.State.Turn);
        }

        // ---- Card effects ----

        [Test]
        public void Skip_SkipsOnePlayerAndWithTwoYouPlayAgain()
        {
            LastCardGame game = Table(new LastCardConfig(), 4, N(R, 5), Hand(Skip(R), N(B, 1), N(B, 2)));
            Do(game, 0, LastCardAction.Play, Skip(R));
            Assert.AreEqual(2, game.State.Turn);
            LastCardGame two = Table(new LastCardConfig(), 2, N(R, 5), Hand(Skip(R), N(B, 1), N(B, 2)));
            Do(two, 0, LastCardAction.Play, Skip(R));
            Assert.AreEqual(0, two.State.Turn);
        }

        [Test]
        public void Reverse_TurnsRoundAndWithTwoYouPlayAgain()
        {
            LastCardGame game = Table(new LastCardConfig(), 4, N(R, 5), Hand(Reverse(R), N(B, 1), N(B, 2)));
            Do(game, 0, LastCardAction.Play, Reverse(R));
            Assert.AreEqual(3, game.State.Turn);
            Assert.AreEqual(-1, game.State.Direction);
            LastCardGame two = Table(new LastCardConfig(), 2, N(R, 5), Hand(Reverse(R), N(B, 1), N(B, 2)));
            Do(two, 0, LastCardAction.Play, Reverse(R));
            Assert.AreEqual(0, two.State.Turn);
        }

        [Test]
        public void DrawTwo_WithoutStackingDrawsAndSkips()
        {
            LastCardGame game = Table(NoStacking(), 4, N(R, 5), Hand(Two(R), N(B, 1), N(B, 2)), Hand(Two(B), N(B, 3)));
            Do(game, 0, LastCardAction.Play, Two(R));
            Assert.AreEqual(4, Cards(game, 1));
            Assert.AreEqual(2, game.State.Turn);
        }

        [Test]
        public void Wild_NextCardMustMatchTheNamedColour()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5), Hand(Wild, N(B, 1), N(B, 2)), Hand(N(G, 4), N(R, 5), N(G, 6)));
            Do(game, 0, LastCardAction.Play, Wild);
            Assert.AreEqual(LastCardStep.PickColour, game.State.Step);
            Refused(game, 0, LastCardAction.PickColour, colour: CardColour.Wild);
            Do(game, 0, LastCardAction.PickColour, colour: G);
            Refused(game, 1, LastCardAction.Play, N(R, 5));
            Do(game, 1, LastCardAction.Play, N(G, 4));
        }

        // ---- Challenge ----

        [Test]
        public void Challenge_BlufferDrawsFourAndChallengerPlaysOn()
        {
            LastCardGame game = Table(NoStacking(), 4, N(R, 5), Hand(WildFour, N(R, 1), N(B, 2)));
            Do(game, 0, LastCardAction.Play, WildFour);
            Do(game, 0, LastCardAction.PickColour, colour: G);
            Assert.AreEqual(LastCardStep.Challenge, game.State.Step);
            Assert.AreEqual(R, game.State.ColourBefore, "what the challenge is about");
            Do(game, 1, LastCardAction.Challenge);
            Assert.AreEqual(6, Cards(game, 0));
            Assert.AreEqual(1, game.State.Turn);
            Assert.AreEqual(G, game.State.Colour);
            Do(game, 1, LastCardAction.Play, N(G, 1));
        }

        [Test]
        public void Challenge_LegalPlayCostsSixAndTheTurn()
        {
            // The same number in another colour and another Wild do not make it a bluff.
            LastCardGame game = Table(NoStacking(), 4, N(R, 5), Hand(WildFour, N(B, 5), Wild));
            Do(game, 0, LastCardAction.Play, WildFour);
            Do(game, 0, LastCardAction.PickColour, colour: G);
            Do(game, 1, LastCardAction.Challenge);
            Assert.AreEqual(9, Cards(game, 1));
            Assert.AreEqual(2, game.State.Turn);
        }

        [Test]
        public void Challenge_AcceptingCostsFourAndTheTurn()
        {
            LastCardGame game = Table(NoStacking(), 4, N(R, 5), Hand(WildFour, N(R, 1), N(B, 2)));
            Do(game, 0, LastCardAction.Play, WildFour);
            Do(game, 0, LastCardAction.PickColour, colour: G);
            Do(game, 1, LastCardAction.Draw);
            Assert.AreEqual(7, Cards(game, 1));
            Assert.AreEqual(2, game.State.Turn);
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        public void Challenge_IsNotOfferedWithStackingOrNoChallenge(bool stacking, bool noChallenge)
        {
            var config = new LastCardConfig { Stacking = stacking, NoChallenge = noChallenge };
            LastCardGame game = Table(config, 4, N(R, 5), Hand(WildFour, N(R, 1), N(B, 2)));
            Do(game, 0, LastCardAction.Play, WildFour);
            Do(game, 0, LastCardAction.PickColour, colour: G);
            Refused(game, game.State.Turn, LastCardAction.Challenge);
            Assert.AreEqual(stacking ? 4 : 0, game.State.Pending);
            Assert.AreEqual(stacking ? 1 : 2, game.State.Turn);
        }

        // ---- Last card! ----

        [Test]
        public void LastCard_NotCallingCanBeCaughtOnceForTwoCards()
        {
            LastCardGame game = Table(new LastCardConfig(), 4, N(R, 5), Hand(N(R, 1), N(B, 2)));
            Do(game, 0, LastCardAction.Play, N(R, 1));
            Refused(game, 0, LastCardAction.Catch, target: 0);
            Do(game, 2, LastCardAction.Catch, target: 0);
            Refused(game, 3, LastCardAction.Catch, target: 0);
            Assert.AreEqual(3, Cards(game, 0));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LastCard_CallBeforeOrAfterPlayingIsSafe(bool before)
        {
            LastCardGame game = Table(new LastCardConfig(), 4, N(R, 5), Hand(N(R, 1), N(B, 2)));
            if (before) Do(game, 0, LastCardAction.CallLastCard);
            Do(game, 0, LastCardAction.Play, N(R, 1));
            if (!before) Do(game, 0, LastCardAction.CallLastCard);
            Refused(game, 2, LastCardAction.Catch, target: 0);
        }

        [Test]
        public void LastCard_TheNextPlayClosesTheWindow()
        {
            LastCardGame game = Table(new LastCardConfig(), 4, N(R, 5), Hand(N(R, 1), N(B, 2)), Hand(N(R, 3), N(R, 4), N(R, 6)));
            Do(game, 0, LastCardAction.Play, N(R, 1));
            Do(game, 1, LastCardAction.Play, N(R, 3));
            Refused(game, 2, LastCardAction.Catch, target: 0);
        }

        [Test]
        public void LastCard_DrawingAPenaltyKeepsTheWindowOpen([Values] bool stacking)
        {
            LastCardGame game = Table(new LastCardConfig { Stacking = stacking }, 4, N(R, 5), Hand(Two(R), N(B, 2)));
            Do(game, 0, LastCardAction.Play, Two(R));
            if (stacking) Do(game, 1, LastCardAction.Draw);
            Do(game, 2, LastCardAction.Catch, target: 0);
        }

        [Test]
        public void LastCard_CallIsClearedWhenTheTurnEndsWithoutPlaying()
        {
            LastCardGame game = Table(new LastCardConfig(), 2, N(R, 5), Hand(N(B, 1), N(B, 2)), Hand(N(R, 1), N(R, 2), N(R, 3)));
            Do(game, 0, LastCardAction.CallLastCard);
            game.State.Deck.Add(N(G, 9));
            Do(game, 0, LastCardAction.Draw);
            Assert.AreEqual(-1, game.State.Called);
        }

        [Test]
        public void LastCard_DrawnThenPlayedStillOwesACall()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5), Hand(N(B, 1)));
            game.State.Deck.Add(N(R, 9));
            Do(game, 0, LastCardAction.Draw);
            Do(game, 0, LastCardAction.Play, N(R, 9));
            Do(game, 1, LastCardAction.Catch, target: 0);
        }

        // ---- Running out ----

        [Test]
        public void Reshuffle_HappensPartwayThroughAPenaltyAndKeepsTheTopAndItsColour()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, Wild);
            LastCardState s = game.State;
            s.Colour = B;
            s.Discard.InsertRange(0, new[] { N(R, 1), N(R, 2), N(R, 3), N(R, 4), Wild });
            s.Discard[s.Discard.Count - 1] = Two(B);
            s.Pending = 6;
            s.Deck.Clear();
            s.Deck.AddRange(new[] { N(Y, 1), N(Y, 2) });
            Do(game, 0, LastCardAction.Draw);
            Assert.AreEqual(9, Cards(game, 0));
            Assert.AreEqual(1, s.Deck.Count);
            Assert.AreEqual(1, s.Discard.Count);
            Assert.AreEqual(B, s.Colour);
        }

        [Test]
        public void Penalty_TakesWhatThereIsWhenCardsRunOut()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, Two(R));
            game.State.Pending = 6;
            game.State.Deck.Clear();
            game.State.Deck.AddRange(new[] { N(Y, 1), N(Y, 2), N(Y, 3) });
            Do(game, 0, LastCardAction.Draw);
            Assert.AreEqual(6, Cards(game, 0));
            Assert.AreEqual(1, game.State.Turn);
        }

        [Test]
        public void EveryonePassing_StopsTheRoundForTheFewestPoints()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5), Hand(N(B, 9)), Hand(N(B, 1)), Hand(N(B, 8)));
            game.State.Deck.Clear();
            for (int seat = 0; seat < 3; seat++) Do(game, seat, LastCardAction.Draw);
            Assert.IsTrue(game.IsGameOver);
            Assert.AreEqual(1, game.State.Winner);
        }

        [Test]
        public void EveryonePassing_ATieSharesFirstPlace()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5), Hand(N(B, 1)), Hand(N(G, 1)), Hand(N(B, 8)));
            game.State.Deck.Clear();
            for (int seat = 0; seat < 3; seat++) Do(game, seat, LastCardAction.Draw);
            Assert.AreEqual(-1, game.State.Winner);
            CollectionAssert.AreEqual(new[] { 1, 1, 3 }, new[] { game.PlaceOf(0), game.PlaceOf(1), game.PlaceOf(2) });
        }

        [Test]
        public void TooManyTurns_StopsTheRound()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5));
            game.State.TurnsPlayed = game.Config.MaxTurns;
            Do(game, 0, LastCardAction.DrawAndKeep);
            Assert.IsTrue(game.IsGameOver);
        }

        // ---- Winning ----

        [Test]
        public void LastCardIsDrawTwo_NextDrawsPendingToo()
        {
            LastCardGame game = Table(new LastCardConfig(), 4, Two(B), Hand(Two(R)), Hand(Two(G), N(G, 1)));
            game.State.Pending = 4;
            Do(game, 0, LastCardAction.Play, Two(R));
            Assert.IsTrue(game.IsGameOver);
            Assert.AreEqual(0, game.State.Winner);
            Assert.AreEqual(8, Cards(game, 1));
        }

        [Test]
        public void LastCardIsWildDrawFour_NoPickerNoChallenge()
        {
            LastCardGame game = Table(NoStacking(), 4, N(R, 5), Hand(WildFour));
            Do(game, 0, LastCardAction.Play, WildFour);
            Assert.IsTrue(game.IsGameOver);
            Assert.AreEqual(7, Cards(game, 1));
        }

        [Test]
        public void Places_FewestPointsFirstAndTheWinnerBeforeAZero()
        {
            LastCardGame game = Table(new LastCardConfig(), 4, N(R, 5), Hand(N(R, 1)), Hand(N(B, 0)), Hand(Wild), Hand(N(B, 9), N(G, 9)));
            Do(game, 0, LastCardAction.Play, N(R, 1));
            CollectionAssert.AreEqual(new[] { 1, 2, 4, 3 }, Enumerable.Range(0, 4).Select(game.PlaceOf));
        }

        [Test]
        public void Race_WinnerScoresTheOthersAndPlaysOnUntilTheTarget()
        {
            var config = new LastCardConfig { IsRace = true, RaceTarget = 100 };
            LastCardGame game = Table(config, 3, N(R, 5), Hand(N(R, 1)), Hand(Wild), Hand(N(B, 9)));
            int dealer = game.State.Dealer;
            Do(game, 0, LastCardAction.Play, N(R, 1));
            Assert.AreEqual(59, game.State.Scores[0]);
            Assert.IsTrue(game.IsRoundOver);
            Assert.IsFalse(game.IsGameOver);
            Do(game, -1, LastCardAction.NextRound);
            Assert.AreEqual((dealer + 1) % 3, game.State.Dealer);
            Assert.AreEqual(2, game.State.Round);
            game.State.Scores[0] = 99;
            game.State.Turn = 0;
            game.State.Hands[0].Clear();
            game.State.Hands[0].Add(Wild);
            Do(game, 0, LastCardAction.Play, Wild);
            Assert.IsTrue(game.IsGameOver);
        }

        // ---- House rules ----

        [Test]
        public void Stacking_PenaltiesAddUpUntilSomeoneDraws()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, N(R, 5), Hand(Two(R), N(B, 1), N(B, 2)), Hand(Two(G), N(G, 1), N(G, 2)));
            Do(game, 0, LastCardAction.Play, Two(R));
            Refused(game, 1, LastCardAction.DrawAndKeep);
            Do(game, 1, LastCardAction.Play, Two(G));
            Do(game, 2, LastCardAction.Draw);
            Assert.AreEqual(7, Cards(game, 2));
            Assert.AreEqual(0, game.State.Pending);
            Assert.AreEqual(0, game.State.Turn);
        }

        [Test]
        public void Stacking_OnlyTheSameDrawCardAnswers()
        {
            LastCardGame game = Table(new LastCardConfig(), 3, Two(R));
            game.State.Pending = 2;
            foreach (PlayingCard card in new[] { Skip(R), Reverse(R), N(R, 1), Wild, WildFour }) Assert.IsFalse(game.Fits(card), card.ToString());
            Assert.IsTrue(game.Fits(Two(B)));
        }

        [Test]
        public void Mix_DrawTwoOnWildDrawFourNeedsTheNamedColour()
        {
            LastCardGame game = Table(new LastCardConfig { Mix = true }, 3, WildFour);
            game.State.Pending = 4;
            game.State.Colour = B;
            Assert.IsFalse(game.Fits(Two(R)));
            Assert.IsTrue(game.Fits(Two(B)));
            Assert.IsTrue(game.Fits(WildFour));
            LastCardGame onTwo = Table(new LastCardConfig { Mix = true }, 3, Two(R));
            onTwo.State.Pending = 2;
            Assert.IsTrue(onTwo.Fits(WildFour));
        }

        [Test]
        public void DoublePlay_BothCount()
        {
            var config = new LastCardConfig { DoublePlay = true };
            LastCardGame skips = Table(config, 5, N(R, 5), Hand(Skip(R), Skip(R), N(B, 1), N(B, 2)));
            Do(skips, 0, LastCardAction.PlayTwo, Skip(R));
            Assert.AreEqual(3, skips.State.Turn);

            LastCardGame twos = Table(config, 4, N(R, 5), Hand(Two(R), Two(R), N(B, 1), N(B, 2)));
            Do(twos, 0, LastCardAction.PlayTwo, Two(R));
            Assert.AreEqual(4, twos.State.Pending);

            LastCardGame reverses = Table(config, 4, N(R, 5), Hand(Reverse(R), Reverse(R), N(B, 1), N(B, 2)));
            Do(reverses, 0, LastCardAction.PlayTwo, Reverse(R));
            Assert.AreEqual(1, reverses.State.Direction);
            Assert.AreEqual(1, reverses.State.Turn);
        }

        [Test]
        public void DoublePlay_WithTwoPlayersGivesOneExtraTurn()
        {
            LastCardGame game = Table(new LastCardConfig { DoublePlay = true }, 2, N(R, 5), Hand(Skip(R), Skip(R), N(B, 1), N(B, 2)));
            Do(game, 0, LastCardAction.PlayTwo, Skip(R));
            Assert.AreEqual(0, game.State.Turn);
        }

        [Test]
        public void DoublePlay_FromThreeOwesACallAndFromTwoWins()
        {
            var config = new LastCardConfig { DoublePlay = true };
            LastCardGame three = Table(config, 3, N(R, 5), Hand(N(R, 1), N(R, 1), N(B, 2)));
            Do(three, 0, LastCardAction.PlayTwo, N(R, 1));
            Assert.AreEqual(0, three.State.Exposed);
            LastCardGame two = Table(config, 3, N(R, 5), Hand(N(R, 1), N(R, 1)));
            Do(two, 0, LastCardAction.PlayTwo, N(R, 1));
            Assert.AreEqual(0, two.State.Winner);
        }

        [Test]
        public void DoublePlay_NotForWildsOrADrawnCard()
        {
            LastCardGame game = Table(new LastCardConfig { DoublePlay = true }, 3, N(R, 5), Hand(Wild, Wild, N(R, 9)));
            Refused(game, 0, LastCardAction.PlayTwo, Wild);
            game.State.Deck.Add(N(R, 9));
            Do(game, 0, LastCardAction.Draw);
            Refused(game, 0, LastCardAction.PlayTwo, N(R, 9));
        }

        [Test]
        public void DrawUntilPlay_StopsAtAPlayableCardAndASafeMoveDrawsOne()
        {
            var config = new LastCardConfig { DrawUntilPlay = true };
            LastCardGame game = Table(config, 3, N(R, 5), Hand(N(B, 1)));
            game.State.Deck.AddRange(new[] { Wild, N(G, 1), N(G, 2) });
            Do(game, 0, LastCardAction.Draw);
            Assert.AreEqual(4, Cards(game, 0));
            Assert.AreEqual(Wild, game.State.Drawn);

            LastCardGame idle = Table(config, 3, N(R, 5), Hand(N(B, 1)));
            Do(idle, 0, LastCardAction.DrawAndKeep);
            Assert.AreEqual(2, Cards(idle, 0));
        }

        [Test]
        public void SevenZero_SevenSwapsAndTheCallIsCheckedAfterwards()
        {
            var config = new LastCardConfig { SevenZero = true };
            LastCardGame game = Table(config, 3, N(R, 5), Hand(N(R, 7), N(B, 2)), Hand(N(G, 1), N(G, 2), N(G, 3), N(G, 4)));
            Do(game, 0, LastCardAction.Play, N(R, 7));
            Refused(game, 0, LastCardAction.PickSwap, target: 0);
            Do(game, 0, LastCardAction.PickSwap, target: 1);
            Assert.AreEqual(4, Cards(game, 0));
            Assert.AreEqual(1, Cards(game, 1));
            Assert.AreEqual(-1, game.State.Exposed);
        }

        [Test]
        public void SevenZero_ZeroPassesHandsInTheDirectionOfPlay([Values(1, -1)] int direction)
        {
            LastCardGame game = Table(new LastCardConfig { SevenZero = true }, 3, N(R, 5), Hand(N(R, 0), N(B, 2), N(B, 3)));
            game.State.Direction = direction;
            Do(game, 0, LastCardAction.Play, N(R, 0));
            Assert.AreEqual(2, Cards(game, direction == 1 ? 1 : 2));
        }

        [Test]
        public void SevenZero_ALastSevenJustWins()
        {
            LastCardGame game = Table(new LastCardConfig { SevenZero = true }, 3, N(R, 5), Hand(N(R, 7)));
            Do(game, 0, LastCardAction.Play, N(R, 7));
            Assert.AreEqual(0, game.State.Winner);
        }

        [Test]
        public void JumpIn_AddsToAPendingPenalty()
        {
            LastCardGame game = Table(new LastCardConfig { JumpIn = true }, 4, N(R, 5), Hand(Two(R), N(B, 1), N(B, 2)), Hand(N(G, 1), N(G, 2)), Hand(Two(R), N(B, 3), N(B, 4)));
            Do(game, 0, LastCardAction.Play, Two(R));
            Do(game, 2, LastCardAction.JumpIn, Two(R));
            Assert.AreEqual(3, game.State.Turn);
            Assert.AreEqual(4, game.State.Pending);
        }

        [Test]
        public void JumpIn_NeedsTheSameCardAndTheRule()
        {
            LastCardGame game = Table(new LastCardConfig { JumpIn = true }, 4, N(R, 5), Hand(N(R, 1)), Hand(N(R, 5), N(B, 5), N(R, 6)));
            Refused(game, 1, LastCardAction.JumpIn, N(B, 5));
            Do(game, 1, LastCardAction.JumpIn, N(R, 5));
            LastCardGame off = Table(new LastCardConfig(), 4, N(R, 5), Hand(N(R, 1)), Hand(N(R, 5), N(B, 5), N(R, 6)));
            Refused(off, 1, LastCardAction.JumpIn, N(R, 5));
        }

        [Test]
        public void JumpIn_WithoutStackingTheNextPlayerDrawsToo()
        {
            LastCardGame game = Table(new LastCardConfig { Stacking = false, JumpIn = true }, 4, N(R, 5), Hand(Two(R), N(B, 1), N(B, 2)), Hand(Two(R), N(B, 3), N(B, 4)));
            Do(game, 0, LastCardAction.Play, Two(R));
            Assert.AreEqual(5, Cards(game, 1));
            Do(game, 1, LastCardAction.JumpIn, Two(R));
            Assert.AreEqual(5, Cards(game, 2));
            Assert.AreEqual(3, game.State.Turn);
        }

        // ---- Bots, safe moves and whole games ----

        [Test]
        public void Bot_StacksTheDrawTwoFirstAndAttacksAPlayerWhoIsClose()
        {
            LastCardGame stack = Table(new LastCardConfig { Mix = true }, 3, Two(R), Hand(WildFour, Two(B), N(R, 1)));
            stack.State.Pending = 2;
            Assert.AreEqual(Two(B), LastCardBot.Choose(stack, 0).Card);
            LastCardGame close = Table(new LastCardConfig(), 3, N(R, 5), Hand(N(R, 9), Skip(R)), Hand(N(G, 1)));
            Assert.AreEqual(Skip(R), LastCardBot.Choose(close, 0).Card);
        }

        [Test]
        public void SafeMove_IsAlwaysLegalInEveryStep([Values(1, 2, 3)] int seed)
        {
            foreach (LastCardConfig config in Setups())
            {
                var game = new LastCardGame(config, 4, (ulong)seed);
                for (int i = 0; i < 300 && !game.IsRoundOver; i++)
                {
                    Assert.IsTrue(game.IsLegal(LastCardBot.SafeMove(game, game.State.Turn)));
                    Do(game, LastCardBot.Choose(game, game.State.Turn));
                }
            }
        }

        [Test]
        public void LegalMoves_AreAllAcceptedAndCardsAreNeverLost()
        {
            // Random legal moves reach odd corners that sensible bots never do.
            var random = new Pcg32(5);
            var moves = new List<LastCardMove>();
            foreach (LastCardConfig config in Setups())
            {
                var game = new LastCardGame(config, 5, 3);
                for (int i = 0; i < 1500 && !game.IsRoundOver; i++)
                {
                    int seat = random.Next(4) == 0 ? random.Next(5) : game.State.Turn;
                    game.LegalMoves(seat, moves);
                    if (moves.Count == 0) continue;
                    Do(game, moves[random.Next(moves.Count)]);
                    Assert.AreEqual(108, game.State.Hands.Sum(hand => hand.Count) + game.State.Deck.Count + game.State.Discard.Count);
                }
            }
        }

        [Test]
        public void BotGames_AllFinishAndReplayTheSame([Values(2, 4, 8)] int players)
        {
            int index = 0;
            foreach (LastCardConfig config in Setups())
            {
                for (ulong seed = 0; seed < 25; seed++)
                {
                    var game = new LastCardGame(config, players, seed + (ulong)(1000 * index));
                    for (int i = 0; i < 200000 && !game.IsGameOver; i++)
                    {
                        Do(game, game.IsRoundOver ? new LastCardMove(-1, LastCardAction.NextRound) : LastCardBot.Choose(game, game.State.Turn));
                    }
                    Assert.IsTrue(game.IsGameOver, "Never ended: setup " + index + ", seed " + seed);

                    var replay = new LastCardGame(config, players, seed + (ulong)(1000 * index));
                    foreach (LastCardMove move in game.History) Assert.IsTrue(replay.Apply(move));
                    for (int seat = 0; seat < players; seat++) CollectionAssert.AreEqual(game.State.Hands[seat], replay.State.Hands[seat]);
                    CollectionAssert.AreEqual(game.State.Scores, replay.State.Scores);
                }
                index++;
            }
        }

        private static void Do(LastCardGame game, LastCardMove move) => Assert.IsTrue(game.Apply(move), "Refused: " + move);

        private static IEnumerable<LastCardConfig> Setups()
        {
            yield return new LastCardConfig();
            yield return new LastCardConfig { Stacking = false };
            yield return new LastCardConfig { IsRace = true };
            yield return new LastCardConfig { Mix = true, DoublePlay = true, JumpIn = true };
            yield return new LastCardConfig { SevenZero = true, Stacking = false, NoChallenge = true };
            yield return new LastCardConfig { DrawUntilPlay = true };
            yield return new LastCardConfig { Mix = true, DoublePlay = true, JumpIn = true, SevenZero = true, DrawUntilPlay = true };
        }
    }
}
