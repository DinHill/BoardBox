using System;
using System.Collections.Generic;
using System.Linq;
using BaseGame.Core;
using BaseGame.Data;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules;
using BaseGame.Rules.BillionStreet;
using BaseGame.Rules.FiveInARow;
using BaseGame.Rules.FullMoon;
using BaseGame.Rules.HomeStretch;
using BaseGame.Rules.LastCard;
using BaseGame.Rules.ShortFuse;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BaseGame.Tests
{
    /// <summary>Games with friends: several devices play one table, with slow messages between them, and stay in step.</summary>
    public class OnlineTableTests
    {
        private const float Frame = 0.1f;
        private const int MostFrames = 60000;

        /// <summary>The room server's part (web/src/table.ts): one order for all moves.</summary>
        private sealed class Server
        {
            private readonly Pcg32 random = new Pcg32(5);
            public readonly RoomTable Table;
            public readonly List<string> Moves = new List<string>();
            public readonly List<Device> Devices = new List<Device>();
            public int Refused;
            public int Frames;

            public Server(ulong seed, params string[] seats)
            {
                Table = new RoomTable
                {
                    id = "t1",
                    build = string.Empty,
                    seed = seed.ToString(),
                    setup = new RoomSetup { seats = seats },
                    driver = seats[0],
                    seats = seats.Select(seat => new TableSeat { id = seat, name = seat, avatar = "fox", bot = seat.StartsWith("bot:") }).ToArray()
                };
            }

            public void Receive(Device from, int at, bool isOwn, string move)
            {
                int seat = int.Parse(move.Split(' ')[1]);
                bool isTheirs = seat >= 0 && Table.seats[seat].id == from.YourId;
                if (isOwn ? !isTheirs : at != Moves.Count)
                {
                    Refused++;
                    return;
                }
                foreach (Device device in Devices) device.Later(new TableMove(Table.id, Moves.Count, move), Frames + 1 + random.Next(4));
                Moves.Add(move);
            }

            public void Drive(string id)
            {
                Table.driver = id;
                foreach (Device device in Devices) device.Table.SetDriver(id);
            }

            /// <summary>The table as somebody gets it who comes in now.</summary>
            public RoomTable Now()
            {
                RoomTable copy = JsonUtility.FromJson<RoomTable>(JsonUtility.ToJson(Table));
                copy.moves = Moves.ToArray();
                return copy;
            }
        }

        /// <summary>One player's device: its connection, its copy of the table and its match.</summary>
        private sealed class Device : IRoomLink
        {
            private readonly Server server;
            private readonly Queue<(int At, TableMove Move)> onTheWay = new Queue<(int, TableMove)>();
            private readonly Queue<(int At, Action Send)> leaving = new Queue<(int, Action)>();
            public OnlineTable Table;
            public BoardMatch Match;
            public bool IsAsleep;

            public Device(Server server, string id, Func<OnlineTable, BoardMatch> make)
            {
                this.server = server;
                YourId = id;
                Table = new OnlineTable(this, server.Now(), () => 0.0);
                Match = make(Table);
                Table.Attach(Match);
                server.Devices.Add(this);
            }

            public string YourId { get; }

            // Messages keep their order on the way.
            public void Later(TableMove move, int frame) => onTheWay.Enqueue((frame, move));

            public void SendMove(string table, int at, bool isOwn, string move, int late) => leaving.Enqueue((server.Frames + 1, () => server.Receive(this, at, isOwn, move)));

            public void Step()
            {
                while (leaving.Count > 0 && leaving.Peek().At <= server.Frames) leaving.Dequeue().Send();
                while (onTheWay.Count > 0 && onTheWay.Peek().At <= server.Frames) Table.Hear(onTheWay.Dequeue().Move);
                if (!IsAsleep) Match.Tick(Frame);
            }

#pragma warning disable CS0067 // The rest of a room, which a match does not use.
            public event Action<RoomMessage> OnMessage;
            public event Action<string, bool> OnSpeakingChanged;
            public event Action OnPeopleChanged;
            public event Action<RoomStatus> OnStatusChanged;
            public event Action<ChatNotice> OnNotice;
            public event Action<RoomEnd> OnEnded;
            public event Action<MoonView> OnMoon;
            public event Action<MoonSaid> OnMoonSaid;
            public event Action OnMoonOff;
            public event Action<RoomSetup> OnSetup;
            public event Action<RoomTable> OnTable;
            public event Action<TableMove> OnTableMove;
            public event Action<string, int, bool> OnTableSeat;
            public event Action<string> OnTableDriver;
            public event Action<bool> OnTableOff;
            public event Action<string, float> OnHostAsked;
#pragma warning restore CS0067
            public RoomStatus Status => RoomStatus.Open;
            public IReadOnlyList<RoomPerson> People => Array.Empty<RoomPerson>();
            public bool IsLocked => false;
            public bool IsListed => false;
            public bool IsSettled => true;
            public void Open(string code, string yourName, string avatar, bool isGrownUp, bool isJoining = false, bool fromList = false) { }
            public void Close() { }
            public void SetGrownUp(bool isGrownUp) { }
            public void SendText(string text, ChatGroup group = ChatGroup.Everyone) { }
            public void SendQuick(int quick, ChatGroup group = ChatGroup.Everyone) { }
            public void SetLocked(bool locked) { }
            public void SetListed(bool listed) { }
            public void Kick(string playerId) { }
            public void MakeHost(string playerId) { }
            public void SetReady(bool isReady) { }
            public void AskHost() { }
            public void SayHere() { }
            public void StartMoon(int bots, int talkSeconds) { }
            public void PickInMoon(int target) { }
            public void WantMoonVote() { }
            public void SayInMoon(MoonLine line, int about) { }
            public void SendSetup(RoomSetup setup) { }
            public void TakeSeat(int seat) { }
            public void StartTable(RoomSetup setup, string build) { }
            public void StopTable() { }
            public void FinishTable(string table, int moves) { }
            public void Tick(float deltaTime) { }
        }

        private static readonly string[] Seats = { "ann", "bot:frog:0", "ben", "bot:duck:2" };
        private MatchTiming timing;

        [SetUp]
        public void SetUp() => timing = ScriptableObject.CreateInstance<MatchTiming>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(timing);

        private static List<bool> Bots(OnlineTable table) => table.Players.Select(player => player.IsBot || player.IsAway).ToList();

        private BoardMatch Make(BoardGame game, OnlineTable table) => game switch
        {
            BoardGame.LastCard => new LastCardMatch(new LastCardConfig { IsRace = true, JumpIn = true, SevenZero = true, DoublePlay = true, Stacking = true }, Bots(table), timing, TurnSpeed.Fast, table.Seed),
            BoardGame.ShortFuse => new ShortFuseMatch(new ShortFuseConfig(), Bots(table), timing, TurnSpeed.Fast, table.Seed),
            BoardGame.HomeStretch => new HomeStretchMatch(new HomeStretchConfig { Horses = 2 }, Bots(table), timing, TurnSpeed.Fast, table.Seed),
            BoardGame.BillionStreet => new BillionStreetMatch(new BillionStreetConfig { RoundCap = 12, TimeCap = 300f }, Bots(table), timing, TurnSpeed.Fast, table.Seed),
            _ => new FiveInARowMatch(new FiveInARowConfig { Level = FiveInARowLevel.Easy }, Bots(table), timing, TurnSpeed.Fast, table.Seed)
        };

        /// <summary>Everything that was done in a game, in order. Two games with the same story are in the same place.</summary>
        private static string StoryOf(BoardMatch match) => match switch
        {
            LastCardMatch m => string.Join(";", m.Game.History) + string.Join(",", m.Game.State.Scores),
            ShortFuseMatch m => string.Join(";", m.Game.History) + string.Join(",", m.Game.State.Deck) + string.Join(",", m.Game.State.Votes),
            HomeStretchMatch m => string.Join(";", m.Game.History) + m.Game.State.Roll,
            BillionStreetMatch m => string.Join(";", m.Game.History) + string.Join(",", m.Game.State.Cash) + string.Join(",", m.Game.State.Owner),
            FiveInARowMatch m => string.Join(";", m.Game.History) + string.Join(",", m.Game.State.Wins) + string.Join(",", m.Game.State.Playing),
            _ => string.Empty
        };

        // A person who plays well, as fast as they like, and taps twice.
        private static void PlayFor(BoardMatch match, int seat, Pcg32 random)
        {
            if (seat < 0 || match.IsOver) return;
            for (int tap = 0; tap < 2; tap++)
            {
                switch (match)
                {
                    case LastCardMatch m:
                        if (m.Game.State.Exposed >= 0) m.Submit(new LastCardMove(seat, seat == m.Game.State.Exposed ? LastCardAction.CallLastCard : LastCardAction.Catch, target: m.Game.State.Exposed));
                        if (!m.Game.IsRoundOver)
                        {
                            PlayingCard same = m.Game.State.Hands[seat].Find(card => card.Equals(m.Game.Top));
                            m.Submit(new LastCardMove(seat, LastCardAction.JumpIn, same));
                            if (m.Decider == seat) m.Submit(LastCardBot.Choose(m.Game, seat));
                        }
                        break;
                    case ShortFuseMatch m:
                        if (m.Game.State.Step == ShortFuseStep.Window) m.Submit(new ShortFuseMove(seat, ShortFuseAction.NoWay));
                        else if (m.Game.IsOut(seat)) m.Submit(new ShortFuseMove(seat, ShortFuseAction.Vote, target: m.Decider));
                        else if (m.Decider == seat) m.Submit(ShortFuseBot.Choose(m.Game, seat, random));
                        break;
                    case HomeStretchMatch m when m.Decider == seat: m.Submit(HomeStretchBot.Choose(m.Game, seat)); break;
                    case BillionStreetMatch m when m.Decider == seat: m.Submit(BillionStreetBot.Choose(m.Game, seat)); break;
                    case FiveInARowMatch m when m.Decider == seat: m.Submit(seat, random.Next(m.Game.State.Board.Squares)); break;
                }
            }
        }

        private static void AssertInStep(Server server)
        {
            // Everything that is still on the way arrives.
            string story = StoryOf(server.Devices[0].Match);
            Assert.IsNotEmpty(story);
            foreach (Device device in server.Devices) Assert.AreEqual(story, StoryOf(device.Match), device.YourId + " has another game.");
        }

        private static void Run(Server server, int frames, Action<Device> play = null)
        {
            for (int i = 0; i < frames && !server.Devices.TrueForAll(device => device.Match.IsOver); i++)
            {
                server.Frames++;
                foreach (Device device in server.Devices)
                {
                    device.Step();
                    if (!device.IsAsleep) play?.Invoke(device);
                }
            }
        }

        private Device Join(Server server, BoardGame game, string id) => new Device(server, id, table => Make(game, table));

        [Test]
        public void HomeStretch_TwoDiceStayInSyncAndReplayForALateJoiner([Values] bool vietnamese)
        {
            var server = new Server(17, Seats);
            Device Connect(string id) => new Device(server, id, table => new HomeStretchMatch(
                new HomeStretchConfig { IsVietnamese = vietnamese, TwoDice = true }, Bots(table), timing, TurnSpeed.Fast, table.Seed));
            Device ann = Connect("ann");
            Connect("ben");
            Connect("cat");
            var random = new Pcg32(17);
            Run(server, MostFrames, device =>
            {
                if (random.Next(20) == 0) PlayFor(device.Match, device.Table.YourSeat, random);
            });
            Assert.IsTrue(server.Devices.TrueForAll(device => device.Match.IsOver));
            AssertInStep(server);
            Assert.IsTrue(((HomeStretchMatch)ann.Match).Game.History.Any(m => m.Action == HomeStretchAction.MoveSecond));
            Assert.AreEqual(StoryOf(ann.Match), StoryOf(Connect("dan").Match));
        }

        [Test]
        public void EveryDevice_PlaysTheSameGameToTheEnd(
            [Values(BoardGame.LastCard, BoardGame.ShortFuse, BoardGame.HomeStretch, BoardGame.BillionStreet, BoardGame.FiveInARow)] BoardGame game, [Values(1UL, 2UL, 3UL)] ulong seed)
        {
            var server = new Server(seed, Seats);
            Join(server, game, "ann");
            Join(server, game, "ben");
            // Somebody who only watches.
            Join(server, game, "cat");
            var random = new Pcg32(seed);
            Run(server, MostFrames, device =>
            {
                if (random.Next(20) == 0) PlayFor(device.Match, device.Table.YourSeat, random);
            });
            Assert.IsTrue(server.Devices.TrueForAll(device => device.Match.IsOver), "It came to an end.");
            AssertInStep(server);
            Assert.GreaterOrEqual(server.Moves.Count, 15);
            // In these two, a player can move while a bot or the clock does.
            if (game is BoardGame.LastCard or BoardGame.ShortFuse) Assert.Greater(server.Refused, 0);
            // A device that comes in at the last moment gets there with the moves alone.
            Assert.AreEqual(StoryOf(server.Devices[0].Match), StoryOf(Join(server, game, "dan").Match));
        }

        [Test]
        public void PeopleWhoTouchNothing_FinishTogether(
            [Values(BoardGame.LastCard, BoardGame.ShortFuse, BoardGame.HomeStretch, BoardGame.BillionStreet, BoardGame.FiveInARow)] BoardGame game)
        {
            var server = new Server(4, Seats);
            Join(server, game, "ann");
            Join(server, game, "ben");
            Run(server, MostFrames);
            Assert.IsTrue(server.Devices.TrueForAll(device => device.Match.IsOver));
            AssertInStep(server);
        }

        [Test]
        public void WhenTheHostsPageSleeps_SomebodyElsesDeviceMovesTheBots(
            [Values(BoardGame.LastCard, BoardGame.ShortFuse, BoardGame.HomeStretch, BoardGame.BillionStreet, BoardGame.FiveInARow)] BoardGame game, [Values] bool isTold)
        {
            var server = new Server(6, Seats);
            Device ann = Join(server, game, "ann");
            Join(server, game, "ben");
            Run(server, 200);
            int before = server.Moves.Count;
            ann.IsAsleep = true;
            // The server notices at once when it can. Otherwise the others step in after a while.
            if (isTold) server.Drive("ben");
            Run(server, 900);
            Assert.Greater(server.Moves.Count, before + 3, "The game goes on.");
            ann.IsAsleep = false;
            if (isTold) server.Drive("ann");
            Run(server, MostFrames);
            Assert.IsTrue(server.Devices.TrueForAll(device => device.Match.IsOver));
            AssertInStep(server);
        }

        [Test]
        public void WhoeverLeaves_IsPlayedByABot_AndGetsTheSeatBack(
            [Values(BoardGame.LastCard, BoardGame.ShortFuse, BoardGame.HomeStretch, BoardGame.BillionStreet, BoardGame.FiveInARow)] BoardGame game)
        {
            var server = new Server(8, Seats);
            Join(server, game, "ann");
            Device ben = Join(server, game, "ben");
            Run(server, 150);
            server.Devices.Remove(ben);
            server.Table.seats[2].away = true;
            server.Devices[0].Table.SetAway("t1", 2, true);
            Assert.IsTrue(server.Devices[0].Match.IsBot(2));
            Run(server, 400);
            server.Table.seats[2].away = false;
            server.Devices[0].Table.SetAway("t1", 2, false);
            Device back = Join(server, game, "ben");
            Assert.AreEqual(2, back.Table.YourSeat);
            Assert.IsFalse(back.Match.IsBot(2));
            Run(server, MostFrames);
            Assert.IsTrue(server.Devices.TrueForAll(device => device.Match.IsOver));
            AssertInStep(server);
        }

        [Test]
        public void YourMove_CountsWhenItComesBack_AndOnlyOnce()
        {
            var server = new Server(1, "ann", "ben");
            Device ann = Join(server, BoardGame.FiveInARow, "ann");
            Device ben = Join(server, BoardGame.FiveInARow, "ben");
            var match = (FiveInARowMatch)ann.Match;
            Device first = match.Decider == 0 ? ann : ben;
            Device second = first == ann ? ben : ann;
            var playing = (FiveInARowMatch)first.Match;
            Assert.IsTrue(playing.Submit(playing.Decider, 40));
            Assert.IsTrue(playing.Submit(playing.Decider, 41), "A second tap while the first is on its way.");
            Assert.AreEqual(0, playing.Game.History.Count);
            Assert.IsFalse(((FiveInARowMatch)second.Match).Submit(1 - playing.Decider, 42), "It is not their turn.");
            Run(server, 10);
            CollectionAssert.AreEqual(new[] { 40 }, playing.Game.History);
            AssertInStep(server);
        }

        [Test]
        public void AMoveThatComesTooLate_DoesNothing()
        {
            var server = new Server(1, "ann", "ben");
            Device ann = Join(server, BoardGame.HomeStretch, "ann");
            Join(server, BoardGame.HomeStretch, "ben");
            var match = (HomeStretchMatch)ann.Match;
            Device decider = server.Devices[match.Decider];
            int seat = match.Decider;
            // The clock was first, and then the roll from the player arrives as well.
            string roll = "0 " + seat + " 0 -1";
            server.Receive(ann, 0, false, server.Moves.Count == 0 ? DecisionOf(match) + roll.Substring(1) : roll);
            server.Receive(decider, 0, true, DecisionOf(match) + roll.Substring(1));
            Assert.AreEqual(2, server.Moves.Count);
            Run(server, 10);
            Assert.AreEqual(1, match.Game.History.Count);
            AssertInStep(server);
        }

        private static long DecisionOf(HomeStretchMatch match) => match.Game.State.RollNumber;

        [TestCase("")]
        [TestCase("x 0 0 0")]
        [TestCase("0")]
        [TestCase("0 9 0 0 0 0 0 0 0")]
        [TestCase("0 -2 11 0 0 0 0 0 0")]
        [TestCase("0 0 11 0 0 0 0 0 0")]
        [TestCase("0 -1 8 0 0 0 0 0 0")]
        [TestCase("0 0 5 0 0 0 99 0 0")]
        [TestCase("0 0 77 -5 -5 -5 0 99 -1")]
        [TestCase("0 0 0 99999999999 0 0 0 0 0")]
        public void NonsenseFromSomebodysDevice_DoesNothing(string move)
        {
            var server = new Server(1, "ann", "ben");
            foreach (BoardGame game in new[] { BoardGame.LastCard, BoardGame.ShortFuse, BoardGame.HomeStretch, BoardGame.BillionStreet, BoardGame.FiveInARow })
            {
                BoardMatch match = Join(server, game, "ann").Match;
                string before = StoryOf(match);
                match.Arrive(move);
                Assert.DoesNotThrow(() => match.Tick(0f));
                Assert.AreEqual(before, StoryOf(match), game.ToString());
            }
        }

        // ---- The room that the host's friends see ----

        private static RoomPerson Person(string id, bool isHost = false) => new RoomPerson { id = id, name = id.ToUpperInvariant(), avatar = "cat", host = isHost };

        private static DraftRoom RoomOf(string you, params RoomPerson[] people)
        {
            var room = new DraftRoom();
            room.Open("KTM482", you, "fox");
            room.Sync(people, you, false);
            return room;
        }

        [Test]
        public void Room_LooksTheSameForTheHostAndAFriend()
        {
            RoomPerson[] people = { Person("ann", true), Person("ben"), Person("cat") };
            DraftRoom host = RoomOf("ann", people);
            DraftRoom friend = RoomOf("ben", people);
            host.SetGame(BoardGame.BillionStreet);
            host.AddBot();
            host.SetChoice(host.Options[0], 1);
            host.SetSwitch(host.Options[2], false);
            friend.Follow(JsonUtility.FromJson<RoomSetup>(JsonUtility.ToJson(host.ToSetup())));

            Assert.AreEqual(BoardGame.BillionStreet, friend.Game);
            Assert.AreEqual(1, friend.Choice(RoomOptions.Match));
            Assert.IsFalse(friend.IsOn(RoomOptions.WinBySide));
            for (int seat = 0; seat < host.MaxSeats; seat++)
            {
                Assert.AreEqual(host.AtSeat(seat).Name, friend.AtSeat(seat).Name);
                Assert.AreEqual(host.AtSeat(seat).Avatar, friend.AtSeat(seat).Avatar);
                Assert.AreEqual(host.AtSeat(seat).IsBot, friend.AtSeat(seat).IsBot);
            }
            Assert.AreSame(friend.You, friend.AtSeat(1));
            Assert.AreEqual(JsonUtility.ToJson(host.ToSetup()), JsonUtility.ToJson(friend.ToSetup()));
        }

        [Test]
        public void Room_SomebodyTheHostHasNotSeatedYet_GetsAFreeSeat()
        {
            DraftRoom friend = RoomOf("ben", Person("ann", true), Person("ben"));
            friend.Follow(new RoomSetup { game = (int)BoardGame.LastCard, options = Array.Empty<int>(), seats = new[] { "bot:frog:0", "ann", "gone" } });
            Assert.AreEqual(2, friend.You.Seat);
        }

        [Test]
        public void Room_NonsenseFromTheHost_ChangesNothingBadly()
        {
            DraftRoom friend = RoomOf("ben", Person("ann", true), Person("ben"));
            friend.Follow(new RoomSetup { game = 42 });
            Assert.AreEqual(BoardGame.LastCard, friend.Game);
            friend.Follow(new RoomSetup { game = 0, options = new[] { 99, 99, 99 }, seats = new[] { "bot:zebra:9", "ben", "ben", "", "", "", "", "", "", "", "" } });
            Assert.AreEqual(1, friend.Choice(RoomOptions.GameLength));
            Assert.AreEqual(3, friend.Players.Count);
        }

        [Test]
        public void Table_KnowsYourSeatAndTheColoursOfTheRoom()
        {
            var server = new Server(1, "ann", "bot:frog:0", "ben");
            server.Table.setup.seats = new[] { "ann", "", "bot:frog:0", "", "ben" };
            Device ben = Join(server, BoardGame.LastCard, "ben");
            Assert.AreEqual(2, ben.Table.YourSeat);
            CollectionAssert.AreEqual(new[] { 0, 2, 4 }, ben.Table.Players.Select(player => player.Seat));
            Assert.AreEqual("Bot Pip", ben.Table.Players[1].Name);
            Assert.IsTrue(ben.Table.Players[2].IsYou);
            Assert.AreEqual(-1, Join(server, BoardGame.LastCard, "zoe").Table.YourSeat);
        }
    }
}
