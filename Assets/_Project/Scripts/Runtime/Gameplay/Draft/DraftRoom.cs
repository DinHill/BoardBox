using System;
using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Data;
using BaseGame.Rules.FullMoon;

namespace BaseGame.Gameplay.Draft
{
    /// <summary>The games of Board Box.</summary>
    public enum BoardGame { LastCard, HomeStretch, BillionStreet, FiveInARow, ShortFuse, FullMoon }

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

        /// <summary>Left a running game. A bot plays on until they come back.</summary>
        public bool IsAway;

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
        public const string Dice = "Dice";
        public const string AutoMove = "Move by itself";
        public const string Match = "Match";
        public const string WinBySide = "Win: a whole side";
        public const string WinByGroups = "Win: 3 groups";
        public const string WinByResorts = "Win: 4 resorts";
        public const string Trading = "Trading (Classic)";
        public const string Auctions = "Auctions";
        public const string Buyouts = "Buyouts";
        public const string WinsNeeded = "Games to win";
        public const string BotLevel = "Bots";
        public const string BlockedEnds = "Blocked at both ends";
        public const string Swap2 = "Swap2 opening";
        public const string Ghosts = "Ghosts send cards";
        public const string Seer = "Seer";
        public const string Guard = "Guard";
        public const string Witch = "Witch";
        public const string Hunter = "Hunter";
        public const string Cupid = "Cupid";
        public const string TalkTime = "Talk time";

        /// <summary>The choices of <see cref="TalkTime"/>. The room server knows the same ones.</summary>
        public static readonly int[] TalkSeconds = { 60, 90, 120 };
    }

    /// <summary>
    /// The room as this device shows it: the people the room server knows, the bots, and what the host picked. With
    /// friends, the host's room is the real one, and it reaches everyone else through <see cref="ToSetup"/> and
    /// <see cref="Follow"/>. Plain C#, so tests can drive it.
    /// </summary>
    public sealed class DraftRoom
    {
        private static readonly string[] BotNames = { "Bot Pip", "Bot Moss", "Bot Tilly", "Bot Oak", "Bot Fern", "Bot Dot", "Bot Rusty" };
        private static readonly string[] BotAvatars = { "frog", "turtle", "duck", "bear", "koala", "penguin", "tiger" };

        // For bots whose own animal is taken by a person at the table.
        private static readonly string[] SpareAvatars = { "frog", "turtle", "duck", "bear", "koala", "penguin", "tiger", "fox", "cat", "dog", "owl", "rabbit", "panda" };

        /// <summary>The games people can pick, in the order they are shown.</summary>
        public static readonly BoardGame[] Games = { BoardGame.LastCard, BoardGame.HomeStretch, BoardGame.BillionStreet, BoardGame.FiveInARow, BoardGame.ShortFuse, BoardGame.FullMoon };

        private readonly List<DraftPlayer> players = new List<DraftPlayer>();
        private readonly Dictionary<BoardGame, List<DraftOption>> options = new Dictionary<BoardGame, List<DraftOption>>();
        private int nextId;
        private bool raceSizePicked;
        private bool quickByDefault;

        private const string BotMark = "bot:";

        /// <summary>Goes up with every change that friends have to see.</summary>
        public int Revision { get; private set; }

        /// <summary>Raised after any change to players, seats, game or options.</summary>
        public event Action OnChanged;

        /// <summary>Raised with a short line to show and to add to the chat ("Mai joined").</summary>
        public event Action<string> OnNotice;

        public string Code { get; private set; } = "KTM482";

        // Keep a local practice match and its bots intact if creation needs another code.
        public void ReplaceCode(string code) => Code = code;
        public BoardGame Game { get; private set; }
        public bool IsLocked { get; private set; }
        public IReadOnlyList<DraftPlayer> Players => players;
        public DraftPlayer You { get; private set; }
        public int BotCount
        {
            get
            {
                int count = 0;
                foreach (DraftPlayer player in players) if (player.IsBot) count++;
                return count;
            }
        }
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
                new DraftOption { Label = RoomOptions.ExtraAfterHome },
                new DraftOption { Label = RoomOptions.Dice, Choices = new[] { "1 die", "2 dice" } }
            };
            options[BoardGame.BillionStreet] = new List<DraftOption>
            {
                new DraftOption { Label = RoomOptions.Match, Choices = new[] { "Quick", "Classic" } },
                SpeedOption(),
                new DraftOption { Label = RoomOptions.WinBySide, IsOn = true },
                new DraftOption { Label = RoomOptions.WinByGroups, IsOn = true },
                new DraftOption { Label = RoomOptions.WinByResorts, IsOn = true },
                new DraftOption { Label = RoomOptions.Trading },
                new DraftOption { Label = RoomOptions.Auctions },
                new DraftOption { Label = RoomOptions.Buyouts, IsOn = true }
            };
            options[BoardGame.FiveInARow] = new List<DraftOption>
            {
                new DraftOption { Label = RoomOptions.BotLevel, Choices = new[] { "Easy", "Normal", "Hard" }, Selected = 1 },
                SpeedOption(),
                new DraftOption { Label = RoomOptions.WinsNeeded, Choices = new[] { "1", "2", "3" }, Selected = 1 },
                new DraftOption { Label = RoomOptions.BlockedEnds, IsOn = true },
                new DraftOption { Label = RoomOptions.Swap2, IsOn = false }
            };
            options[BoardGame.ShortFuse] = new List<DraftOption> { SpeedOption(), new DraftOption { Label = RoomOptions.Ghosts, IsOn = true } };
            // Keep talk time first for older rooms. The server reads these switches in order.
            options[BoardGame.FullMoon] = new List<DraftOption>
            {
                new DraftOption { Label = RoomOptions.TalkTime, Choices = Array.ConvertAll(RoomOptions.TalkSeconds, seconds => seconds + " s"), Selected = 1 },
                new DraftOption { Label = RoomOptions.Seer, IsOn = true },
                new DraftOption { Label = RoomOptions.Guard, IsOn = true },
                new DraftOption { Label = RoomOptions.Witch },
                new DraftOption { Label = RoomOptions.Hunter },
                new DraftOption { Label = RoomOptions.Cupid }
            };
        }

        public static int SeatsFor(BoardGame game) => game switch
        {
            BoardGame.HomeStretch or BoardGame.BillionStreet => 4,
            BoardGame.ShortFuse => 6,
            _ => 8
        };

        /// <summary>Starts a fresh room with only you in it.</summary>
        public void Open(string code, string yourName, string yourAvatar)
        {
            Code = code;
            Game = BoardGame.LastCard;
            if (quickByDefault && !raceSizePicked)
                options[BoardGame.HomeStretch].Find(option => option.Label == RoomOptions.Horses).Selected = 0;
            raceSizePicked = false;
            quickByDefault = false;
            IsLocked = false;
            players.Clear();
            You = Add(yourName, yourAvatar);
            You.IsYou = true;
            You.IsHost = true;
            Changed();
        }

        /// <summary>Set up a freshly opened room without queuing bots as spectators.</summary>
        public void PreparePractice(BoardGame game)
        {
            SetGame(game);
            int seats = game switch
            {
                BoardGame.FiveInARow => 2,
                BoardGame.FullMoon => Deck.Minimum,
                _ => 4
            };
            for (int i = players.Count; i < seats; i++) AddBot();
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
            GiveBotsTheirOwnAvatar();
            KeepRaceShort();
            Changed();
            return true;
        }

        public bool MoveTo(int seat)
        {
            if (You == null || seat < 0 || seat >= MaxSeats || AtSeat(seat) != null) return false;
            You.Seat = seat;
            Changed();
            return true;
        }

        public void Remove(DraftPlayer player)
        {
            if (player == null || player.IsYou || !players.Remove(player)) return;
            FillVacancies();
            KeepRaceShort();
            OnNotice?.Invoke(player.Name + (player.IsBot ? " was removed" : " was kicked"));
            Changed();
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
            FillVacancies();
            KeepRaceShort();
            Changed();
        }

        private void FillVacancies()
        {
            foreach (var player in players)
                if (player.Seat < 0) player.Seat = FreeSeat();
        }

        /// <summary>What you picked, for everyone else in the room.</summary>
        public RoomSetup ToSetup()
        {
            var seats = new string[MaxSeats];
            for (int seat = 0; seat < seats.Length; seat++)
            {
                DraftPlayer player = AtSeat(seat);
                seats[seat] = player == null ? string.Empty
                    : player.IsBot ? BotMark + player.Avatar + ":" + Math.Max(0, Array.IndexOf(BotNames, player.Name)) : player.Id;
            }
            return new RoomSetup
            {
                game = (int)Game,
                options = options[Game].ConvertAll(option => option.Choices != null ? option.Selected : option.IsOn ? 1 : 0).ToArray(),
                seats = seats
            };
        }

        /// <summary>The name of a bot in <see cref="RoomSetup.seats"/>.</summary>
        public static string BotNameOf(string bot) =>
            int.TryParse(bot.Substring(bot.LastIndexOf(':') + 1), out int number) && number >= 0 && number < BotNames.Length ? BotNames[number] : BotNames[0];

        /// <summary>Shows what the host picked. People without a seat in it get the free ones, like on the host's device.</summary>
        public void Follow(RoomSetup setup)
        {
            if (You == null || setup == null || !Enum.IsDefined(typeof(BoardGame), setup.game)) return;
            Game = (BoardGame)setup.game;
            List<DraftOption> picked = options[Game];
            if (Game == BoardGame.HomeStretch && setup.options.Length < picked.Count)
                picked.Find(option => option.Label == RoomOptions.Dice).Selected = 0;
            if (Game == BoardGame.FullMoon)
                for (int i = Math.Max(1, setup.options.Length); i < picked.Count; i++) picked[i].IsOn = i <= 2;
            if (Game == BoardGame.FiveInARow && setup.options.Length < picked.Count)
                picked.Find(option => option.Label == RoomOptions.Swap2).IsOn = false;
            if (Game == BoardGame.BillionStreet && setup.options.Length == 5)
            {
                // Before the extra switches, Classic implied trading.
                picked[5].IsOn = setup.options[0] == 1;
                picked[6].IsOn = false;
                picked[7].IsOn = true;
            }
            for (int i = 0; i < picked.Count && i < setup.options.Length; i++)
            {
                if (picked[i].Choices == null) picked[i].IsOn = setup.options[i] != 0;
                else picked[i].Selected = Math.Max(0, Math.Min(setup.options[i], picked[i].Choices.Length - 1));
            }
            players.RemoveAll(player => player.IsBot);
            foreach (DraftPlayer player in players) player.Seat = -1;
            for (int seat = 0; seat < setup.seats.Length && seat < MaxSeats; seat++)
            {
                string taken = setup.seats[seat];
                if (taken.StartsWith(BotMark, StringComparison.Ordinal))
                {
                    DraftPlayer bot = Add(BotNameOf(taken), taken.Split(':')[1], seat);
                    bot.IsBot = bot.IsReady = true;
                }
                else if (taken.Length > 0 && ById(taken) is DraftPlayer person) person.Seat = seat;
            }
            foreach (DraftPlayer player in players)
            {
                if (player.Seat < 0) player.Seat = FreeSeat();
            }
            Changed();
        }

        private void Changed()
        {
            Revision++;
            OnChanged?.Invoke();
        }

        public void SetChoice(DraftOption option, int index)
        {
            if (option?.Choices == null || index < 0 || index >= option.Choices.Length || option.Selected == index) return;
            if (option.Label == RoomOptions.Horses) raceSizePicked = true;
            option.Selected = index;
            Revision++;
            OnNotice?.Invoke("Host set " + option.Label + " to " + option.Choices[index]);
            if (option.Label == RoomOptions.RuleSet) KeepRaceShort();
            if (Game == BoardGame.BillionStreet && option.Label == RoomOptions.Match)
                SetSwitch(options[Game].Find(item => item.Label == RoomOptions.Trading), index == 1);
        }

        // Only the host selects defaults. A manual choice survives ready, voice and roster updates.
        private void KeepRaceShort()
        {
            if (Game != BoardGame.HomeStretch || !You.IsHost || raceSizePicked) return;
            bool quick = Choice(RoomOptions.RuleSet) == 1 && players.FindAll(p => p.Seat >= 0).Count >= 3;
            if (quick == quickByDefault) return;
            quickByDefault = quick;
            options[Game].Find(option => option.Label == RoomOptions.Horses).Selected = quick ? 1 : 0;
            Revision++;
        }

        public void SetSwitch(DraftOption option, bool on)
        {
            if (option == null || option.Choices != null || option.IsOn == on) return;
            option.IsOn = on;
            // The Full Moon deck also determines whether Start is available.
            if (Game == BoardGame.FullMoon) Changed();
            else Revision++;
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
        /// has seat -1 and only watches.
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
                player.IsReady = person.ready || person.host;
                player.InVoice = person.voice;
                player.IsMuted = person.muted;
            }
            GiveBotsTheirOwnAvatar();
            KeepRaceShort();
            Changed();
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
            if (Game == BoardGame.FullMoon && players.FindAll(p => p.Seat >= 0).Count < FewestPlayers)
                return "This deck needs " + FewestPlayers + " players";
            if (players.Count < FewestPlayers) return "Waiting for " + FewestPlayers + " players";
            List<DraftPlayer> notReady = NotReady;
            return notReady.Count == 0 ? string.Empty : "Waiting for " + (notReady.Count == 1 ? notReady[0].Name : notReady.Count.ToString()) + " to be ready";
        }

        /// <summary>The people with a seat who have not said that the game may start.</summary>
        public List<DraftPlayer> NotReady => players.FindAll(p => !p.IsYou && !p.IsReady && p.Seat >= 0);

        /// <summary>True when there are enough players even without the ones who are not ready. They would watch.</summary>
        public bool CanStartWithoutThem => (Game == BoardGame.FullMoon ? players.FindAll(p => p.Seat >= 0).Count : players.Count)
            - NotReady.Count >= FewestPlayers;

        public MoonDeck Deck => new MoonDeck(IsOn(RoomOptions.Seer), IsOn(RoomOptions.Guard),
            IsOn(RoomOptions.Witch), IsOn(RoomOptions.Hunter), IsOn(RoomOptions.Cupid));

        private int FewestPlayers => Game == BoardGame.FullMoon ? Deck.Minimum : 2;

        public int MissingPlayers
        {
            get
            {
                int missing = FewestPlayers;
                foreach (DraftPlayer player in players) if (player.Seat >= 0) missing--;
                return Math.Max(0, missing);
            }
        }

        public void FillMissingSeats()
        {
            int needed = MissingPlayers;
            for (int i = 0; i < needed; i++) AddBot();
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

        /// <summary>Two of the same animal at one table are hard to tell apart, so a bot gives way.</summary>
        private void GiveBotsTheirOwnAvatar()
        {
            foreach (DraftPlayer bot in players)
            {
                if (!bot.IsBot || !players.Exists(p => p != bot && p.Avatar == bot.Avatar)) continue;
                string spare = Array.Find(SpareAvatars, avatar => !players.Exists(p => p.Avatar == avatar));
                if (spare != null) bot.Avatar = spare;
            }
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
