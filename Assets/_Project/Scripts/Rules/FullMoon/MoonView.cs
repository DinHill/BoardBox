using System;

namespace BaseGame.Rules.FullMoon
{
    public enum MoonRole { Unknown, Villager, Wolf, Seer, Guard, Witch, Hunter, Cupid }

    public enum MoonPhase { Roles, Night, Morning, Talk, Vote, Verdict, Over, Match, Potions, Shot }

    /// <summary>The things a player can say with a button. Wolf and Clear are what a seer found.</summary>
    public enum MoonLine { Suspect, Trust, Seer, Wolf, Clear, Skip }

    /// <summary>
    /// What one player may see of one seat. The names are the room server's (web/src/moon.ts), so its messages can be
    /// read straight into this.
    /// </summary>
    [Serializable]
    public sealed class MoonSeatView
    {
        public string id = string.Empty;
        public string name = string.Empty;
        public string avatar = string.Empty;
        public bool bot;

        /// <summary>The person left, and a bot plays on for them.</summary>
        public bool away;
        public bool alive = true;

        /// <summary>Empty while you may not know it.</summary>
        public string role = string.Empty;

        /// <summary>Your own choice, your pack's choices at night, and everyone's votes once they are counted.</summary>
        public int pick = MoonGame.None;

        /// <summary>Has voted, or wants to vote now.</summary>
        public bool done;

        /// <summary>What the seer learned: "wolf", "clear" or nothing.</summary>
        public string found = string.Empty;

        public MoonRole Role => MoonNames.Read<MoonRole>(role);
    }

    /// <summary>A game of Full Moon as one player may see it, from the room server or from practice on this device.</summary>
    [Serializable]
    public sealed class MoonView
    {
        /// <summary>Different for every game on the room server. Empty in practice.</summary>
        public string game = string.Empty;
        public string phase = string.Empty;
        public int day = 1;

        /// <summary>Your seat, or -1 when you only watch.</summary>
        public int you = MoonGame.None;

        /// <summary>Who went out this morning or in the last vote.</summary>
        public int @out = MoonGame.None;

        /// <summary>"village" or "wolves" once the game is over.</summary>
        public string winner = string.Empty;

        /// <summary>The guard may not protect this seat tonight.</summary>
        public int guarded = MoonGame.None;

        /// <summary>The wolves cannot attack in this night.</summary>
        public bool quiet;
        public int partner = MoonGame.None;
        public int victim = MoonGame.None;
        public bool canHeal, canPoison;
        public int[] lovers = Array.Empty<int>();
        public int[] fallen = Array.Empty<int>();

        /// <summary>Milliseconds until this part of the day ends, when this was sent.</summary>
        public float left;
        public MoonSeatView[] players = Array.Empty<MoonSeatView>();

        public MoonPhase Phase => MoonNames.Read<MoonPhase>(phase);
        public bool IsNight => Phase is MoonPhase.Night or MoonPhase.Potions or MoonPhase.Match;
        public bool IsWatching => you < 0 || you >= players.Length;
        public MoonRole YourRole => IsWatching ? MoonRole.Unknown : players[you].Role;
        public bool IsAlive => !IsWatching && players[you].alive;
        public int YourPick => IsWatching ? MoonGame.None : players[you].pick;

        /// <summary>True when the rules let you choose this seat now. It only uses what you can see.</summary>
        public bool CanPick(int target)
        {
            if (Phase == MoonPhase.Shot) return YourRole == MoonRole.Hunter && !IsAlive && YourPick == MoonGame.None && IsLiving(target);
            if (!IsAlive) return false;
            if (Phase == MoonPhase.Match) return YourRole == MoonRole.Cupid && lovers.Length < 2 && IsLiving(target) && Array.IndexOf(lovers, target) < 0;
            if (Phase == MoonPhase.Potions) return target == MoonGame.Heal ? canHeal : canPoison && IsLiving(target);
            if (Phase == MoonPhase.Vote) return target == MoonGame.Skip || (target != you && target != partner && IsLiving(target));
            if (Phase != MoonPhase.Night || !IsLiving(target)) return false;
            return YourRole switch
            {
                MoonRole.Wolf => !quiet && players[target].Role != MoonRole.Wolf,
                MoonRole.Seer => target != you && YourPick == MoonGame.None && players[target].found.Length == 0,
                MoonRole.Guard => target != guarded,
                _ => false
            };
        }

        public bool IsLiving(int seat) => seat >= 0 && seat < players.Length && players[seat].alive;
    }

    /// <summary>The words the room server uses for roles, phases and lines: the enum names in small letters.</summary>
    public static class MoonNames
    {
        public static string Of<T>(T value) where T : struct, Enum => value.ToString().ToLowerInvariant();

        /// <summary>The first value of the enum for a word nobody knows.</summary>
        public static T Read<T>(string name) where T : struct, Enum => Enum.TryParse(name, true, out T value) ? value : default;
    }
}
