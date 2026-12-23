using System.Collections.Generic;

namespace BaseGame.Rules.ShortFuse
{
    /// <summary>Every kind of card. The snacks at the end only work as a pair.</summary>
    public enum FuseCard { Firecracker, WaterBucket, PassTheBox, Tiptoe, Shake, Peek, Gimme, NoWay, Cookie, Popcorn, IceCream, Pizza, Burger }

    /// <summary>The numbers of one game (design doc: Next games, Short Fuse).</summary>
    public sealed class ShortFuseConfig
    {
        public const int Kinds = (int)FuseCard.Burger + 1;

        /// <summary>Cards dealt to everyone, on top of one Water Bucket.</summary>
        public int HandSize = 7;

        /// <summary>How many of each card the deck has, by <see cref="FuseCard"/>. Firecrackers and buckets are counted apart.</summary>
        public int[] Counts = { 0, 0, 4, 4, 4, 5, 4, 5, 4, 4, 4, 4, 4 };

        /// <summary>The same with <see cref="BigTable"/> players or more.</summary>
        public int[] BigCounts = { 0, 0, 6, 6, 6, 7, 6, 8, 6, 6, 6, 6, 6 };
        public int BigTable = 6;

        /// <summary>Spare Water Buckets in the deck, by number of players from 2 to 6.</summary>
        public int[] SpareBuckets = { 2, 2, 2, 1, 3 };
        public int PeekCount = 3;
        public int BoxTurns = 2;

        /// <summary>Players who are out vote once a round for somebody who gets a card back from the discard pile.</summary>
        public bool HasGhosts = true;
    }

    public enum ShortFuseStep
    {
        /// <summary>Play cards, or draw one to end the turn.</summary>
        Turn,

        /// <summary>A card was played, and anyone can still say No Way.</summary>
        Window,

        /// <summary>The target of a Gimme picks the card to give.</summary>
        Give,

        /// <summary>A Water Bucket saved the player, who now hides the Firecracker.</summary>
        Hide,
        GameOver
    }

    public enum ShortFuseAction { Play, Draw, NoWay, CloseWindow, Give, Hide, Vote }

    /// <summary>What one player wants to do. A game's moves, in order, replay it.</summary>
    public readonly struct ShortFuseMove
    {
        public ShortFuseMove(int seat, ShortFuseAction action, FuseCard card = default, int target = ShortFuseState.None)
        {
            Seat = seat;
            Action = action;
            Card = card;
            Target = target;
        }

        public int Seat { get; }
        public ShortFuseAction Action { get; }

        /// <summary>The card to play or give.</summary>
        public FuseCard Card { get; }

        /// <summary>The player it is meant for. For <see cref="ShortFuseAction.Hide"/>: how many cards go on top of the Firecracker.</summary>
        public int Target { get; }

        public override string ToString() => Seat + " " + Action + " " + Card + " " + Target;
    }

    public enum ShortFuseEventKind { Played, SaidNoWay, Cancelled, Happened, Drew, FoundFirecracker, Saved, Hidden, Out, Took, TurnStarted, Gift, Won }

    /// <summary>One thing that happened, for the table to show.</summary>
    public readonly struct ShortFuseEvent
    {
        public ShortFuseEvent(ShortFuseEventKind kind, int seat, FuseCard card = default, int target = ShortFuseState.None)
        {
            Kind = kind;
            Seat = seat;
            Card = card;
            Target = target;
        }

        public ShortFuseEventKind Kind { get; }
        public int Seat { get; }

        /// <summary>The card it is about. Only its new owner may see a card that was drawn or taken.</summary>
        public FuseCard Card { get; }
        public int Target { get; }
    }

    /// <summary>Everything about one game, in plain data. Only <see cref="ShortFuseGame"/> changes it; tests set it up.</summary>
    public sealed class ShortFuseState
    {
        public const int None = -1;

        public Pcg32 Random;

        /// <summary>The last card of the list is the top of the deck.</summary>
        public readonly List<FuseCard> Deck = new List<FuseCard>();
        public readonly List<FuseCard> Discard = new List<FuseCard>();
        public List<FuseCard>[] Hands;

        /// <summary>What each player knows about the top of the deck, the next card first.</summary>
        public List<FuseCard>[] Known;

        /// <summary>The seats that are out, the first one first.</summary>
        public readonly List<int> Out = new List<int>();
        public ShortFuseStep Step;
        public int Turn;

        /// <summary>How many turns this player still has to take, with this one.</summary>
        public int TurnsLeft = 1;

        /// <summary>True when the player got their turns from a Pass the Box.</summary>
        public bool IsBoxed;

        /// <summary>The card in the No Way window or being answered, who played it and at whom.</summary>
        public FuseCard Pending;
        public int PendingTarget = None;

        /// <summary>True while an uneven number of No Ways lies on the card.</summary>
        public bool IsCancelled;

        /// <summary>Who said the last No Way in this window.</summary>
        public int LastNoWay = None;

        /// <summary>The vote of each player who is out, for this round.</summary>
        public int[] Votes;
        public int Round = 1;
        public int TurnsTaken;

        /// <summary>Counts every decision, so timers know when a new one starts.</summary>
        public int DecisionNumber;
    }
}
