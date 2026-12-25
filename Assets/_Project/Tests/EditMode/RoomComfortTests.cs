using System;
using System.Collections.Generic;
using System.Linq;
using BaseGame.Core;
using BaseGame.Data;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.HomeStretch;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BaseGame.Tests
{
    /// <summary>Nobody can get a room stuck: quiet players, people who are not ready, and the invite's QR code.</summary>
    public class RoomComfortTests
    {
        /// <summary>A table where every move comes back at once, and each one is written down.</summary>
        private sealed class Line : IMatchLine
        {
            public BoardMatch Match;
            public readonly List<(bool IsOwn, int Late)> Sent = new List<(bool, int)>();
            public int YourSeat { get; set; }
            public bool Drives { get; set; } = true;

            public void Send(int at, bool isOwn, string move, int late)
            {
                Sent.Add((isOwn, late));
                Match.Arrive(move);
            }

            public void Finish(int moves) { }
        }

        private const float Frame = 0.1f;
        private MatchTiming timing;

        [SetUp]
        public void SetUp() => timing = ScriptableObject.CreateInstance<MatchTiming>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(timing);

        private (HomeStretchMatch Match, Line Line) Start(TurnSpeed speed, bool isOnline = true)
        {
            var match = new HomeStretchMatch(new HomeStretchConfig(), new[] { false, false }, timing, speed, 3);
            var line = new Line { Match = match };
            if (isOnline) match.Connect(line, Array.Empty<string>());
            line.YourSeat = match.Decider;
            return (match, line);
        }

        private static float RunUntilSent(HomeStretchMatch match, Line line, float limit)
        {
            float time = 0f;
            for (; time < limit && line.Sent.Count == 0; time += Frame) match.Tick(Frame);
            return time;
        }

        [Test]
        public void WhenTimeIsOver_TheMoveSaysHowLongTheyWereQuiet()
        {
            (HomeStretchMatch match, Line line) = Start(TurnSpeed.Normal);
            RunUntilSent(match, line, 60f);
            Assert.AreEqual((false, Mathf.RoundToInt(timing.HorseTurn)), line.Sent[0]);
        }

        [Test]
        public void YourOwnMove_IsNeverLate()
        {
            (HomeStretchMatch match, Line line) = Start(TurnSpeed.Normal);
            for (int i = 0; i < 50; i++) match.Tick(Frame);
            Assert.IsTrue(match.Submit(HomeStretchBot.Choose(match.Game, match.Decider)));
            Assert.AreEqual((true, 0), line.Sent[0]);
        }

        [Test]
        public void ABotsMove_IsNeverLate()
        {
            (HomeStretchMatch match, Line line) = Start(TurnSpeed.Normal);
            match.SetBot(match.Decider, true);
            RunUntilSent(match, line, 10f);
            Assert.AreEqual((false, 0), line.Sent[0]);
        }

        [Test]
        public void WithTimersOff_FriendsDoNotWaitForEver_AndTheTimerShowsAtTheEnd()
        {
            (HomeStretchMatch match, Line line) = Start(TurnSpeed.Off);
            for (float time = 0f; time < timing.IdleWait - timing.IdleWarning - 1f; time += Frame) match.Tick(Frame);
            Assert.AreEqual(1f, match.TimeLeft);
            Assert.AreEqual(-1f, match.SecondsLeft);
            Assert.IsFalse(match.HasLimit);
            for (float time = 0f; time < timing.IdleWarning * 0.5f; time += Frame) match.Tick(Frame);
            Assert.That(match.SecondsLeft, Is.InRange(1f, timing.IdleWarning));
            Assert.That(match.TimeLeft, Is.InRange(0.1f, 0.9f));
            Assert.IsEmpty(line.Sent);
            RunUntilSent(match, line, timing.IdleWarning);
            Assert.GreaterOrEqual(line.Sent[0].Late, 150, "Enough for the server to give the seat to a bot at once (idleSeconds in protocol.ts).");
        }

        [Test]
        public void WithTimersOff_AgainstBots_ThereIsAllTheTimeInTheWorld()
        {
            (HomeStretchMatch match, _) = Start(TurnSpeed.Off, false);
            for (float time = 0f; time < timing.IdleWait * 3f; time += Frame) match.Tick(Frame);
            Assert.IsEmpty(match.Game.History);
            Assert.AreEqual(-1f, match.SecondsLeft);
        }

        // ---- Ready ----

        private static RoomPerson Person(string id, bool isReady, bool isHost = false) => new RoomPerson { id = id, name = id.ToUpperInvariant(), avatar = "cat", ready = isReady, host = isHost };

        private static DraftRoom RoomOf(params RoomPerson[] people)
        {
            var room = new DraftRoom();
            room.Open("KTM482", "ann", "fox");
            room.Sync(people, "ann", false);
            return room;
        }

        [Test]
        public void TheHostWaitsForPeopleWhoAreNotReady()
        {
            DraftRoom room = RoomOf(Person("ann", false, true), Person("ben", true), Person("cat", false));
            Assert.AreEqual("Waiting for CAT to be ready", room.WaitingFor());
            Assert.IsTrue(room.You.IsReady, "The host does not have to say so.");
            Assert.IsTrue(room.CanStartWithoutThem);
            room.Sync(new[] { Person("ann", false, true), Person("ben", true), Person("cat", true) }, "ann", false);
            Assert.IsEmpty(room.WaitingFor());
        }

        [Test]
        public void WithoutEnoughReadyPlayers_TheGameCannotStart()
        {
            DraftRoom room = RoomOf(Person("ann", false, true), Person("ben", false));
            Assert.IsFalse(room.CanStartWithoutThem);
            room.AddBot();
            Assert.IsTrue(room.CanStartWithoutThem);
            room.SetGame(BoardGame.FullMoon);
            Assert.IsFalse(room.CanStartWithoutThem, "Full Moon needs five.");
            for (int i = 0; i < 3; i++) room.AddBot();
            Assert.IsTrue(room.CanStartWithoutThem);
        }

        [Test]
        public void PeopleWithoutASeat_KeepNobodyWaiting()
        {
            RoomPerson[] people = Enumerable.Range(0, 5).Select(i => Person(i == 0 ? "ann" : "p" + i, i < 4, i == 0)).ToArray();
            DraftRoom room = RoomOf(people);
            Assert.IsNotEmpty(room.WaitingFor());
            room.SetGame(BoardGame.HomeStretch);
            Assert.AreEqual(-1, room.ById("p4").Seat);
            Assert.IsEmpty(room.WaitingFor());
        }

        // ---- The QR code of the invite ----

        // Read back with another QR reader (jsQR) when it was made.
        private static readonly string[] Known =
        {
            "#######.#..#####...##.#######",
            "#.....#.#.####..#.....#.....#",
            "#.###.#...###...#...#.#.###.#",
            "#.###.#.#..##.##.###..#.###.#",
            "#.###.#..#..#.#.#..##.#.###.#",
            "#.....#..##.##.######.#.....#",
            "#######.#.#.#.#.#.#.#.#######",
            "........#####..#####.........",
            "#.##.###...###.#..###.#..#.##",
            "..##.#...#.#####.###.##.#...#",
            "#..##.#####..#..#...####..##.",
            "#..#.#..#..##...#.##.....#..#",
            "#######.##....##...###.#.##..",
            "#......#####..#.########...##",
            "#.....#...####.##.###.#.#####",
            ".##....#..##..#.#.####.#...#.",
            "#.#..###.#..#.#####....##..#.",
            "...###........#.##........##.",
            "#.#..#####.#.####.....##.##..",
            "..#.##....##.##..##.#.#...#..",
            ".###..#.#.##.##.##..#######..",
            "........#####..##..##...#####",
            "#######.#..#..##.####.#.##.#.",
            "#.....#.#..#.###...##...##...",
            "#.###.#..###.....##.#######.#",
            "#.###.#.##.###....#.....#.##.",
            "#.###.#.#..##.#.#..###......#",
            "#.....#..#.####...####.....#.",
            "#######.##.#.#..#...##.#.#.#."
        };

        [Test]
        public void QrCode_IsTheOneThatAReaderCouldRead()
        {
            QrCode code = QrCode.Make("http://127.0.0.1:8787/r/KTM482");
            var rows = new string[code.Size];
            for (int y = 0; y < code.Size; y++) rows[y] = string.Concat(Enumerable.Range(0, code.Size).Select(x => code[x, y] ? '#' : '.'));
            CollectionAssert.AreEqual(Known, rows);
        }

        [TestCase(1, 21)]
        [TestCase(14, 21)]
        [TestCase(15, 25)]
        [TestCase(26, 25)]
        [TestCase(42, 29)]
        [TestCase(62, 33)]
        [TestCase(84, 37)]
        [TestCase(QrCode.MaxLength, 41)]
        public void QrCode_IsAsSmallAsTheTextAllows(int length, int size) => Assert.AreEqual(size, QrCode.Make(new string('a', length)).Size);

        [Test]
        public void QrCode_RefusesWhatDoesNotFit()
        {
            Assert.Throws<ArgumentException>(() => QrCode.Make(string.Empty));
            Assert.Throws<ArgumentException>(() => QrCode.Make(new string('a', QrCode.MaxLength + 1)));
        }
    }
}
