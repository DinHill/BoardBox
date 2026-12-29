using System;
using System.Collections.Generic;
using BaseGame.Rules.BillionStreet;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    public sealed partial class BillionStreetScreen
    {
        private int bidAmount;
        private int auctionSecond;
        private int tradeSecond;
        private int bidAtPress;
        private int jumpAtPress;
        private ScrollView market;

        private void BindMarketButtons()
        {
            // A price can change between pointer down and up. Only submit the
            // price actually seen, and never convert a roll tap into a bid.
            roll.RegisterCallback<PointerDownEvent>(_ => bidAtPress = bidAmount, TrickleDown.TrickleDown);
            extra.RegisterCallback<PointerDownEvent>(_ => jumpAtPress = bidAmount, TrickleDown.TrickleDown);
            roll.clicked += () =>
            {
                if (bidAtPress == 0 && bidAmount == 0) Roll();
                else if (bidAmount > 0 && bidAtPress == bidAmount) Submit(StreetAction.Bid, bidAmount);
            };
            extra.clicked += () => { if (jumpAtPress == bidAmount) onExtra?.Invoke(); };
        }

        // Reuse the two large dice controls for the next two price choices.
        private void ShowAuction()
        {
            ShowCard(false);
            int step = Game.Config.BidStep;
            int next = State.HighBid + step;
            bool leading = You >= 0 && State.HighBidder == You;
            bool canBid = You >= 0 && Game.IsLegal(new BillionStreetMove(You, StreetAction.Bid, next));
            bidAmount = canBid ? next : 0;
            roll.text = canBid ? "Bid " + StreetText.Coins(next) : leading ? "Leading" : "Watching";
            roll.EnableInClassList("btn--off", !canBid);
            int jump = State.HighBid + 10 * step;
            if (canBid && jump <= State.Cash[You])
                SetExtra("Bid " + StreetText.Coins(jump), () => Submit(StreetAction.Bid, jump));
            line.text = TileName(Game.CurrentTile) + "\n" + (State.HighBidder < 0 ? "No bids yet" :
                NameOf(State.HighBidder) + " · " + StreetText.Coins(State.HighBid));
            auctionSecond = -1;
            UpdateAuctionClock();
        }

        private void UpdateAuctionClock()
        {
            int seconds = Mathf.CeilToInt(match.SecondsLeft);
            if (seconds == auctionSecond) return;
            auctionSecond = seconds;
            status.text = "Auction · " + seconds + "s";
        }

        private bool CanExchange(int seat, int tile) => State.Owner[tile] == seat && State.Level[tile] == 0;

        private bool HasProperty(int seat)
        {
            for (int i = 0; i < Game.TileCount; i++) if (CanExchange(seat, i)) return true;
            return false;
        }

        private void ShowTradePartners()
        {
            if (!Game.Config.HasTrading || State.HasTraded) return;
            bool canGive = HasProperty(You);
            for (int seat = 0; seat < Players.Count; seat++)
            {
                if (seat == You || State.IsOut[seat] || !canGive && !HasProperty(seat)) continue;
                int partner = seat;
                Plates[seat].SetTap(Players[seat].Name, () => ComposeTrade(partner));
                if (!State.IsOnIsland[You]) status.text = "Tap name to trade";
            }
        }

        private static Button Choice(string text, Action action)
        {
            var button = new Button(action) { text = text };
            button.RemoveFromClassList(Button.ussClassName);
            button.AddToClassList("market__choice");
            return button;
        }

        private static Label Caption(string text)
        {
            var label = new Label(text) { enableRichText = false };
            label.AddToClassList("market__caption");
            return label;
        }

        private ScrollView MarketList()
        {
            market = new ScrollView(ScrollViewMode.Vertical);
            market.AddToClassList("market");
            FitMarket();
            return market;
        }

        private void FitMarket()
        {
            if (market != null) market.style.height = Mathf.Clamp(SizeOf(area).y - 245f, 104f, 350f);
        }

        private void ComposeTrade(int other)
        {
            if (!IsYours || State.Step != StreetStep.Roll || State.HasTraded) return;
            isAsking = true;
            var trade = new StreetTrade { To = other };
            var list = MarketList();
            AddSide(list, You, trade);
            AddSide(list, other, trade);
            BillionStreetMove Offer() => new BillionStreetMove(You, StreetAction.OfferTrade, trade: trade);
            Ui.Prompt.Show("Trade with " + Players[other].Name, "Choose at least one property.", "Review",
                () => ReviewTrade(Offer()), "Cancel", content: list, canConfirm: () => Game.IsLegal(Offer()));
        }

        private void AddSide(ScrollView list, int seat, StreetTrade trade)
        {
            bool gives = seat == You;
            string title = gives ? "You give" : "You get";
            int cash = State.Cash[seat];
            var caption = Caption(string.Empty);
            list.Add(caption);
            var row = new VisualElement();
            row.AddToClassList("market__cash");
            var slider = new SliderInt(0, Mathf.Max(1, cash)) { value = 0 };
            slider.AddToClassList("market__slider");
            void SetCash(int amount)
            {
                caption.text = title + " · " + StreetText.Coins(amount) + " / " + StreetText.Coins(cash) + " coins";
                if (gives) trade.GivesCash = amount;
                else trade.WantsCash = amount;
                Ui.Prompt.Refresh();
            }
            slider.RegisterValueChangedCallback(change => SetCash(change.newValue));
            row.Add(Choice("−1", () => slider.value--));
            row.Add(slider);
            row.Add(Choice("+1", () => slider.value++));
            row.SetEnabled(cash > 0);
            list.Add(row);
            SetCash(0);

            var selected = new List<int>();
            for (int i = 0; i < Game.TileCount; i++)
            {
                if (!CanExchange(seat, i)) continue;
                int tile = i;
                string name = TileName(tile) + " · " + StreetText.Coins(Game.Config.Tiles[tile].Price);
                Button property = null;
                property = Choice(name, () =>
                {
                    bool take = !selected.Remove(tile);
                    if (take) selected.Add(tile);
                    property.EnableInClassList("market__choice--selected", take);
                    property.text = take ? "+  " + name : name;
                    if (gives) trade.Gives = selected.ToArray();
                    else trade.Wants = selected.ToArray();
                    Ui.Prompt.Refresh();
                });
                list.Add(property);
            }
        }

        private ScrollView Terms(StreetTrade trade, bool sending)
        {
            var list = MarketList();
            void AddTerms(string label, int[] tiles, int amount)
            {
                list.Add(Caption(label + " · " + StreetText.Coins(amount) + " coins"));
                foreach (int tile in tiles)
                    list.Add(Caption("• " + TileName(tile) + (State.FestivalTile == tile ? " (festival)" : string.Empty)));
            }
            AddTerms(sending ? "You give" : "You get", trade.Gives, trade.GivesCash);
            AddTerms(sending ? "You get" : "You give", trade.Wants, trade.WantsCash);
            return list;
        }

        private void ReviewTrade(BillionStreetMove offer)
        {
            Ui.Prompt.Show("Offer to " + Players[offer.Trade.To].Name, "One offer per turn.", "Send offer",
                () => { if (!match.Submit(offer)) Refresh(); }, "Cancel",
                content: Terms(offer.Trade, true), canConfirm: () => Game.IsLegal(offer));
        }

        private void AnswerTrade()
        {
            tradeSecond = -1;
            isAsking = true;
            Ui.Prompt.Show("Offer from " + Players[State.Turn].Name, "Check both sides before accepting.", "Accept",
                () => Submit(StreetAction.AcceptTrade), "Decline", content: Terms(State.Trade, false),
                onSecondary: () => Submit(StreetAction.DeclineTrade), secondaryCommits: true);
        }
    }
}
