using System;
using System.Collections.Generic;

namespace BaseGame.Rules.BillionStreet
{
    public sealed partial class BillionStreetGame
    {
        /// <summary>Makes a move. False, and nothing changes, when it is not legal.</summary>
        public bool Apply(BillionStreetMove move)
        {
            if (!IsLegal(move)) return false;
            events.Clear();
            history.Add(move);
            BillionStreetState s = State;
            switch (move.Action)
            {
                case StreetAction.Roll: Roll(); break;
                case StreetAction.PayIsland:
                    Take(move.Seat, Config.IslandFee, Bank);
                    LeaveIsland();
                    break;
                case StreetAction.UseFerry:
                    UseKept(move.Seat, StreetCardKind.FreeFerry);
                    LeaveIsland();
                    break;
                case StreetAction.Travel:
                    s.CanTravel[move.Seat] = false;
                    Take(move.Seat, Config.TravelFee, Bank);
                    MoveForwardTo(move.Value);
                    break;
                case StreetAction.Buy: Buy(move.Value); break;
                case StreetAction.Build: Build(move.Value); break;
                case StreetAction.BuyOut: BuyOut(); break;
                case StreetAction.Skip:
                    if (s.Step == StreetStep.Buy) LeaveUnbought();
                    else Finish();
                    break;
                case StreetAction.Host:
                    SetFestival(move.Value);
                    Finish();
                    break;
                case StreetAction.GoTo: MoveForwardTo(move.Value); break;
                case StreetAction.SellBuilding:
                    SellBuilding(move.Value);
                    Settle();
                    break;
                case StreetAction.SellProperty:
                    SellProperty(move.Value);
                    Settle();
                    break;
                case StreetAction.SellForMe:
                    SellForMe();
                    Settle();
                    break;
                case StreetAction.OfferTrade:
                    s.HasTraded = true;
                    s.Trade = move.Trade;
                    s.SideNumber++;
                    s.Step = StreetStep.Trade;
                    Tell(StreetEventKind.TradeOffered, move.Seat, other: move.Trade.To);
                    break;
                case StreetAction.AcceptTrade: AcceptTrade(); break;
                case StreetAction.DeclineTrade:
                    Tell(StreetEventKind.TradeDeclined, s.Trade.To, other: s.Turn);
                    EndTrade();
                    break;
                case StreetAction.Bid:
                    s.HighBid = move.Value;
                    s.HighBidder = move.Seat;
                    s.SideNumber++;
                    Tell(StreetEventKind.Bid, move.Seat, CurrentTile, move.Value);
                    break;
                case StreetAction.CloseAuction: CloseAuction(); break;
                case StreetAction.TimeUp: s.IsTimeUp = true; break;
            }
            return true;
        }

        // ---- Rolling and moving ----

        private void Roll()
        {
            BillionStreetState s = State;
            int seat = s.Turn;
            s.CanTravel[seat] = false;
            s.Die1 = s.Random.RollDie();
            s.Die2 = s.Random.RollDie();
            bool isDouble = s.Die1 == s.Die2;
            Tell(StreetEventKind.Rolled, seat, amount: s.Die1, other: s.Die2);
            if (s.IsOnIsland[seat])
            {
                RollOnIsland(isDouble);
                return;
            }
            s.DoublesInARow = isDouble ? s.DoublesInARow + 1 : 0;
            if (s.DoublesInARow >= Config.DoublesToIsland)
            {
                Tell(StreetEventKind.ThreeDoubles, seat);
                GoToIsland();
                return;
            }
            s.RollsAgain = isDouble;
            MoveByDice();
        }

        private void RollOnIsland(bool isDouble)
        {
            int seat = State.Turn;
            if (isDouble)
            {
                LeaveIsland();
                MoveByDice();
                return;
            }
            State.IslandRolls[seat]++;
            Tell(StreetEventKind.StayedOnIsland, seat, amount: State.IslandRolls[seat]);
            if (State.IslandRolls[seat] < Config.IslandTurns) Finish();
            else Owe(seat, Bank, Config.IslandFee, StreetAfterDebt.LeaveIsland);
        }

        private void MoveByDice() => MoveForwardTo((CurrentTile + State.Die1 + State.Die2) % TileCount);

        // Always at least one step, so choosing Start or a tile behind you goes round the board.
        private void MoveForwardTo(int tile)
        {
            int from = CurrentTile;
            int steps = (tile - from + TileCount) % TileCount;
            Tell(StreetEventKind.Moved, State.Turn, tile, steps, from);
            State.Position[State.Turn] = tile;
            if (from + steps >= TileCount) PaySalary();
            Resolve();
        }

        private void PaySalary()
        {
            State.Cash[State.Turn] += Config.Salary;
            Tell(StreetEventKind.Salary, State.Turn, amount: Config.Salary);
        }

        private void GoToIsland()
        {
            BillionStreetState s = State;
            int seat = s.Turn;
            for (int tile = 0; tile < TileCount; tile++)
            {
                if (Config.Tiles[tile].Kind != StreetTileKind.Island) continue;
                if (s.Position[seat] != tile) Tell(StreetEventKind.Moved, seat, tile, 0, s.Position[seat]);
                s.Position[seat] = tile;
            }
            s.IsOnIsland[seat] = true;
            s.IslandRolls[seat] = 0;
            s.RollsAgain = false;
            Tell(StreetEventKind.WentToIsland, seat);
            Finish();
        }

        private void LeaveIsland()
        {
            State.IsOnIsland[State.Turn] = false;
            State.IslandRolls[State.Turn] = 0;
            Tell(StreetEventKind.LeftIsland, State.Turn);
        }

        private void Resolve()
        {
            int seat = State.Turn;
            switch (Config.Tiles[CurrentTile].Kind)
            {
                case StreetTileKind.City:
                case StreetTileKind.Resort: ResolveProperty(); break;
                case StreetTileKind.Island: GoToIsland(); break;
                case StreetTileKind.Festival: ChooseFestival(); break;
                case StreetTileKind.Travel:
                    State.CanTravel[seat] = true;
                    State.RollsAgain = false;
                    Finish();
                    break;
                case StreetTileKind.Tax: Owe(seat, Bank, TaxOf(seat), StreetAfterDebt.Finish); break;
                case StreetTileKind.Chance: DrawCard(); break;
                default: Finish(); break;
            }
        }

        // ---- Properties ----

        private void ResolveProperty()
        {
            int seat = State.Turn;
            int tile = CurrentTile;
            int owner = State.Owner[tile];
            if (owner == None)
            {
                if (State.Cash[seat] >= Config.Tiles[tile].Price) State.Step = StreetStep.Buy;
                else
                {
                    Tell(StreetEventKind.CannotAfford, seat, tile, Config.Tiles[tile].Price);
                    LeaveUnbought();
                }
                return;
            }
            if (owner == seat)
            {
                OfferBuilding();
                return;
            }
            int rent = RentOf(tile);
            if (UseKept(seat, StreetCardKind.RentShield))
            {
                Tell(StreetEventKind.ShieldUsed, seat, tile, rent, owner);
                rent = 0;
            }
            Owe(seat, owner, rent, StreetAfterDebt.OfferBuyout);
        }

        private void OfferBuilding()
        {
            if (Config.Tiles[CurrentTile].IsCity && MostBuildings(State.Turn) > 0) State.Step = StreetStep.Build;
            else Finish();
        }

        private void OfferBuyout()
        {
            int tile = CurrentTile;
            if (Config.HasBuyout && Config.Tiles[tile].IsCity && State.Level[tile] < Landmark && State.Cash[State.Turn] >= BuyoutPrice(tile))
                State.Step = StreetStep.BuyOut;
            else Finish();
        }

        private void Buy(int houses)
        {
            int seat = State.Turn;
            int tile = CurrentTile;
            State.Cash[seat] -= Config.Tiles[tile].Price;
            State.Owner[tile] = seat;
            Tell(StreetEventKind.Bought, seat, tile, Config.Tiles[tile].Price);
            if (CheckInstantWins()) return;
            if (houses > 0) Build(houses);
            else Finish();
        }

        private void Build(int count)
        {
            int seat = State.Turn;
            int tile = CurrentTile;
            for (int i = 0; i < count; i++)
            {
                State.Cash[seat] -= State.Level[tile] == MaxHouses ? LandmarkCost(tile) : HouseCost(tile);
                State.Level[tile]++;
                Tell(StreetEventKind.Built, seat, tile, State.Level[tile]);
            }
            Finish();
        }

        private void BuyOut()
        {
            int seat = State.Turn;
            int tile = CurrentTile;
            int owner = State.Owner[tile];
            int price = BuyoutPrice(tile);
            State.Cash[seat] -= price;
            State.Cash[owner] += price;
            State.Owner[tile] = seat;
            Tell(StreetEventKind.BoughtOut, seat, tile, price, owner);
            if (CheckInstantWins()) return;
            // The landmark waits for a later landing.
            if (State.Level[tile] < MaxHouses) OfferBuilding();
            else Finish();
        }

        private void LeaveUnbought()
        {
            if (!Config.HasAuctions)
            {
                Finish();
                return;
            }
            State.HighBid = 0;
            State.HighBidder = None;
            State.SideNumber++;
            State.Step = StreetStep.Auction;
            Tell(StreetEventKind.AuctionStarted, State.Turn, CurrentTile);
        }

        private void CloseAuction()
        {
            int tile = CurrentTile;
            int buyer = State.HighBidder;
            Tell(StreetEventKind.AuctionEnded, buyer, tile, State.HighBid);
            if (buyer != None)
            {
                State.Cash[buyer] -= State.HighBid;
                State.Owner[tile] = buyer;
                if (CheckInstantWins()) return;
            }
            Finish();
        }

        private void AcceptTrade()
        {
            StreetTrade trade = State.Trade;
            int from = State.Turn;
            State.Cash[from] += trade.WantsCash - trade.GivesCash;
            State.Cash[trade.To] += trade.GivesCash - trade.WantsCash;
            foreach (int tile in trade.Gives) State.Owner[tile] = trade.To;
            foreach (int tile in trade.Wants) State.Owner[tile] = from;
            Tell(StreetEventKind.Traded, from, other: trade.To);
            if (!CheckInstantWins()) EndTrade();
        }

        private void EndTrade()
        {
            State.Trade = null;
            State.Step = StreetStep.Roll;
        }

        private void ChooseFestival()
        {
            if (OwnsAnything(State.Turn)) State.Step = StreetStep.Festival;
            else
            {
                Tell(StreetEventKind.NoEffect, State.Turn, CurrentTile);
                Finish();
            }
        }

        private void SetFestival(int tile)
        {
            State.FestivalTile = tile;
            Tell(StreetEventKind.Festival, State.Turn, tile);
        }

        // ---- Chance ----

        private void DrawCard()
        {
            BillionStreetState s = State;
            if (s.Deck.Count == 0)
            {
                s.Deck.AddRange(s.Used);
                s.Used.Clear();
                s.Random.Shuffle(s.Deck);
            }
            int seat = s.Turn;
            StreetCardKind card = s.Deck[s.Deck.Count - 1];
            s.Deck.RemoveAt(s.Deck.Count - 1);
            Tell(StreetEventKind.Drew, seat, CurrentTile, (int)card);
            if (card is StreetCardKind.FreeFerry or StreetCardKind.RentShield)
            {
                s.Kept[seat].Add(card);
                Finish();
                return;
            }
            s.Used.Add(card);
            int amount = amounts[card];
            switch (card)
            {
                case StreetCardKind.LuckyMoney:
                    s.Cash[seat] += amount;
                    Tell(StreetEventKind.Received, seat, amount: amount);
                    Finish();
                    break;
                case StreetCardKind.StreetFood: Owe(seat, Bank, amount, StreetAfterDebt.Finish); break;
                case StreetCardKind.Birthday:
                    for (int i = 1; i < Players; i++)
                    {
                        int other = (seat + i) % Players;
                        if (!s.IsOut[other]) s.Debts.Add(new StreetDebt(other, seat, amount));
                    }
                    s.AfterDebt = StreetAfterDebt.Finish;
                    Settle();
                    break;
                case StreetCardKind.BackToStart: MoveForwardTo(0); break;
                case StreetCardKind.Storm: GoToIsland(); break;
                case StreetCardKind.FreeTicket: s.Step = StreetStep.FreeTicket; break;
                case StreetCardKind.HostFestival: ChooseFestival(); break;
                case StreetCardKind.Typhoon: Typhoon(); break;
                case StreetCardKind.Repairs: Owe(seat, Bank, amount * CountBuildings(seat), StreetAfterDebt.Finish); break;
                case StreetCardKind.StepBack: StepBack(amount); break;
                case StreetCardKind.TaxInspection: Owe(seat, Bank, TaxOf(seat), StreetAfterDebt.Finish); break;
            }
        }

        private void StepBack(int steps)
        {
            int from = CurrentTile;
            int tile = (from - steps + TileCount) % TileCount;
            Tell(StreetEventKind.Moved, State.Turn, tile, -steps, from);
            State.Position[State.Turn] = tile;
            if (tile == 0) PaySalary();
            Resolve();
        }

        private void Typhoon()
        {
            int hit = None;
            for (int tile = 0; tile < TileCount; tile++)
            {
                if (State.Owner[tile] != State.Turn || State.Level[tile] is 0 or Landmark) continue;
                bool isWorse = hit == None || State.Level[tile] > State.Level[hit]
                    || (State.Level[tile] == State.Level[hit] && Config.Tiles[tile].Price > Config.Tiles[hit].Price);
                if (isWorse) hit = tile;
            }
            if (hit == None) Tell(StreetEventKind.NoEffect, State.Turn, CurrentTile);
            else
            {
                State.Level[hit]--;
                Tell(StreetEventKind.Typhoon, State.Turn, hit, State.Level[hit]);
            }
            Finish();
        }

        // A landmark counts as four houses, which is also its level.
        private int CountBuildings(int seat)
        {
            int count = 0;
            for (int tile = 0; tile < TileCount; tile++)
            {
                if (State.Owner[tile] == seat) count += State.Level[tile];
            }
            return count;
        }

        private bool UseKept(int seat, StreetCardKind card)
        {
            if (!State.Kept[seat].Remove(card)) return false;
            State.Used.Add(card);
            return true;
        }

        // ---- Debts ----

        private void Take(int seat, int amount, int creditor)
        {
            State.Cash[seat] -= amount;
            if (creditor != Bank) State.Cash[creditor] += amount;
            Tell(StreetEventKind.Paid, seat, CurrentTile, amount, creditor);
        }

        private void Owe(int seat, int creditor, int amount, StreetAfterDebt after)
        {
            State.AfterDebt = after;
            if (amount > 0) State.Debts.Add(new StreetDebt(seat, creditor, amount));
            Settle();
        }

        // Pays what can be paid, in order. Stops when somebody has to sell something first.
        private void Settle()
        {
            BillionStreetState s = State;
            while (s.Debts.Count > 0)
            {
                StreetDebt debt = s.Debts[0];
                if (s.Cash[debt.Seat] < debt.Amount && s.Cash[debt.Seat] + SaleValue(debt.Seat) >= debt.Amount)
                {
                    if (s.Step != StreetStep.Raise)
                    {
                        s.Step = StreetStep.Raise;
                        s.SideNumber++;
                        Tell(StreetEventKind.MustRaise, debt.Seat, amount: debt.Amount, other: debt.Creditor);
                    }
                    return;
                }
                s.Debts.RemoveAt(0);
                // The next player who is short gets a decision of their own.
                if (s.Step == StreetStep.Raise) s.Step = StreetStep.Roll;
                if (s.Cash[debt.Seat] >= debt.Amount)
                {
                    Take(debt.Seat, debt.Amount, debt.Creditor);
                    continue;
                }
                GoBankrupt(debt);
                if (IsOver) return;
                if (debt.Seat != s.Turn) continue;
                NextTurn();
                return;
            }
            switch (s.AfterDebt)
            {
                case StreetAfterDebt.OfferBuyout: OfferBuyout(); break;
                case StreetAfterDebt.LeaveIsland:
                    LeaveIsland();
                    MoveByDice();
                    break;
                default: Finish(); break;
            }
        }

        private void SellBuilding(int tile)
        {
            int seat = State.Owner[tile];
            int amount = BuildingSale(tile);
            State.Level[tile]--;
            State.Cash[seat] += amount;
            Tell(StreetEventKind.Sold, seat, tile, amount, State.Level[tile]);
        }

        private void SellProperty(int tile)
        {
            int seat = State.Owner[tile];
            int amount = PropertySale(tile);
            State.Cash[seat] += amount;
            Tell(StreetEventKind.Sold, seat, tile, amount, None);
            Free(tile);
        }

        private void Free(int tile)
        {
            State.Owner[tile] = None;
            State.Level[tile] = 0;
            if (State.FestivalTile == tile) SetFestival(None);
        }

        private void SellForMe()
        {
            StreetDebt debt = State.Debts[0];
            while (State.Cash[debt.Seat] < debt.Amount)
            {
                int building = None;
                int property = None;
                for (int tile = 0; tile < TileCount; tile++)
                {
                    if (State.Owner[tile] != debt.Seat) continue;
                    if (property == None || Config.Tiles[tile].Price < Config.Tiles[property].Price) property = tile;
                    if (State.Level[tile] > 0 && (building == None || TopBuildingCost(tile) < TopBuildingCost(building))) building = tile;
                }
                if (building != None) SellBuilding(building);
                else SellProperty(property);
            }
        }

        private void GoBankrupt(StreetDebt debt)
        {
            BillionStreetState s = State;
            int seat = debt.Seat;
            int left = s.Cash[seat] + SaleValue(seat);
            s.Cash[seat] = 0;
            if (debt.Creditor != Bank) s.Cash[debt.Creditor] += left;
            for (int tile = 0; tile < TileCount; tile++)
            {
                if (s.Owner[tile] == seat) Free(tile);
            }
            s.Used.AddRange(s.Kept[seat]);
            s.Kept[seat].Clear();
            s.IsOut[seat] = true;
            s.IsOnIsland[seat] = false;
            s.CanTravel[seat] = false;
            s.OutOrder.Add(seat);
            Tell(StreetEventKind.Bankrupt, seat, amount: debt.Amount, other: debt.Creditor);
            if (PlayersLeft == 1) End(Array.IndexOf(s.IsOut, false), StreetWin.LastPlayer);
        }

        // ---- Turns and the end ----

        private void Finish()
        {
            if (!State.RollsAgain)
            {
                NextTurn();
                return;
            }
            State.RollsAgain = false;
            State.Step = StreetStep.Roll;
            Tell(StreetEventKind.RollAgain, State.Turn);
        }

        private void NextTurn()
        {
            BillionStreetState s = State;
            s.HasPlayed[s.Turn] = true;
            s.Debts.Clear();
            s.RollsAgain = false;
            s.HasTraded = false;
            s.DoublesInARow = 0;
            bool isRoundOver = true;
            for (int seat = 0; seat < Players; seat++) isRoundOver &= s.IsOut[seat] || s.HasPlayed[seat];
            if (isRoundOver)
            {
                if (s.Round >= Config.RoundCap || s.IsTimeUp)
                {
                    EndAtCap();
                    return;
                }
                Array.Clear(s.HasPlayed, 0, Players);
                s.Round++;
                Tell(StreetEventKind.RoundStarted, s.Turn, amount: s.Round);
            }
            do s.Turn = (s.Turn + 1) % Players; while (s.IsOut[s.Turn]);
            s.TurnNumber++;
            s.Step = StreetStep.Roll;
        }

        private bool CheckInstantWins()
        {
            for (int i = 0; i < Players; i++)
            {
                // The active player first: they win when one trade completes two sets.
                int seat = (State.Turn + i) % Players;
                if (State.IsOut[seat]) continue;
                StreetWin win = InstantWinOf(seat);
                if (win == StreetWin.None) continue;
                End(seat, win);
                return true;
            }
            return false;
        }

        private StreetWin InstantWinOf(int seat)
        {
            for (int side = 0; side < 4 && Config.WinBySide; side++)
            {
                if (OwnsSide(seat, side)) return StreetWin.Side;
            }
            if (Config.WinByGroups && GroupsOf(seat) >= Config.GroupsToWin) return StreetWin.Groups;
            return Config.WinByResorts && ResortsOf(seat) == Config.ResortRents.Count ? StreetWin.Resorts : StreetWin.None;
        }

        /// <summary>How many whole colour groups a player owns.</summary>
        public int GroupsOf(int seat)
        {
            int last = -1;
            foreach (StreetTile tile in Config.Tiles) last = Math.Max(last, tile.Group);
            int count = 0;
            for (int group = 0; group <= last; group++)
            {
                if (OwnsGroup(seat, group)) count++;
            }
            return count;
        }

        private void EndAtCap()
        {
            int best = None;
            for (int seat = 0; seat < Players; seat++)
            {
                if (PlaceOf(seat) != 1) continue;
                // Nobody wins alone when two players are exactly equal; they share first place.
                best = best == None ? seat : int.MaxValue;
            }
            End(best == int.MaxValue ? None : best, StreetWin.Cap);
        }

        private void End(int winner, StreetWin win)
        {
            State.Winner = winner;
            State.Win = win;
            State.Step = StreetStep.GameOver;
            Tell(StreetEventKind.Won, winner);
        }

        private void Tell(StreetEventKind kind, int seat, int tile = None, int amount = 0, int other = None) =>
            events.Add(new StreetEvent(kind, seat, tile, amount, other));
    }
}
