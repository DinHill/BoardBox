using System;
using System.Collections.Generic;
using System.Linq;
using BaseGame.Rules;
using BaseGame.Rules.BillionStreet;
using NUnit.Framework;

namespace BaseGame.Tests
{
    /// <summary>Every rule, card and edge case of Billion Street (design doc: Billion Street).</summary>
    public class BillionStreetRulesTests
    {
        private const int A = 0;
        private const int B = 1;
        private const int C = 2;
        private const int None = BillionStreetState.None;
        private const int Landmark = BillionStreetState.Landmark;
        private const int CaoBang = 2;
        private const int HaLong = 5;
        private const int Island = 8;
        private const int Tax = 11;
        private const int Festival = 16;
        private const int DaLat = 23;
        private const int Travel = 24;
        private const int Hanoi = 30;
        private const int Saigon = 31;
        private static readonly int[] Resorts = { 5, 13, 21, 29 };
        private static readonly int[] SideOne = { 1, 2, 4, 5, 6, 7 };

        private BillionStreetGame game;
        private BillionStreetState S => game.State;

        // Everybody has 2000 coins, stands on Start, and A begins.
        private void New(int players = 2, BillionStreetConfig config = null)
        {
            game = new BillionStreetGame(config ?? new BillionStreetConfig(), players, 7);
            S.Turn = A;
            for (int seat = 0; seat < players; seat++) S.Cash[seat] = 2000;
        }

        private void Own(int seat, int level, params int[] tiles)
        {
            foreach (int tile in tiles)
            {
                S.Owner[tile] = seat;
                S.Level[tile] = level;
            }
        }

        // Finds a generator that rolls these numbers next.
        private void Dice(params int[] numbers)
        {
            for (ulong seed = 0; seed < 5000000; seed++)
            {
                var random = new Pcg32(seed);
                if (!numbers.All(number => random.RollDie() == number)) continue;
                S.Random = new Pcg32(seed);
                return;
            }
            Assert.Fail("No seed rolls " + string.Join(" ", numbers));
        }

        private void Do(int seat, StreetAction action, int value = 0) =>
            Assert.IsTrue(game.Apply(new BillionStreetMove(seat, action, value)), seat + " " + action + " " + value + " in " + S.Step);

        private bool Can(int seat, StreetAction action, int value = 0) => game.IsLegal(new BillionStreetMove(seat, action, value));

        // The active player rolls 1 and 2 (or doubles) and lands on this tile without passing Start.
        private void Land(int tile, bool isDouble = false)
        {
            int steps = isDouble ? 2 : 3;
            S.Position[S.Turn] = tile - steps;
            Dice(1, steps - 1);
            Do(S.Turn, StreetAction.Roll);
        }

        private void Draw(StreetCardKind card, int from = 19, bool isDouble = false)
        {
            S.Deck.Add(card);
            Land(from, isDouble);
        }

        private bool Told(StreetEventKind kind) => game.Events.Any(happened => happened.Kind == kind);

        // ---- Start and turns ----

        [Test]
        public void Start_LaterSeatsGetMore([Values(2, 3, 4)] int players, [Values(1UL, 2UL, 3UL)] ulong seed)
        {
            game = new BillionStreetGame(new BillionStreetConfig(), players, seed);
            for (int i = 0; i < players; i++) Assert.AreEqual(2000 + 100 * i, S.Cash[(S.Turn + i) % players]);
            Assert.AreEqual(15, S.Deck.Count);
            Assert.AreEqual(32, game.TileCount);
        }

        [Test]
        public void Roll_MovesByBothDiceAndTheTurnEndsByItself()
        {
            New();
            Own(A, Landmark, 7);
            Dice(3, 4);
            Do(A, StreetAction.Roll);
            Assert.AreEqual(7, S.Position[A]);
            Assert.AreEqual(B, S.Turn);
        }

        [TestCase(30, 6, 2200)]
        [TestCase(29, 0, 2200)]
        [TestCase(20, 27, 2000)]
        public void Salary_IsPaidForPassingOrLandingOnStart(int from, int to, int cash)
        {
            New();
            Own(A, Landmark, 6, 27);
            S.Deck.Add(StreetCardKind.FreeFerry);
            S.Position[A] = from;
            int steps = (to - from + 32) % 32;
            Dice(steps == 3 ? 1 : steps == 7 ? 3 : 2, steps == 3 ? 2 : steps == 7 ? 4 : 6);
            Do(A, StreetAction.Roll);
            Assert.AreEqual(to, S.Position[A]);
            Assert.AreEqual(cash, S.Cash[A]);
        }

        [Test]
        public void Doubles_RollAgainAndTheThirdGoesToTheIsland()
        {
            New();
            Own(A, Landmark, 2, 6);
            Dice(1, 1, 2, 2, 5, 5);
            Do(A, StreetAction.Roll);
            Do(A, StreetAction.Roll);
            Assert.AreEqual(6, S.Position[A]);
            Assert.AreEqual(A, S.Turn);
            Do(A, StreetAction.Roll);
            Assert.AreEqual(Island, S.Position[A]);
            Assert.IsTrue(S.IsOnIsland[A]);
            Assert.AreEqual(2000, S.Cash[A]);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Round_EndsWhenEverybodyStillInHasPlayed()
        {
            New(3);
            S.IsOut[C] = true;
            S.OutOrder.Add(C);
            Own(A, Landmark, 7);
            Land(7);
            Assert.AreEqual(1, S.Round);
            Assert.AreEqual(B, S.Turn);
            S.Deck.Add(StreetCardKind.LuckyMoney);
            Land(3);
            Assert.AreEqual(2, S.Round);
            Assert.AreEqual(A, S.Turn);
        }

        // ---- Cities ----

        [TestCase(0, 1720)]
        [TestCase(3, 1300)]
        public void Buy_WithHouses(int houses, int cash)
        {
            New();
            Land(DaLat);
            Assert.AreEqual(StreetStep.Buy, S.Step);
            Do(A, StreetAction.Buy, houses);
            Assert.AreEqual(A, S.Owner[DaLat]);
            Assert.AreEqual(houses, S.Level[DaLat]);
            Assert.AreEqual(cash, S.Cash[A]);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Buy_NeedsTheCashForEverything()
        {
            New();
            S.Cash[A] = 419;
            Land(DaLat);
            Assert.IsTrue(Can(A, StreetAction.Buy));
            Assert.IsFalse(Can(A, StreetAction.Buy, 1));
            Assert.IsFalse(Can(A, StreetAction.SellForMe));
            Do(A, StreetAction.Skip);
            Assert.AreEqual(None, S.Owner[DaLat]);
        }

        [Test]
        public void Buy_IsNotOfferedWithoutTheCash()
        {
            New();
            S.Cash[A] = 279;
            Land(DaLat);
            Assert.AreEqual(B, S.Turn);
            Assert.AreEqual(280, game.Events.First(happened => happened.Kind == StreetEventKind.CannotAfford).Amount, "the player is told why");
        }

        [Test]
        public void Build_HousesFirstAndTheLandmarkOnALaterLanding()
        {
            New();
            Own(A, 2, DaLat);
            Land(DaLat);
            Assert.IsFalse(Can(A, StreetAction.Build, 2));
            Do(A, StreetAction.Build, 1);
            Assert.AreEqual(3, S.Level[DaLat]);
            Assert.AreEqual(1860, S.Cash[A]);
            Assert.AreEqual(B, S.Turn);

            S.Turn = A;
            Land(DaLat);
            Do(A, StreetAction.Build, 1);
            Assert.AreEqual(Landmark, S.Level[DaLat]);
            Assert.AreEqual(1580, S.Cash[A]);
        }

        [Test]
        public void Rent_MatchesTheTableForEveryCityAndLevel()
        {
            New();
            float[] shares = { 0.1f, 0.4f, 1f, 2f, 3.5f };
            for (int tile = 0; tile < game.TileCount; tile++)
            {
                if (!game.Config.Tiles[tile].IsCity) continue;
                int price = game.Config.Tiles[tile].Price;
                for (int level = 0; level <= Landmark; level++)
                {
                    int expected = (int)Math.Round(price * (decimal)shares[level], MidpointRounding.AwayFromZero);
                    Own(B, level, tile);
                    S.FestivalTile = None;
                    Assert.AreEqual(expected, game.RentOf(tile), tile + " level " + level);
                    S.FestivalTile = tile;
                    Assert.AreEqual(expected * 2, game.RentOf(tile), tile + " level " + level + " with the festival");
                }
                S.Owner[tile] = None;
            }
        }

        [Test]
        public void Rent_AWholeGroupDoublesLandOnly()
        {
            New();
            Own(B, 0, Hanoi, Saigon);
            Assert.AreEqual(76, game.RentOf(Hanoi));
            S.FestivalTile = Hanoi;
            Assert.AreEqual(152, game.RentOf(Hanoi));
            S.Level[Hanoi] = 1;
            Assert.AreEqual(304, game.RentOf(Hanoi));
            Assert.AreEqual(80, game.RentOf(Saigon));
        }

        [Test]
        public void Rent_IsPaidToTheOwnerAlsoOnTheIsland()
        {
            New();
            Own(B, 2, DaLat);
            S.IsOnIsland[B] = true;
            Land(DaLat);
            Assert.AreEqual(1720, S.Cash[A]);
            Assert.AreEqual(2280, S.Cash[B]);
        }

        [Test]
        public void Rent_OfResortsGrowsWithTheirNumber()
        {
            New();
            int[] rents = { 50, 100, 200, 400 };
            for (int i = 0; i < Resorts.Length; i++)
            {
                Own(B, 0, Resorts[i]);
                Assert.AreEqual(rents[i], game.RentOf(HaLong));
            }
            S.FestivalTile = HaLong;
            Assert.AreEqual(800, game.RentOf(HaLong));
        }

        // ---- Buying out ----

        [Test]
        public void Buyout_CostsTwiceThePriceAndBuildings()
        {
            New();
            Own(B, 2, DaLat);
            Land(DaLat);
            Assert.AreEqual(StreetStep.BuyOut, S.Step);
            Do(A, StreetAction.BuyOut);
            Assert.AreEqual(A, S.Owner[DaLat]);
            Assert.AreEqual(2000 - 280 - 1120, S.Cash[A]);
            Assert.AreEqual(2000 + 280 + 1120, S.Cash[B]);
            Do(A, StreetAction.Build, 1);
            Assert.AreEqual(3, S.Level[DaLat]);
        }

        [Test]
        public void Buyout_OfThreeHousesOffersNoLandmark()
        {
            New();
            S.Cash[A] = 5000;
            Own(B, 3, DaLat);
            Land(DaLat);
            Do(A, StreetAction.BuyOut);
            Assert.AreEqual(3, S.Level[DaLat]);
            Assert.AreEqual(B, S.Turn);
        }

        [TestCase(Landmark, 5000, true)]
        [TestCase(2, 1399, true)]
        [TestCase(2, 5000, false)]
        public void Buyout_IsNotOffered(int level, int cash, bool hasBuyout)
        {
            New(config: new BillionStreetConfig { HasBuyout = hasBuyout });
            S.Cash[A] = cash;
            Own(B, level, DaLat);
            Land(DaLat);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Buyout_NeverForResorts()
        {
            New();
            Own(B, 0, HaLong);
            Land(HaLong);
            Assert.AreEqual(1950, S.Cash[A]);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Buyout_WithAShieldCostsNoRent()
        {
            New();
            Own(B, 2, DaLat);
            S.Kept[A].Add(StreetCardKind.RentShield);
            Land(DaLat);
            Assert.AreEqual(2000, S.Cash[A]);
            Assert.IsEmpty(S.Kept[A]);
            Assert.Contains(StreetCardKind.RentShield, S.Used);
            Do(A, StreetAction.BuyOut);
            Assert.AreEqual(880, S.Cash[A]);
        }

        [Test]
        public void Buyout_KeepsTheFestivalAndCanWinBeforeBuilding()
        {
            New();
            Own(A, 0, 1, 2, 4, 5, 6);
            Own(B, 1, 7);
            S.FestivalTile = 7;
            Land(7);
            Do(A, StreetAction.BuyOut);
            Assert.AreEqual(7, S.FestivalTile);
            Assert.IsTrue(game.IsOver);
            Assert.AreEqual(A, S.Winner);
            Assert.AreEqual(StreetWin.Side, S.Win);
            Assert.AreEqual(1, S.Level[7]);
        }

        // ---- Corners ----

        [Test]
        public void Island_LandingEndsTheTurnAlsoAfterDoubles()
        {
            New();
            Land(Island, true);
            Assert.IsTrue(S.IsOnIsland[A]);
            Assert.AreEqual(B, S.Turn);
        }

        private void PutOnIsland(int failedRolls = 0)
        {
            S.Position[A] = Island;
            S.IsOnIsland[A] = true;
            S.IslandRolls[A] = failedRolls;
        }

        [Test]
        public void Island_DoublesLeaveWithoutAnotherRoll()
        {
            New();
            PutOnIsland();
            Own(A, Landmark, 12);
            Dice(2, 2);
            Do(A, StreetAction.Roll);
            Assert.AreEqual(12, S.Position[A]);
            Assert.IsFalse(S.IsOnIsland[A]);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Island_PayingFirstGivesNormalDoubles()
        {
            New();
            PutOnIsland();
            Own(A, Landmark, 12);
            Do(A, StreetAction.PayIsland);
            Assert.AreEqual(1900, S.Cash[A]);
            Dice(2, 2);
            Do(A, StreetAction.Roll);
            Assert.AreEqual(A, S.Turn);
            Assert.AreEqual(StreetStep.Roll, S.Step);
        }

        [Test]
        public void Island_FerryIsFreeAndGoesToTheUsedPile()
        {
            New();
            PutOnIsland();
            Assert.IsFalse(Can(A, StreetAction.UseFerry));
            S.Kept[A].Add(StreetCardKind.FreeFerry);
            Do(A, StreetAction.UseFerry);
            Assert.AreEqual(2000, S.Cash[A]);
            Assert.IsFalse(S.IsOnIsland[A]);
            Assert.Contains(StreetCardKind.FreeFerry, S.Used);
        }

        [Test]
        public void Island_TheThirdFailedRollPaysAndMoves()
        {
            New();
            PutOnIsland();
            Own(A, Landmark, Tax + 1);
            for (int i = 0; i < 2; i++)
            {
                S.Turn = A;
                Dice(1, 3);
                Do(A, StreetAction.Roll);
                Assert.AreEqual(Island, S.Position[A]);
                Assert.AreEqual(2000, S.Cash[A]);
            }
            S.Turn = A;
            Dice(1, 3);
            Do(A, StreetAction.Roll);
            Assert.AreEqual(1900, S.Cash[A]);
            Assert.AreEqual(12, S.Position[A]);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Island_TheThirdFailedRollCanMeanSelling()
        {
            New();
            PutOnIsland(2);
            S.Cash[A] = 40;
            Assert.IsFalse(Can(A, StreetAction.PayIsland));
            Own(A, 0, 4, 12);
            Dice(1, 3);
            Do(A, StreetAction.Roll);
            Assert.AreEqual(StreetStep.Raise, S.Step);
            Do(A, StreetAction.SellProperty, 4);
            Assert.AreEqual(StreetStep.Raise, S.Step);
            Do(A, StreetAction.SellProperty, 12);
            Assert.AreEqual(12, S.Position[A]);
            Assert.AreEqual(40 + 50 + 90 - 100, S.Cash[A]);
        }

        [Test]
        public void Island_TheThirdFailedRollCanMeanBankruptcy()
        {
            New(3);
            PutOnIsland(2);
            S.Cash[A] = 40;
            Dice(1, 3);
            Do(A, StreetAction.Roll);
            Assert.IsTrue(S.IsOut[A]);
            Assert.AreEqual(2000, S.Cash[B]);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Festival_MustChooseOneOfYours()
        {
            New();
            Own(A, 1, DaLat, CaoBang);
            Own(B, 1, Hanoi);
            S.FestivalTile = DaLat;
            Land(Festival);
            Assert.IsFalse(Can(A, StreetAction.Skip));
            Assert.IsFalse(Can(A, StreetAction.Host, Hanoi));
            Assert.IsTrue(Can(A, StreetAction.Host, DaLat));
            Do(A, StreetAction.Host, CaoBang);
            Assert.AreEqual(CaoBang, S.FestivalTile);
            Assert.AreEqual(56, game.RentOf(CaoBang));
        }

        [Test]
        public void Festival_StaysWhenYouOwnNothing()
        {
            New();
            Own(B, 0, Hanoi);
            S.FestivalTile = Hanoi;
            Land(Festival);
            Assert.AreEqual(Hanoi, S.FestivalTile);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Travel_StopsEvenAfterDoublesAndWorksNextTurn()
        {
            New();
            Land(Travel, true);
            Assert.AreEqual(B, S.Turn);
            S.Turn = A;
            S.Step = StreetStep.Roll;
            Assert.IsFalse(Can(A, StreetAction.Travel, Travel));
            Do(A, StreetAction.Travel, HaLong);
            Assert.AreEqual(2000 - 100 + 200, S.Cash[A]);
            Do(A, StreetAction.Buy);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Travel_IsGoneAfterRollingAndNeedsTheFee()
        {
            New();
            S.CanTravel[A] = true;
            S.Cash[A] = 99;
            Assert.IsFalse(Can(A, StreetAction.Travel, 5));
            Own(A, Landmark, 7);
            Land(7);
            Assert.IsFalse(S.CanTravel[A]);
        }

        [Test]
        public void Tax_IsATenthOfAssetsRoundedToTen()
        {
            New();
            S.Cash[A] = 2170;
            Own(A, 0, DaLat);
            Assert.AreEqual(2450, game.Assets(A));
            Land(Tax);
            Assert.AreEqual(2170 - 250, S.Cash[A]);
        }

        // ---- Chance ----

        [TestCase(StreetCardKind.LuckyMoney, 2150)]
        [TestCase(StreetCardKind.StreetFood, 1950)]
        [TestCase(StreetCardKind.TaxInspection, 1800)]
        public void Chance_MoneyCards(StreetCardKind card, int cash)
        {
            New();
            Draw(card);
            Assert.AreEqual(cash, S.Cash[A]);
            Assert.AreEqual(card, S.Used.Last());
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Chance_BirthdayCanEndTheGame()
        {
            New();
            S.Cash[B] = 30;
            Draw(StreetCardKind.Birthday);
            Assert.AreEqual(2030, S.Cash[A]);
            Assert.AreEqual(A, S.Winner);
            Assert.AreEqual(StreetWin.LastPlayer, S.Win);
        }

        [Test]
        public void Chance_BirthdayIsPaidOneAtATime()
        {
            New(4);
            S.Cash[B] = 30;
            S.Cash[C] = 20;
            Own(C, 0, DaLat);
            S.Cash[3] = 10;
            Draw(StreetCardKind.Birthday);
            Assert.IsTrue(S.IsOut[B]);
            Assert.AreEqual(C, game.Decider);
            Do(C, StreetAction.SellForMe);
            Assert.AreEqual(20 + 140 - 50, S.Cash[C]);
            Assert.IsTrue(S.IsOut[3]);
            Assert.AreEqual(2000 + 30 + 50 + 10, S.Cash[A]);
            Assert.AreEqual(C, S.Turn);
            Assert.Less(game.PlaceOf(3), game.PlaceOf(B));
        }

        [Test]
        public void Chance_BackToStartPaysOnceAndKeepsTheExtraRoll()
        {
            New();
            Draw(StreetCardKind.BackToStart, isDouble: true);
            Assert.AreEqual(0, S.Position[A]);
            Assert.AreEqual(2200, S.Cash[A]);
            Assert.AreEqual(A, S.Turn);
            Assert.AreEqual(StreetStep.Roll, S.Step);
        }

        [Test]
        public void Chance_StormLosesTheExtraRollAndTheSalary()
        {
            New();
            Draw(StreetCardKind.Storm, isDouble: true);
            Assert.IsTrue(S.IsOnIsland[A]);
            Assert.AreEqual(2000, S.Cash[A]);
            Assert.AreEqual(B, S.Turn);
        }

        [TestCase(StreetCardKind.FreeFerry)]
        [TestCase(StreetCardKind.RentShield)]
        public void Chance_KeepCardsStayWithThePlayer(StreetCardKind card)
        {
            New();
            Draw(card);
            Assert.Contains(card, S.Kept[A]);
            Assert.IsEmpty(S.Used);
        }

        [Test]
        public void Chance_FreeTicketPassesStartAndResolves()
        {
            New();
            Draw(StreetCardKind.FreeTicket, 27);
            Assert.IsFalse(Can(A, StreetAction.GoTo, 27));
            Do(A, StreetAction.GoTo, HaLong);
            Assert.AreEqual(2200, S.Cash[A]);
            Assert.AreEqual(StreetStep.Buy, S.Step);
        }

        [Test]
        public void Chance_HostFestival()
        {
            New();
            Draw(StreetCardKind.HostFestival);
            Assert.AreEqual(B, S.Turn);
            S.Turn = A;
            Own(A, 0, DaLat);
            Draw(StreetCardKind.HostFestival);
            Do(A, StreetAction.Host, DaLat);
            Assert.AreEqual(DaLat, S.FestivalTile);
        }

        [Test]
        public void Chance_TyphoonHitsTheMostHousesAndNeverALandmark()
        {
            New();
            Own(A, Landmark, Saigon);
            Draw(StreetCardKind.Typhoon);
            Assert.AreEqual(Landmark, S.Level[Saigon]);
            Assert.IsTrue(Told(StreetEventKind.NoEffect));
            S.Turn = A;
            Own(A, 2, CaoBang, DaLat);
            Own(A, 1, Hanoi);
            Draw(StreetCardKind.Typhoon);
            Assert.AreEqual(1, S.Level[DaLat]);
            Assert.AreEqual(2, S.Level[CaoBang]);
        }

        [Test]
        public void Chance_RepairsCountALandmarkAsFour()
        {
            New();
            Own(A, Landmark, Saigon);
            Own(A, 2, DaLat);
            Draw(StreetCardKind.Repairs);
            Assert.AreEqual(2000 - 150, S.Cash[A]);
        }

        [TestCase(3, 0, 2200)]
        [TestCase(19, 16, 2000)]
        [TestCase(27, 24, 2000)]
        public void Chance_StepBack(int from, int to, int cash)
        {
            New();
            Draw(StreetCardKind.StepBack, from);
            Assert.AreEqual(to, S.Position[A]);
            Assert.AreEqual(cash, S.Cash[A]);
            Assert.AreEqual(to == 24, S.CanTravel[A]);
        }

        [Test]
        public void Chance_AnEmptyDeckIsShuffledWithoutKeptCards()
        {
            New();
            S.Used.AddRange(S.Deck.Where(card => card != StreetCardKind.RentShield && card != StreetCardKind.LuckyMoney));
            S.Kept[B].Add(StreetCardKind.RentShield);
            S.Deck.Clear();
            Land(3);
            Assert.AreEqual(12, S.Deck.Count + S.Used.Count + S.Kept[A].Count);
            Assert.IsFalse(S.Deck.Contains(StreetCardKind.RentShield));
        }

        // ---- Raising money ----

        [Test]
        public void Assets_CountALandmarkAsTwoAndAHalfPrices()
        {
            New();
            S.Cash[A] = 0;
            Own(A, Landmark, Saigon);
            Assert.AreEqual(1400, game.Assets(A));
            Assert.AreEqual(700, game.SaleValue(A));
        }

        // B owns Hanoi with 3 houses: landing there costs 760.
        private void OweRent(int cash, int players = 2)
        {
            New(players);
            S.Cash[A] = cash;
            Own(B, 3, Hanoi);
            S.Position[A] = Hanoi - 3;
        }

        private void RollIntoRent()
        {
            Dice(1, 2);
            Do(A, StreetAction.Roll);
        }

        [Test]
        public void Raise_SellsOnePieceAtATimeUntilPaid()
        {
            OweRent(500);
            Own(A, Landmark, Saigon);
            Own(A, 1, CaoBang);
            RollIntoRent();
            Assert.AreEqual(StreetStep.Raise, S.Step);
            Assert.IsFalse(Can(A, StreetAction.Roll));
            Assert.IsFalse(Can(A, StreetAction.SellProperty, Hanoi));
            Do(A, StreetAction.SellBuilding, CaoBang);
            Assert.AreEqual(518, S.Cash[A]);
            Do(A, StreetAction.SellBuilding, Saigon);
            Assert.AreEqual(3, S.Level[Saigon]);
            Assert.AreEqual(718, S.Cash[A]);
            Do(A, StreetAction.SellBuilding, Saigon);
            Assert.AreEqual(818 - 760, S.Cash[A]);
            Assert.AreEqual(2760, S.Cash[B]);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Raise_SellForMeTakesTheCheapestBuildingsThenProperties()
        {
            OweRent(700);
            Own(A, 1, DaLat);
            Own(A, 0, CaoBang, 1, Saigon);
            S.FestivalTile = 1;
            RollIntoRent();
            Do(A, StreetAction.SellForMe);
            // 70 for the house is enough.
            Assert.AreEqual(10, S.Cash[A]);
            Assert.AreEqual(0, S.Level[DaLat]);
            Assert.AreEqual(1, S.FestivalTile);

            OweRent(640);
            Own(A, 1, DaLat);
            Own(A, 0, CaoBang, 1, Saigon);
            S.FestivalTile = 1;
            RollIntoRent();
            Do(A, StreetAction.SellForMe);
            Assert.AreEqual(None, S.Owner[1]);
            Assert.AreEqual(None, S.Owner[CaoBang]);
            Assert.AreEqual(A, S.Owner[DaLat]);
            Assert.AreEqual(640 + 70 + 30 + 35 - 760, S.Cash[A]);
            Assert.AreEqual(None, S.FestivalTile);
        }

        [Test]
        public void Bankrupt_TheCreditorGetsEverythingRaised()
        {
            OweRent(200, 3);
            Own(A, 1, DaLat);
            Own(A, 0, CaoBang);
            S.Kept[A].Add(StreetCardKind.FreeFerry);
            RollIntoRent();
            Assert.IsTrue(S.IsOut[A]);
            Assert.AreEqual(0, S.Cash[A]);
            Assert.AreEqual(2000 + 200 + 140 + 70 + 35, S.Cash[B]);
            Assert.AreEqual(760, game.Events.First(happened => happened.Kind == StreetEventKind.Bankrupt).Amount, "what A could not pay");
            Assert.AreEqual(None, S.Owner[DaLat]);
            Assert.AreEqual(0, S.Level[DaLat]);
            Assert.Contains(StreetCardKind.FreeFerry, S.Used);
            Assert.AreEqual(B, S.Turn);
            Assert.AreEqual(3, game.PlaceOf(A));
        }

        // ---- Winning ----

        [Test]
        public void Win_AWholeSide()
        {
            New();
            Own(A, 0, SideOne.Where(tile => tile != 7).ToArray());
            Land(7);
            Do(A, StreetAction.Buy, 3);
            Assert.AreEqual(StreetWin.Side, S.Win);
            Assert.AreEqual(0, S.Level[7]);
            Assert.AreEqual(1, game.PlaceOf(A));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Win_ThreeGroups(bool isOn)
        {
            New(config: new BillionStreetConfig { WinByGroups = isOn });
            Own(A, 0, 1, 2, 9, 10, 30);
            Land(Saigon);
            Do(A, StreetAction.Buy);
            Assert.AreEqual(isOn, game.IsOver);
            Assert.AreEqual(isOn ? StreetWin.Groups : StreetWin.None, S.Win);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Win_FourResorts(bool isOn)
        {
            New(config: new BillionStreetConfig { WinByResorts = isOn });
            Own(A, 0, 13, 21, 29);
            Land(HaLong);
            Do(A, StreetAction.Buy);
            Assert.AreEqual(isOn, game.IsOver);
        }

        [Test]
        public void Win_TheCapGoesToTheRichest()
        {
            New(3);
            S.Round = 20;
            S.HasPlayed[B] = S.HasPlayed[C] = true;
            S.Cash[B] = 1800;
            Own(B, 0, Saigon);
            S.Cash[C] = 2200;
            Own(A, Landmark, 7);
            S.Cash[A] = 0;
            Land(7);
            Assert.AreEqual(StreetWin.Cap, S.Win);
            // The same assets: more cash wins.
            Assert.AreEqual(C, S.Winner);
            Assert.AreEqual(2, game.PlaceOf(B));
            Assert.AreEqual(3, game.PlaceOf(A));
        }

        [Test]
        public void Win_EqualPlayersShareTheCap()
        {
            New();
            S.Round = 20;
            S.HasPlayed[B] = true;
            Draw(StreetCardKind.FreeFerry);
            Assert.IsTrue(game.IsOver);
            Assert.AreEqual(None, S.Winner);
            Assert.AreEqual(1, game.PlaceOf(A));
            Assert.AreEqual(1, game.PlaceOf(B));
        }

        [Test]
        public void Win_AnInstantWinInTheLastRoundBeatsTheCap()
        {
            New();
            S.Round = 20;
            S.HasPlayed[B] = true;
            S.Cash[B] = 9000;
            Own(A, 0, 13, 21, 29);
            Land(HaLong);
            Do(A, StreetAction.Buy);
            Assert.AreEqual(A, S.Winner);
            Assert.AreEqual(StreetWin.Resorts, S.Win);
        }

        [Test]
        public void Win_TheTimeCapFinishesTheRound()
        {
            New();
            Do(None, StreetAction.TimeUp);
            Assert.IsFalse(Can(None, StreetAction.TimeUp));
            Draw(StreetCardKind.LuckyMoney);
            Assert.IsFalse(game.IsOver);
            Draw(StreetCardKind.StreetFood);
            Assert.IsTrue(game.IsOver);
            Assert.AreEqual(A, S.Winner);
        }

        // ---- Trading ----

        private static BillionStreetMove Offer(int to, int[] gives, int[] wants, int givesCash = 0, int wantsCash = 0) =>
            new BillionStreetMove(A, StreetAction.OfferTrade, 0, new StreetTrade { To = to, Gives = gives, Wants = wants, GivesCash = givesCash, WantsCash = wantsCash });

        private void NewWithTrading()
        {
            New(3, new BillionStreetConfig { HasTrading = true });
            Own(A, 0, DaLat);
            Own(B, 0, Hanoi);
        }

        [Test]
        public void Trade_SwapsPropertiesAndCoinsOncePerTurn()
        {
            NewWithTrading();
            S.FestivalTile = DaLat;
            Assert.IsTrue(game.Apply(Offer(B, new[] { DaLat }, new[] { Hanoi }, 100)));
            Assert.AreEqual(B, game.Decider);
            Assert.IsFalse(Can(A, StreetAction.Roll));
            Do(B, StreetAction.AcceptTrade);
            Assert.AreEqual(A, S.Owner[Hanoi]);
            Assert.AreEqual(B, S.Owner[DaLat]);
            Assert.AreEqual(1900, S.Cash[A]);
            Assert.AreEqual(2100, S.Cash[B]);
            Assert.AreEqual(DaLat, S.FestivalTile);
            Assert.AreEqual(StreetStep.Roll, S.Step);
            Assert.IsFalse(game.IsLegal(Offer(B, new[] { Hanoi }, new[] { DaLat })));
        }

        [Test]
        public void Trade_RefusesWhatCannotBeTraded()
        {
            NewWithTrading();
            Assert.IsFalse(game.IsLegal(Offer(A, new[] { DaLat }, new int[0])));
            Assert.IsFalse(game.IsLegal(Offer(B, new[] { Hanoi }, new int[0])));
            Assert.IsFalse(game.IsLegal(Offer(B, new int[0], new int[0], 100)));
            Assert.IsFalse(game.IsLegal(Offer(B, new[] { DaLat }, new[] { Hanoi }, 2001)));
            Assert.IsFalse(game.IsLegal(Offer(B, new[] { DaLat, DaLat }, new int[0])));
            S.Level[DaLat] = 1;
            Assert.IsFalse(game.IsLegal(Offer(B, new[] { DaLat }, new[] { Hanoi })));
            New();
            Own(A, 0, DaLat);
            Assert.IsFalse(game.IsLegal(Offer(B, new[] { DaLat }, new int[0])));
        }

        [Test]
        public void Trade_DecliningChangesNothing()
        {
            NewWithTrading();
            game.Apply(Offer(B, new[] { DaLat }, new[] { Hanoi }));
            Do(B, StreetAction.DeclineTrade);
            Assert.AreEqual(A, S.Owner[DaLat]);
            Assert.AreEqual(StreetStep.Roll, S.Step);
        }

        [Test]
        public void Trade_ThatWinsForBothGoesToTheActivePlayer()
        {
            New(2, new BillionStreetConfig { HasTrading = true });
            Own(A, 0, 1, 2, 4, 5, 6, 15);
            Own(B, 0, 7, 9, 10, 12, 13, 14);
            game.Apply(Offer(B, new[] { 15 }, new[] { 7 }));
            Do(B, StreetAction.AcceptTrade);
            Assert.AreEqual(A, S.Winner);
        }

        // ---- Auctions ----

        [Test]
        public void Auction_GoesToTheHighestBid()
        {
            New(3, new BillionStreetConfig { HasAuctions = true });
            Land(DaLat);
            Do(A, StreetAction.Skip);
            Assert.AreEqual(StreetStep.Auction, S.Step);
            Assert.IsFalse(Can(B, StreetAction.Bid, 5));
            Do(B, StreetAction.Bid, 10);
            Assert.IsFalse(Can(B, StreetAction.Bid, 20));
            Assert.IsFalse(Can(C, StreetAction.Bid, 10));
            Assert.IsFalse(Can(C, StreetAction.Bid, 2010));
            Do(C, StreetAction.Bid, 50);
            Do(A, StreetAction.Bid, 60);
            Do(None, StreetAction.CloseAuction);
            Assert.AreEqual(A, S.Owner[DaLat]);
            Assert.AreEqual(1940, S.Cash[A]);
            Assert.AreEqual(B, S.Turn);
        }

        [Test]
        public void Auction_WithoutBidsLeavesItUnowned()
        {
            New(2, new BillionStreetConfig { HasAuctions = true });
            S.Cash[A] = 100;
            Land(DaLat);
            Do(None, StreetAction.CloseAuction);
            Assert.AreEqual(None, S.Owner[DaLat]);
            Assert.AreEqual(B, S.Turn);
        }

        // ---- Bots and whole games ----

        [Test]
        public void Bot_KeepsItsReserve()
        {
            New();
            S.Cash[A] = 850;
            Land(DaLat);
            BillionStreetMove move = BillionStreetBot.Choose(game, A);
            Assert.AreEqual(StreetAction.Buy, move.Action);
            Assert.AreEqual(1, move.Value);
            S.Cash[A] = 579;
            Assert.AreEqual(StreetAction.Skip, BillionStreetBot.Choose(game, A).Action);
        }

        [Test]
        public void Bot_BuysOutOnlyToComplete()
        {
            New();
            Own(B, 0, Hanoi);
            Land(Hanoi);
            Assert.AreEqual(StreetAction.Skip, BillionStreetBot.Choose(game, A).Action);
            Own(A, 0, Saigon);
            Assert.AreEqual(StreetAction.BuyOut, BillionStreetBot.Choose(game, A).Action);
        }

        [Test]
        public void Bot_OnTheIslandRollsTwiceThenPays()
        {
            New();
            PutOnIsland(1);
            Assert.AreEqual(StreetAction.Roll, BillionStreetBot.Choose(game, A).Action);
            S.IslandRolls[A] = 2;
            Assert.AreEqual(StreetAction.PayIsland, BillionStreetBot.Choose(game, A).Action);
            S.Kept[A].Add(StreetCardKind.FreeFerry);
            Assert.AreEqual(StreetAction.UseFerry, BillionStreetBot.Choose(game, A).Action);
        }

        [Test]
        public void SafeMove_NeverBuysAndHostsTheHighestRent()
        {
            New();
            Land(DaLat);
            Assert.AreEqual(StreetAction.Skip, BillionStreetBot.SafeMove(game, A).Action);
            Own(A, 0, Saigon);
            Own(A, 2, CaoBang);
            Assert.AreEqual(CaoBang, BillionStreetBot.BestHost(game, A));
        }

        [Test]
        public void WholeGames_EndCleanlyAndReplay([Values(2, 3, 4)] int players, [Values(false, true)] bool isClassic, [Values(false, true)] bool isRandom)
        {
            var wins = new HashSet<StreetWin>();
            for (ulong seed = 0; seed < 60; seed++)
            {
                var config = new BillionStreetConfig { RoundCap = isClassic ? 30 : 20, HasTrading = isClassic, HasAuctions = isRandom && isClassic };
                game = new BillionStreetGame(config, players, seed);
                var dice = new Random((int)seed);
                int moves = 0;
                while (!game.IsOver)
                {
                    Assert.Less(++moves, 5000);
                    BillionStreetMove move = isRandom ? RandomMove(dice) : BillionStreetBot.Choose(game, game.Decider);
                    Assert.IsTrue(game.Apply(move), move + " in " + S.Step);
                    for (int seat = 0; seat < players; seat++)
                    {
                        Assert.GreaterOrEqual(S.Cash[seat], 0);
                        if (S.IsOut[seat]) Assert.IsFalse(game.OwnsAnything(seat));
                    }
                    if (S.FestivalTile != None) Assert.AreNotEqual(None, S.Owner[S.FestivalTile]);
                    Assert.AreEqual(15, S.Deck.Count + S.Used.Count + S.Kept.Sum(cards => cards.Count));
                }
                wins.Add(S.Win);
                Assert.IsTrue(Enumerable.Range(0, players).Any(seat => game.PlaceOf(seat) == 1));

                var replay = new BillionStreetGame(config, players, seed);
                foreach (BillionStreetMove move in game.History) Assert.IsTrue(replay.Apply(move));
                CollectionAssert.AreEqual(S.Cash, replay.State.Cash);
                CollectionAssert.AreEqual(S.Owner, replay.State.Owner);
                Assert.AreEqual(S.Winner, replay.State.Winner);
            }
            if (!isRandom) Assert.Greater(wins.Count, 1);
        }

        private BillionStreetMove RandomMove(Random dice)
        {
            // A few random tries, then the safe move.
            for (int i = 0; i < 12; i++)
            {
                var action = (StreetAction)dice.Next((int)StreetAction.TimeUp);
                int seat = action == StreetAction.CloseAuction ? None : action == StreetAction.Bid ? dice.Next(game.Players) : game.Decider;
                int value = action == StreetAction.Bid ? S.HighBid + 10 * dice.Next(1, 6) : dice.Next(action is StreetAction.Buy or StreetAction.Build ? 4 : 32);
                StreetTrade trade = null;
                if (action == StreetAction.OfferTrade)
                    trade = new StreetTrade { To = dice.Next(game.Players), Gives = new[] { dice.Next(32) }, Wants = new[] { dice.Next(32) }, GivesCash = dice.Next(200) };
                var move = new BillionStreetMove(seat, action, value, trade);
                if (game.IsLegal(move)) return move;
            }
            return BillionStreetBot.SafeMove(game, game.Decider);
        }
    }
}
