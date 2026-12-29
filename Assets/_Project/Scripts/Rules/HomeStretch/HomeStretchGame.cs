using System;
using System.Collections.Generic;

namespace BaseGame.Rules.HomeStretch
{
    /// <summary>
    /// The rules of Home Stretch (design doc: Home Stretch), International and Vietnamese. It knows nothing
    /// about time, bots or the screen. The same seed and moves always give the same game.
    /// </summary>
    public sealed class HomeStretchGame
    {
        /// <summary>Returned when a horse cannot use the roll.</summary>
        public const int NoTarget = -1;
        private const int Stable = HomeStretchBoard.Stable;
        private const int Gate = HomeStretchBoard.Gate;
        private const int Home = HomeStretchBoard.Home;

        private readonly List<HomeStretchEvent> events = new List<HomeStretchEvent>();
        private readonly List<HomeStretchMove> history = new List<HomeStretchMove>();

        public HomeStretchGame(HomeStretchConfig config, int players, ulong seed)
        {
            if (players is < 2 or > HomeStretchBoard.Colours) throw new ArgumentOutOfRangeException(nameof(players));
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Players = players;
            State = new HomeStretchState(players, config.Horses, new Pcg32(seed));
            State.Turn = State.Random.Next(players);
        }

        public HomeStretchConfig Config { get; }
        public HomeStretchState State { get; }
        public int Players { get; }

        /// <summary>What the last move did, in order. Cleared by the next move.</summary>
        public IReadOnlyList<HomeStretchEvent> Events => events;

        /// <summary>Every move so far.</summary>
        public IReadOnlyList<HomeStretchMove> History => history;
        public bool IsOver => State.Step == HomeStretchStep.GameOver;

        // ---- Asking ----

        public int ColourOf(int seat) => HomeStretchBoard.ColourOf(seat, Players);

        // Both dice share a roll. An entry spends the selected die and each landing resolves separately.
        private bool PairBonus => State.Roll == State.SecondRoll ||
            (Config.IsVietnamese && ((State.Roll == 1 && State.SecondRoll == 6) || (State.Roll == 6 && State.SecondRoll == 1)));

        private bool CanLeave(int face) => Config.TwoDice ? PairBonus || (!Config.IsVietnamese && face == 6) : Config.IsBonus(face);

        public bool CanUse(bool second)
        {
            if (State.Step != HomeStretchStep.Move || (second ? !Config.TwoDice || State.SecondUsed : State.FirstUsed)) return false;
            for (int horse = 0; horse < Config.Horses; horse++)
                if (TargetOf(State.Turn, horse, State.Face(second)) != NoTarget) return true;
            return false;
        }

        public bool HasDieChoice => State.Roll != State.SecondRoll && CanUse(false) && CanUse(true);
        public bool UseSecond => !CanUse(false) && CanUse(true);

        /// <summary>The step this horse would land on with this roll, or <see cref="NoTarget"/>.</summary>
        public int TargetOf(int seat, int horse, int roll)
        {
            if (roll < 1 || roll > 6) return NoTarget;
            int step = State.Steps[seat, horse];
            if (step == Stable)
            {
                if (!CanLeave(roll)) return NoTarget;
                return Config.IsVietnamese && Holds(seat, 0) ? NoTarget : 0;
            }
            if (!Config.IsVietnamese) return step + roll <= Home ? step + roll : NoTarget;
            if (step > Gate) return roll == step - Gate + 1 && !Holds(seat, step + 1) ? step + 1 : NoTarget;

            int target = step + roll;
            if (step == Gate)
            {
                for (int square = Gate + 1; square <= target; square++)
                {
                    if (Holds(seat, square)) return NoTarget;
                }
                return target;
            }
            if (target > Gate || Holds(seat, target)) return NoTarget;
            for (int square = step + 1; square < target; square++)
            {
                if (IsAnyoneOn(HomeStretchBoard.IndexOf(ColourOf(seat), square))) return NoTarget;
            }
            return target;
        }

        /// <summary>Why a horse cannot use this roll, for a player who tries.</summary>
        public HomeStretchBlock WhyNot(int seat, int horse, int roll)
        {
            if (TargetOf(seat, horse, roll) != NoTarget) return HomeStretchBlock.None;
            int step = State.Steps[seat, horse];
            if (step == Stable) return CanLeave(roll) ? HomeStretchBlock.StartTaken : HomeStretchBlock.NeedsBonus;
            if (step == Home) return HomeStretchBlock.AlreadyHome;
            if (!Config.IsVietnamese) return HomeStretchBlock.TooFar;
            if (step > Gate) return roll == step - Gate + 1 ? HomeStretchBlock.InTheWay : HomeStretchBlock.NeedsNextNumber;
            return step < Gate && step + roll > Gate ? HomeStretchBlock.TooFar : HomeStretchBlock.InTheWay;
        }

        public bool IsLegal(HomeStretchMove move)
        {
            if (IsOver || move.Seat != State.Turn) return false;
            if (move.Action == HomeStretchAction.Roll) return State.Step == HomeStretchStep.Roll;
            if (move.Action is not (HomeStretchAction.Move or HomeStretchAction.MoveSecond)) return false;
            bool second = move.Action == HomeStretchAction.MoveSecond;
            return CanUse(second) && move.Horse >= 0 && move.Horse < Config.Horses
                && TargetOf(move.Seat, move.Horse, State.Face(second)) != NoTarget;
        }

        /// <summary>
        /// Fills <paramref name="into"/> with the horses that can use the roll. Horses that would make exactly the
        /// same move count once, as the lowest number.
        /// </summary>
        public void Choices(int seat, int roll, List<int> into)
        {
            into.Clear();
            for (int horse = 0; horse < Config.Horses; horse++)
            {
                if (TargetOf(seat, horse, roll) == NoTarget) continue;
                int step = State.Steps[seat, horse];
                if (!into.Exists(other => State.Steps[seat, other] == step)) into.Add(horse);
            }
        }

        /// <summary>How many opponent horses a move to this step sends back.</summary>
        public int CapturesAt(int seat, int step)
        {
            if (step > Gate || step < 0) return 0;
            int index = HomeStretchBoard.IndexOf(ColourOf(seat), step);
            if (!Config.IsVietnamese && HomeStretchBoard.IsSafe(index)) return 0;
            int count = 0;
            for (int other = 0; other < Players; other++)
            {
                if (other == seat) continue;
                for (int horse = 0; horse < Config.Horses; horse++)
                {
                    if (IndexOf(other, horse) == index) count++;
                }
            }
            return count;
        }

        /// <summary>The track square a horse is on, or -1 when it is in its stable or column.</summary>
        public int IndexOf(int seat, int horse)
        {
            int step = State.Steps[seat, horse];
            return step is >= 0 and <= Gate ? HomeStretchBoard.IndexOf(ColourOf(seat), step) : -1;
        }

        /// <summary>Every step of a player's horses together. A horse in the stable counts 0.</summary>
        public int Progress(int seat)
        {
            int total = 0;
            for (int horse = 0; horse < Config.Horses; horse++) total += Math.Max(0, State.Steps[seat, horse]);
            return total;
        }

        /// <summary>Horses that are home. In Vietnamese rules the whole column counts.</summary>
        public int HorsesHome(int seat)
        {
            int count = 0;
            for (int horse = 0; horse < Config.Horses; horse++)
            {
                if (Config.IsVietnamese ? State.Steps[seat, horse] > Gate : State.Steps[seat, horse] == Home) count++;
            }
            return count;
        }

        /// <summary>
        /// Horses that need no more moves. In Vietnamese rules these fill the column from the top, so this only reaches
        /// the number of horses when the game is won.
        /// </summary>
        public int HorsesDone(int seat)
        {
            if (!Config.IsVietnamese) return HorsesHome(seat);
            int count = 0;
            while (count < Config.Horses && Holds(seat, Home - count)) count++;
            return count;
        }

        /// <summary>A player's place: 1 is first, and equal progress shares a place.</summary>
        public int PlaceOf(int seat)
        {
            if (seat == State.Winner) return 1;
            int place = 1;
            for (int other = 0; other < Players; other++)
            {
                if (other == State.Winner || Progress(other) > Progress(seat)) place++;
            }
            return place;
        }

        // ---- Playing ----

        /// <summary>Makes a move. False, and nothing changes, when it is not legal.</summary>
        public bool Apply(HomeStretchMove move)
        {
            if (!IsLegal(move)) return false;
            events.Clear();
            history.Add(move);
            if (move.Action == HomeStretchAction.Roll) Roll();
            else Move(move.Horse, move.Action == HomeStretchAction.MoveSecond);
            return true;
        }

        private void Roll()
        {
            HomeStretchState s = State;
            s.Roll = s.Random.RollDie();
            s.SecondRoll = Config.TwoDice ? s.Random.RollDie() : 0;
            s.FirstUsed = s.SecondUsed = s.ExtraRoll = false;
            Tell(HomeStretchEventKind.Rolled, from: s.SecondRoll, to: s.Roll);
            bool isBonus = Config.TwoDice ? PairBonus : Config.IsBonus(s.Roll);
            s.BonusInARow = isBonus ? s.BonusInARow + 1 : 0;
            if (s.BonusInARow >= Config.BonusLimit)
            {
                Tell(HomeStretchEventKind.TooManyBonus);
                NextPlayer();
                return;
            }
            s.Step = HomeStretchStep.Move;
            if (CanUse(false) || CanUse(true)) return;
            Tell(HomeStretchEventKind.NoMove);
            Finish(isBonus);
        }

        private void Move(int horse, bool second)
        {
            HomeStretchState s = State;
            int seat = s.Turn;
            int from = s.Steps[seat, horse];
            int target = TargetOf(seat, horse, s.Face(second));
            if (second) s.SecondUsed = true;
            else s.FirstUsed = true;
            bool captures = CapturesAt(seat, target) > 0;
            s.Steps[seat, horse] = target;
            Tell(HomeStretchEventKind.Moved, horse, from, target);
            if (captures) SendBack(seat, HomeStretchBoard.IndexOf(ColourOf(seat), target));
            if (target == Home) Tell(HomeStretchEventKind.ReachedHome, horse);

            if (HasWon(seat))
            {
                s.Winner = seat;
                s.Step = HomeStretchStep.GameOver;
                Tell(HomeStretchEventKind.Won);
                return;
            }
            s.ExtraRoll |= (captures && Config.ExtraAfterCapture) || (target == Home && Config.ExtraAfterHome);
            if (Config.TwoDice && CanUse(!second)) return;
            Finish(s.ExtraRoll || (Config.TwoDice ? PairBonus : Config.IsBonus(s.Roll)));
        }

        private void SendBack(int seat, int index)
        {
            for (int other = 0; other < Players; other++)
            {
                if (other == seat) continue;
                for (int horse = 0; horse < Config.Horses; horse++)
                {
                    if (IndexOf(other, horse) != index) continue;
                    events.Add(new HomeStretchEvent(HomeStretchEventKind.Captured, other, horse, State.Steps[other, horse], Stable));
                    State.Steps[other, horse] = Stable;
                    State.Captures[seat]++;
                }
            }
        }

        private bool HasWon(int seat)
        {
            // Vietnamese horses never share a square, so this means they fill the top of the column.
            int needed = Config.IsVietnamese ? Home - Config.Horses + 1 : Home;
            for (int horse = 0; horse < Config.Horses; horse++)
            {
                if (State.Steps[seat, horse] < needed) return false;
            }
            return true;
        }

        private void Finish(bool rollAgain)
        {
            if (rollAgain)
            {
                Tell(HomeStretchEventKind.RollAgain);
                State.RollNumber++;
                State.Step = HomeStretchStep.Roll;
            }
            else NextPlayer();
        }

        private void NextPlayer()
        {
            State.Turn = (State.Turn + 1) % Players;
            State.BonusInARow = 0;
            State.RollNumber++;
            State.Step = HomeStretchStep.Roll;
        }

        private bool Holds(int seat, int step)
        {
            for (int horse = 0; horse < Config.Horses; horse++)
            {
                if (State.Steps[seat, horse] == step) return true;
            }
            return false;
        }

        private bool IsAnyoneOn(int index)
        {
            for (int seat = 0; seat < Players; seat++)
            {
                for (int horse = 0; horse < Config.Horses; horse++)
                {
                    if (IndexOf(seat, horse) == index) return true;
                }
            }
            return false;
        }

        private void Tell(HomeStretchEventKind kind, int horse = 0, int from = 0, int to = 0) =>
            events.Add(new HomeStretchEvent(kind, State.Turn, horse, from, to));
    }
}
