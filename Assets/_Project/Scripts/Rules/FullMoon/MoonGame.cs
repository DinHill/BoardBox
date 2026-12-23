using System;
using System.Collections.Generic;

namespace BaseGame.Rules.FullMoon
{
    /// <summary>Something a player said with a button. About is a seat, or -1.</summary>
    public readonly struct MoonSaid
    {
        public MoonSaid(int seat, MoonLine line, int about = MoonGame.None)
        {
            Seat = seat;
            Line = line;
            About = about;
        }

        public int Seat { get; }
        public MoonLine Line { get; }
        public int About { get; }
    }

    /// <summary>
    /// The rules of Full Moon (design doc: Next games), for practice against bots on this device. Real games run on the
    /// room server, which has the same rules in web/src/moon.ts. web/test/moon-cases.json is run against both: change
    /// the two together.
    /// </summary>
    public sealed class MoonGame
    {
        public const int MinPlayers = 5;
        public const int MaxPlayers = 8;

        /// <summary>No choice made, or nobody.</summary>
        public const int None = -1;

        /// <summary>A vote for sending nobody away.</summary>
        public const int Skip = -2;

        private readonly Func<int, int> random;
        private readonly List<int> found = new List<int>();
        private readonly List<MoonSaid> said = new List<MoonSaid>();

        /// <param name="random">Picks a whole number from 0 up to, not including, the given one.</param>
        public MoonGame(IReadOnlyList<MoonRole> roles, Func<int, int> random)
        {
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            int players = roles.Count;
            Roles = new MoonRole[players];
            Alive = new bool[players];
            Picks = new int[players];
            Ready = new bool[players];
            for (int seat = 0; seat < players; seat++)
            {
                Roles[seat] = roles[seat];
                Alive[seat] = true;
                Picks[seat] = None;
            }
        }

        public MoonRole[] Roles { get; }
        public bool[] Alive { get; }

        /// <summary>What each seat chose in this night or vote.</summary>
        public int[] Picks { get; }

        /// <summary>Who wants to vote now.</summary>
        public bool[] Ready { get; }
        public MoonPhase Phase { get; private set; }
        public int Day { get; private set; } = 1;

        /// <summary>Who the guard protected last night, and may not protect again.</summary>
        public int Guarded { get; private set; } = None;

        /// <summary>Who went out this morning or in the last vote.</summary>
        public int Out { get; private set; } = None;

        /// <summary>Wolf when the wolves won, Villager when the village did, Unknown until then.</summary>
        public MoonRole Winner { get; private set; }

        /// <summary>The seats the seer has checked.</summary>
        public IReadOnlyList<int> Found => found;
        public IReadOnlyList<MoonSaid> Said => said;
        public int Players => Roles.Length;

        /// <summary>With 6 and 7 players the wolves would win too often if they attacked in the first night.</summary>
        public bool IsQuietNight => Phase == MoonPhase.Night && Day == 1 && Players is 6 or 7;

        public static List<MoonRole> RolesFor(int players)
        {
            var roles = new List<MoonRole> { MoonRole.Seer, MoonRole.Guard, MoonRole.Wolf };
            if (players >= 6) roles.Add(MoonRole.Wolf);
            while (roles.Count < players) roles.Add(MoonRole.Villager);
            return roles;
        }

        public static List<MoonRole> Deal(int players, Func<int, int> random)
        {
            List<MoonRole> roles = RolesFor(players);
            for (int i = roles.Count - 1; i > 0; i--)
            {
                int other = random(i + 1);
                (roles[i], roles[other]) = (roles[other], roles[i]);
            }
            return roles;
        }

        public bool CanPick(int seat, int target)
        {
            if (!IsLiving(seat)) return false;
            if (Phase == MoonPhase.Vote) return target == Skip || (target != seat && IsLiving(target));
            if (Phase != MoonPhase.Night || !IsLiving(target)) return false;
            return Roles[seat] switch
            {
                MoonRole.Wolf => !IsQuietNight && Roles[target] != MoonRole.Wolf,
                // The answer comes at once, so there is no changing it.
                MoonRole.Seer => target != seat && Picks[seat] == None && !found.Contains(target),
                MoonRole.Guard => target != Guarded,
                _ => false
            };
        }

        /// <summary>Chooses a player at night, or votes. False when the rules do not allow it.</summary>
        public bool Pick(int seat, int target)
        {
            if (!CanPick(seat, target)) return false;
            Picks[seat] = target;
            if (Phase == MoonPhase.Night && Roles[seat] == MoonRole.Seer) found.Add(target);
            return true;
        }

        /// <summary>"I want to vote now."</summary>
        public bool WantVote(int seat)
        {
            if (Phase != MoonPhase.Talk || !IsLiving(seat) || Ready[seat]) return false;
            return Ready[seat] = true;
        }

        /// <summary>Says something with a button. Only the living, and only by day.</summary>
        public bool Say(MoonSaid line)
        {
            if (Phase is not (MoonPhase.Talk or MoonPhase.Vote) || !IsLiving(line.Seat)) return false;
            bool isAlone = line.Line is MoonLine.Seer or MoonLine.Skip;
            if (isAlone ? line.About != None : line.About == line.Seat || line.About < 0 || line.About >= Players) return false;
            said.Add(line);
            return true;
        }

        /// <summary>Ends the phase that is running and starts the next one.</summary>
        public void Next()
        {
            switch (Phase)
            {
                case MoonPhase.Roles:
                    Phase = MoonPhase.Night;
                    break;
                case MoonPhase.Night:
                    EndNight();
                    Phase = MoonPhase.Morning;
                    break;
                case MoonPhase.Morning:
                    Phase = Winner != MoonRole.Unknown ? MoonPhase.Over : MoonPhase.Talk;
                    Array.Clear(Ready, 0, Ready.Length);
                    break;
                case MoonPhase.Talk:
                    Phase = MoonPhase.Vote;
                    break;
                case MoonPhase.Vote:
                    SendOut(MostVotes());
                    Phase = MoonPhase.Verdict;
                    return;
                case MoonPhase.Verdict:
                    Phase = Winner != MoonRole.Unknown ? MoonPhase.Over : MoonPhase.Night;
                    if (Winner == MoonRole.Unknown) Day++;
                    break;
            }
            for (int seat = 0; seat < Players; seat++) Picks[seat] = None;
        }

        public bool IsLiving(int seat) => seat >= 0 && seat < Players && Alive[seat];

        private void EndNight()
        {
            var attacks = new List<int>();
            int guard = None;
            for (int seat = 0; seat < Players; seat++)
            {
                if (!Alive[seat]) continue;
                if (Roles[seat] == MoonRole.Wolf && Picks[seat] >= 0) attacks.Add(Picks[seat]);
                if (Roles[seat] == MoonRole.Guard) guard = Picks[seat];
            }
            int victim = attacks.Count == 0 ? None : attacks.TrueForAll(target => target == attacks[0]) ? attacks[0] : attacks[random(attacks.Count)];
            Guarded = guard;
            SendOut(victim == guard ? None : victim);
        }

        // The player with the most votes. Nobody after a tie, or when Skip has as many.
        private int MostVotes()
        {
            int most = Votes(Skip);
            int chosen = None;
            for (int seat = 0; seat < Players; seat++)
            {
                int votes = Votes(seat);
                if (votes < most || votes == 0) continue;
                chosen = votes > most ? seat : None;
                most = votes;
            }
            return chosen;
        }

        private int Votes(int target) => Array.FindAll(Picks, pick => pick == target).Length;

        private void SendOut(int seat)
        {
            Out = seat;
            if (seat >= 0) Alive[seat] = false;
            int wolves = 0;
            int others = 0;
            for (int other = 0; other < Players; other++)
            {
                if (!Alive[other]) continue;
                if (Roles[other] == MoonRole.Wolf) wolves++;
                else others++;
            }
            Winner = wolves == 0 ? MoonRole.Villager : wolves >= others ? MoonRole.Wolf : MoonRole.Unknown;
        }

        /// <summary>Fills in everything one seat may know, and nothing else. Names and pictures are left alone.</summary>
        public void Show(MoonView view, int you)
        {
            bool isOver = Phase == MoonPhase.Over;
            MoonRole yours = you >= 0 ? Roles[you] : MoonRole.Unknown;
            view.phase = MoonNames.Of(Phase);
            view.day = Day;
            view.you = you;
            view.@out = Phase is MoonPhase.Morning or MoonPhase.Verdict or MoonPhase.Over ? Out : None;
            view.winner = !isOver ? string.Empty : Winner == MoonRole.Wolf ? "wolves" : "village";
            view.guarded = yours == MoonRole.Guard && Phase == MoonPhase.Night ? Guarded : None;
            view.quiet = IsQuietNight;
            for (int seat = 0; seat < Players; seat++)
            {
                MoonSeatView shown = view.players[seat];
                bool isPack = yours == MoonRole.Wolf && Roles[seat] == MoonRole.Wolf;
                shown.alive = Alive[seat];
                shown.role = seat == you || isPack || !Alive[seat] || isOver ? MoonNames.Of(Roles[seat]) : string.Empty;
                shown.pick = seat == you || Phase == MoonPhase.Verdict || (Phase == MoonPhase.Night && isPack && Alive[you]) ? Picks[seat] : None;
                shown.done = Phase == MoonPhase.Vote ? Picks[seat] != None : Phase == MoonPhase.Talk && Ready[seat];
                shown.found = yours == MoonRole.Seer && found.Contains(seat) ? Roles[seat] == MoonRole.Wolf ? "wolf" : "clear" : string.Empty;
            }
        }
    }
}
