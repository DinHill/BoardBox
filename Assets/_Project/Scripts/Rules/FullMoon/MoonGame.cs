using System;
using System.Collections.Generic;

namespace BaseGame.Rules.FullMoon
{
    public readonly struct MoonDeck
    {
        public readonly bool Seer, Guard, Witch, Hunter, Cupid;
        public MoonDeck(bool seer, bool guard, bool witch = false, bool hunter = false, bool cupid = false)
        {
            Seer = seer;
            Guard = guard;
            Witch = witch;
            Hunter = hunter;
            Cupid = cupid;
        }

        public bool TwoWolves(int players) => players >= 6 && Seer;
        public bool StartsWithTalk(int players) => players == 5 && !Seer;
        public bool QuietOpening(int players) => TwoWolves(players) && !(Guard && Witch);

        // One ordinary villager and room for the pack, as on the server.
        public int Minimum => Math.Max(5, 3 + (Seer ? 1 : 0) + (Guard ? 1 : 0) + (Witch ? 1 : 0)
            + (Hunter ? 1 : 0) + (Cupid ? 1 : 0));
    }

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
        public const int Heal = -3;
        private readonly List<int> lovers = new List<int>();
        private readonly List<int> fallen = new List<int>();
        private bool healed, poisoned;
        internal int Victim => victim;
        private int victim = None, shot = None;
        private MoonPhase afterShot;
        private string specialOutcome;
        public string Outcome => specialOutcome ?? (Winner == MoonRole.Unknown ? "" : Winner == MoonRole.Wolf ? "wolves" : "village");
        private bool HasWinner => Winner != MoonRole.Unknown || specialOutcome != null;
        public int Partner(int seat) => lovers.Count == 2 && lovers.Contains(seat) ? lovers[0] == seat ? lovers[1] : lovers[0] : None;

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
            bool Has(MoonRole role) => Array.IndexOf(Roles, role) >= 0;
            Deck = new MoonDeck(Has(MoonRole.Seer), Has(MoonRole.Guard), Has(MoonRole.Witch), Has(MoonRole.Hunter), Has(MoonRole.Cupid));
        }

        public MoonRole[] Roles { get; }
        public MoonDeck Deck { get; }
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

        private MoonPhase Opening => Deck.StartsWithTalk(Players) ? MoonPhase.Talk : MoonPhase.Night;
        public bool IsQuietNight => Phase == MoonPhase.Night && Day == 1 && Deck.QuietOpening(Players);

        public static List<MoonRole> RolesFor(int players, MoonDeck? deck = null)
        {
            MoonDeck selected = deck ?? new MoonDeck(true, true);
            if (players < selected.Minimum || players > MaxPlayers) throw new ArgumentOutOfRangeException(nameof(players));
            var roles = new List<MoonRole>();
            if (selected.Seer) roles.Add(MoonRole.Seer);
            if (selected.Guard) roles.Add(MoonRole.Guard);
            if (selected.Witch) roles.Add(MoonRole.Witch);
            if (selected.Hunter) roles.Add(MoonRole.Hunter);
            if (selected.Cupid) roles.Add(MoonRole.Cupid);
            roles.Add(MoonRole.Wolf);
            if (selected.TwoWolves(players)) roles.Add(MoonRole.Wolf);
            while (roles.Count < players) roles.Add(MoonRole.Villager);
            return roles;
        }

        public static List<MoonRole> Deal(int players, Func<int, int> random, MoonDeck? deck = null)
        {
            List<MoonRole> roles = RolesFor(players, deck);
            for (int i = roles.Count - 1; i > 0; i--)
            {
                int other = random(i + 1);
                (roles[i], roles[other]) = (roles[other], roles[i]);
            }
            return roles;
        }

        public bool CanPick(int seat, int target)
        {
            if (seat < 0 || seat >= Players) return false;
            if (Phase == MoonPhase.Shot) return Roles[seat] == MoonRole.Hunter && !Alive[seat] && shot == None && IsLiving(target);
            if (!IsLiving(seat)) return false;
            if (Phase == MoonPhase.Match) return Roles[seat] == MoonRole.Cupid && lovers.Count < 2 && IsLiving(target) && !lovers.Contains(target);
            if (Phase == MoonPhase.Potions) return Roles[seat] == MoonRole.Witch && (target == Heal
                ? !healed && victim >= 0 : !poisoned && IsLiving(target));
            if (Phase == MoonPhase.Vote) return target == Skip || (target != seat && target != Partner(seat) && IsLiving(target));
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
            if (Phase == MoonPhase.Shot) { shot = target; return true; }
            if (Phase == MoonPhase.Match) lovers.Add(target);
            if (Phase == MoonPhase.Potions)
            {
                if (target == Heal) { healed = true; victim = None; return true; }
                poisoned = true;
            }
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
                    Phase = Deck.Cupid ? MoonPhase.Match : Opening;
                    break;
                case MoonPhase.Match:
                    while (lovers.Count < 2) lovers.Add(RandomLiving(excludeLovers: true));
                    Phase = Opening;
                    break;
                case MoonPhase.Night:
                    EndNight();
                    break;
                case MoonPhase.Potions:
                    Resolve(MoonPhase.Morning, victim, Picks[Array.IndexOf(Roles, MoonRole.Witch)]);
                    break;
                case MoonPhase.Shot:
                    Eliminate(shot >= 0 ? shot : RandomLiving());
                    CheckWinner();
                    Phase = afterShot;
                    if (Phase == MoonPhase.Verdict) return;
                    break;
                case MoonPhase.Morning:
                    Phase = HasWinner ? MoonPhase.Over : MoonPhase.Talk;
                    Array.Clear(Ready, 0, Ready.Length);
                    break;
                case MoonPhase.Talk:
                    Phase = MoonPhase.Vote;
                    break;
                case MoonPhase.Vote:
                    Resolve(MoonPhase.Verdict, MostVotes());
                    return;
                case MoonPhase.Verdict:
                    Phase = HasWinner ? MoonPhase.Over : MoonPhase.Night;
                    if (!HasWinner) Day++;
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
            victim = attacks.Count == 0 ? None : attacks.TrueForAll(target => target == attacks[0]) ? attacks[0] : attacks[random(attacks.Count)];
            Guarded = guard;
            if (victim == guard) victim = None;
            if (IsLiving(Array.IndexOf(Roles, MoonRole.Witch)) && !IsQuietNight) Phase = MoonPhase.Potions;
            else Resolve(MoonPhase.Morning, victim);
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

        private int RandomLiving(bool excludeLovers = false)
        {
            var choices = new List<int>();
            for (int i = 0; i < Players; i++)
                if (Alive[i] && (!excludeLovers || !lovers.Contains(i))) choices.Add(i);
            return choices[random(choices.Count)];
        }

        private void Eliminate(int seat)
        {
            if (!IsLiving(seat)) return;
            Alive[seat] = false;
            fallen.Add(seat);
            Eliminate(Partner(seat));
        }

        private void Resolve(MoonPhase phase, int target, int poison = None)
        {
            fallen.Clear();
            Eliminate(target);
            Eliminate(poison);
            Out = fallen.Count > 0 ? fallen[0] : None;
            Phase = phase;
            if (fallen.Contains(Array.IndexOf(Roles, MoonRole.Hunter)) && Array.Exists(Alive, alive => alive))
            {
                afterShot = phase;
                Phase = MoonPhase.Shot;
                shot = None;
            }
            else CheckWinner();
        }

        private void CheckWinner()
        {
            int wolves = 0;
            int others = 0;
            for (int other = 0; other < Players; other++)
            {
                if (!Alive[other]) continue;
                if (Roles[other] == MoonRole.Wolf) wolves++;
                else others++;
            }
            if (wolves + others == 0) { specialOutcome = "draw"; return; }
            if (lovers.Count == 2 && Alive[lovers[0]] && (Roles[lovers[0]] == MoonRole.Wolf) != (Roles[lovers[1]] == MoonRole.Wolf))
            {
                if (wolves + others == 2) specialOutcome = "lovers";
                return;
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
            view.winner = !isOver ? string.Empty : Outcome;
            view.partner = Phase == MoonPhase.Match ? None : Partner(you);
            view.lovers = isOver || yours == MoonRole.Cupid ? lovers.ToArray() : Array.Empty<int>();
            view.fallen = Phase is MoonPhase.Morning or MoonPhase.Verdict or MoonPhase.Shot ? fallen.ToArray() : Array.Empty<int>();
            bool witch = Phase == MoonPhase.Potions && yours == MoonRole.Witch && IsLiving(you);
            view.victim = witch ? victim : None;
            view.canHeal = witch && !healed && victim >= 0;
            view.canPoison = witch && !poisoned;
            view.guarded = yours == MoonRole.Guard && Phase == MoonPhase.Night ? Guarded : None;
            view.quiet = IsQuietNight;
            for (int seat = 0; seat < Players; seat++)
            {
                MoonSeatView shown = view.players[seat];
                bool isPack = yours == MoonRole.Wolf && Roles[seat] == MoonRole.Wolf;
                shown.alive = Alive[seat];
                shown.role = seat == you || isPack || !Alive[seat] || isOver ? MoonNames.Of(Roles[seat]) : string.Empty;
                shown.pick = Phase == MoonPhase.Shot ? (seat == you && yours == MoonRole.Hunter ? shot : None) : seat == you || Phase == MoonPhase.Verdict || (Phase == MoonPhase.Night && isPack && Alive[you]) ? Picks[seat] : None;
                shown.done = Phase == MoonPhase.Vote ? Picks[seat] != None : Phase == MoonPhase.Talk && Ready[seat];
                shown.found = yours == MoonRole.Seer && found.Contains(seat) ? Roles[seat] == MoonRole.Wolf ? "wolf" : "clear" : string.Empty;
            }
        }
    }
}
