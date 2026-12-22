using System;
using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Data;

namespace BaseGame.Gameplay.Draft
{
    /// <summary>The three games of Board Box.</summary>
    public enum BoardGame { LastCard, HomeStretch, BillionStreet }

    /// <summary>One person or bot in the sample room.</summary>
    public sealed class DraftPlayer
    {
        public string Id;
        public string Name;
        public string Avatar;
        public int Seat;
        public bool IsYou;
        public bool IsBot;
        public bool IsHost;
        public bool IsReady;
        public bool InVoice;
        public bool IsMuted;
        public bool IsMutedForMe;
        public bool IsSpeaking;

        /// <summary>How loud you hear them, from 0 to 1.</summary>
        public float Volume = 1f;
    }

    /// <summary>One room setting: a choice between a few values, or a switch when <see cref="Choices"/> is null.</summary>
    public sealed class DraftOption
    {
        public string Label;
        public string[] Choices;
        public int Selected;
        public bool IsOn;
    }

    /// <summary>The names of the room settings, as players see them.</summary>
    public static class RoomOptions
    {
        public const string GameLength = "Game length";
        public const string TurnSpeed = "Turn speed";
        public const string Stacking = "Stacking";
        public const string Mix = "Mix";
        public const string DoublePlay = "Double play";
        public const string DrawUntilPlay = "Draw until play";
        public const string SevenZero = "7-0";
        public const string JumpIn = "Jump-in";
        public const string NoChallenge = "No challenge";
        public const string RuleSet = "Rule set";
        public const string Horses = "Horses each";
        public const string ExtraAfterCapture = "Extra roll: capture";
        public const string ExtraAfterHome = "Extra roll: home";
        public const string AutoMove = "Move by itself";
        public const string Match = "Match";
        public const string WinBySide = "Win: a whole side";
        public const string WinByGroups = "Win: 3 groups";
        public const string WinByResorts = "Win: 4 resorts";
    }

    /// <summary>
    /// UI DRAFT ONLY: a pretend room held in memory, with friends who join by themselves.
    /// RoomService replaces it when networking starts. Plain C#, so tests can drive it.
    /// </summary>
    public sealed class DraftRoom
    {
        private readonly struct Arrival
        {
            public Arrival(float time, string name, string avatar) { Time = time; Name = name; Avatar = avatar; }
            public readonly float Time;
            public readonly string Name;
            public readonly string Avatar;
        }

        private const float ReadyDelay = 2.5f;

        private static readonly Arrival[] Arrivals =
        {
            new Arrival(1.5f, "Mai", "rabbit"),
            new Arrival(3.5f, "Minh Đức", "panda"),
            new Arrival(5.5f, "Lan", "owl")
        };

        private static readonly string[] BotNames = { "Bot Pip", "Bot Moss", "Bot Tilly", "Bot Oak", "Bot Fern", "Bot Dot", "Bot Rusty" };
        private static readonly string[] BotAvatars = { "frog", "turtle", "duck", "bear", "koala", "penguin", "tiger" };

        private readonly List<DraftPlayer> players = new List<DraftPlayer>();
        private readonly Dictionary<BoardGame, List<DraftOption>> options = new Dictionary<BoardGame, List<DraftOption>>();
        private int nextArrival;
        private int nextId;
        private float clock;
        private bool friendsJoin;

        /// <summary>Raised after any change to players, seats, game or options.</summary>
        public event Action OnChanged;

        /// <summary>Raised with a short line to show and to add to the chat ("Mai joined").</summary>
        public event Action<string> OnNotice;

        public string Code { get; private set; } = "KTM482";
        public BoardGame Game { get; private set; }
        public bool IsLocked { get; private set; }
        public IReadOnlyList<DraftPlayer> Players => players;
        public DraftPlayer You { get; private set; }
        public IReadOnlyList<DraftOption> Options => options[Game];

        /// <summary>Seats the chosen game can use.</summary>
        public int MaxSeats => SeatsFor(Game);

        public DraftRoom()
        {
            options[BoardGame.LastCard] = new List<DraftOption>
            {
                new DraftOption { Label = RoomOptions.GameLength, Choices = new[] { "One round", "Points race" } },
                SpeedOption(),
                new DraftOption { Label = RoomOptions.Stacking, IsOn = true },
                new DraftOption { Label = RoomOptions.Mix },
                new DraftOption { Label = RoomOptions.DoublePlay },
                new DraftOption { Label = RoomOptions.DrawUntilPlay },
                new DraftOption { Label = RoomOptions.SevenZero },
                new DraftOption { Label = RoomOptions.JumpIn },
                new DraftOption { Label = RoomOptions.NoChallenge }
            };
            options[BoardGame.HomeStretch] = new List<DraftOption>
            {
                new DraftOption { Label = RoomOptions.RuleSet, Choices = new[] { "International", "Vietnamese" } },
                SpeedOption(),
                new DraftOption { Label = RoomOptions.Horses, Choices = new[] { "4", "2" } },
                new DraftOption { Label = RoomOptions.AutoMove, IsOn = true },
                new DraftOption { Label = RoomOptions.ExtraAfterCapture },
                new DraftOption { Label = RoomOptions.ExtraAfterHome }
            };
            options[BoardGame.BillionStreet] = new List<DraftOption>
            {
                new DraftOption { Label = RoomOptions.Match, Choices = new[] { "Quick", "Classic" } },
                SpeedOption(),
                new DraftOption { Label = RoomOptions.WinBySide, IsOn = true },
                new DraftOption { Label = RoomOptions.WinByGroups, IsOn = true },
                new DraftOption { Label = RoomOptions.WinByResorts, IsOn = true }
            };
        }

        public static int SeatsFor(BoardGame game) => game == BoardGame.LastCard ? 8 : 4;

        /// <summary>Starts a fresh room with only you in it. Friends then join by themselves if asked to.</summary>
        public void Open(string code, string yourName, string yourAvatar, bool withFriends)
        {
            Code = code;
            Game = BoardGame.LastCard;
            IsLocked = false;
            players.Clear();
            nextArrival = 0;
            clock = 0f;
            friendsJoin = withFriends;
            You = Add(yourName, yourAvatar);
            You.IsYou = true;
            You.IsHost = true;
            OnChanged?.Invoke();
        }

        public void Tick(float deltaTime)
        {
            if (!friendsJoin || You == null) return;
            clock += deltaTime;

            while (nextArrival < Arrivals.Length && clock >= Arrivals[nextArrival].Time)
            {
                Arrival arrival = Arrivals[nextArrival++];
                if (IsLocked || FreeSeat() < 0) continue;
                DraftPlayer friend = Add(arrival.Name, arrival.Avatar);
                friend.InVoice = nextArrival != 2;
                OnNotice?.Invoke(friend.Name + " joined");
                OnChanged?.Invoke();
            }

            if (nextArrival == 0) return;
            bool changed = false;
            foreach (DraftPlayer player in players)
            {
                if (player.IsYou || player.IsReady || clock < ArrivalTime(player.Name) + ReadyDelay) continue;
                player.IsReady = true;
                changed = true;
            }
            if (changed) OnChanged?.Invoke();
        }

        /// <summary>Fills one seat with a bot. False when the table is full.</summary>
        public bool AddBot(int seat = -1)
        {
            if (seat < 0) seat = FreeSeat();
            if (seat < 0 || seat >= MaxSeats || AtSeat(seat) != null) return false;
            int index = players.FindAll(p => p.IsBot).Count % BotNames.Length;
            while (players.Exists(p => p.Name == BotNames[index])) index = (index + 1) % BotNames.Length;
            DraftPlayer bot = Add(BotNames[index], BotAvatars[index], seat);
            bot.IsBot = true;
            bot.IsReady = true;
            OnChanged?.Invoke();
            return true;
        }

        public void Remove(DraftPlayer player)
        {
            if (player == null || player.IsYou || !players.Remove(player)) return;
            OnNotice?.Invoke(player.Name + (player.IsBot ? " was removed" : " was kicked"));
            OnChanged?.Invoke();
        }

        /// <summary>Changes the game. Bots without a seat leave, and people without one watch, newest first.</summary>
        public void SetGame(BoardGame game)
        {
            if (game == Game) return;
            Game = game;
            for (int i = players.Count - 1; i >= 0; i--)
            {
                DraftPlayer player = players[i];
                if (player.Seat < MaxSeats) continue;
                int free = FreeSeat();
                if (free >= 0) player.Seat = free;
                else if (player.IsBot) players.RemoveAt(i);
                else player.Seat = -1;
            }
            OnChanged?.Invoke();
        }

        public void SetChoice(DraftOption option, int index)
        {
            if (option?.Choices == null || index < 0 || index >= option.Choices.Length || option.Selected == index) return;
            option.Selected = index;
            OnNotice?.Invoke("Host set " + option.Label + " to " + option.Choices[index]);
            // A full Vietnamese game with four players takes over 90 minutes. The host can set it back.
            if (option.Label == RoomOptions.RuleSet && index == 1 && players.Count == SeatsFor(BoardGame.HomeStretch))
                SetChoice(options[BoardGame.HomeStretch].Find(other => other.Label == RoomOptions.Horses), 1);
        }

        public void SetSwitch(DraftOption option, bool on)
        {
            if (option == null || option.Choices != null || option.IsOn == on) return;
            option.IsOn = on;
            OnNotice?.Invoke("Host turned " + (on ? "on " : "off ") + option.Label);
        }

        /// <summary>True when a switch of the chosen game is on.</summary>
        public bool IsOn(string label) => options[Game].Find(option => option.Label == label)?.IsOn ?? false;

        /// <summary>The number of the choice picked for a setting of the chosen game.</summary>
        public int Choice(string label) => options[Game].Find(option => option.Label == label)?.Selected ?? 0;

        /// <summary>The turn speed the host picked.</summary>
        public TurnSpeed Speed => (TurnSpeed)Choice(RoomOptions.TurnSpeed);

        public void SetLocked(bool locked)
        {
            if (IsLocked == locked) return;
            IsLocked = locked;
            OnNotice?.Invoke(locked ? "The room is locked" : "The room is open");
            OnChanged?.Invoke();
        }

        /// <summary>Shows you as in voice or not. <see cref="IVoiceService"/> does the real joining.</summary>
        public void SetYourVoice(bool inVoice, bool muted)
        {
            if (You == null) return;
            You.InVoice = inVoice;
            You.IsMuted = muted;
            if (!inVoice || muted) You.IsSpeaking = false;
            OnChanged?.Invoke();
        }

        /// <summary>
        /// Brings the real people in line with what the room server says. Bots stay. Someone without a free seat
        /// has seat -1 and only watches. Seats and bots are not shared between players until the networking step.
        /// </summary>
        public void Sync(IReadOnlyList<RoomPerson> people, string yourId, bool isLocked)
        {
            if (You == null || people.Count == 0) return;
            You.Id = yourId;
            IsLocked = isLocked;
            players.RemoveAll(p => !p.IsYou && !p.IsBot && !Contains(people, p.Id));
            foreach (RoomPerson person in people)
            {
                DraftPlayer player = ById(person.id);
                if (player == null)
                {
                    player = Add(person.name, person.avatar);
                    player.Id = person.id;
                }
                else if (player.Seat < 0) player.Seat = FreeSeat();
                player.Name = person.name;
                player.Avatar = person.avatar;
                player.IsHost = person.host;
                player.IsReady = !player.IsYou;
                player.InVoice = person.voice;
                player.IsMuted = person.muted;
            }
            OnChanged?.Invoke();
        }

        public void SetSpeaking(string id, bool speaking)
        {
            DraftPlayer player = ById(id);
            if (player != null) player.IsSpeaking = speaking;
        }

        public void SetMutedForMe(DraftPlayer player, bool muted)
        {
            if (player == null || player.IsYou) return;
            player.IsMutedForMe = muted;
            OnChanged?.Invoke();
        }

        public DraftPlayer AtSeat(int seat) => players.Find(p => p.Seat == seat);

        public DraftPlayer ById(string id) => players.Find(p => p.Id == id);

        /// <summary>Empty when the game can start, otherwise what it is waiting for.</summary>
        public string WaitingFor()
        {
            if (players.Count < 2) return "Waiting for 2 players";
            int notReady = players.FindAll(p => !p.IsYou && !p.IsReady).Count;
            return notReady == 0 ? string.Empty : "Waiting for " + notReady + " to be ready";
        }

        private static DraftOption SpeedOption() =>
            new DraftOption { Label = RoomOptions.TurnSpeed, Choices = new[] { "Relaxed", "Normal", "Fast", "Off" }, Selected = 1 };

        private static bool Contains(IReadOnlyList<RoomPerson> people, string id)
        {
            foreach (RoomPerson person in people)
            {
                if (person.id == id) return true;
            }
            return false;
        }

        private static float ArrivalTime(string name)
        {
            foreach (Arrival arrival in Arrivals)
            {
                if (arrival.Name == name) return arrival.Time;
            }
            return 0f;
        }

        private int FreeSeat()
        {
            for (int seat = 0; seat < MaxSeats; seat++)
            {
                if (AtSeat(seat) == null) return seat;
            }
            return -1;
        }

        private DraftPlayer Add(string name, string avatar, int seat = -1)
        {
            var player = new DraftPlayer { Id = "p" + nextId++, Name = name, Avatar = avatar, Seat = seat >= 0 ? seat : FreeSeat() };
            players.Add(player);
            return player;
        }
    }
}
