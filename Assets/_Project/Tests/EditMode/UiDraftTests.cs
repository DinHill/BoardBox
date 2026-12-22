using System.Collections.Generic;
using System.Linq;
using BaseGame.Core;
using BaseGame.Gameplay.Draft;
using NUnit.Framework;

namespace BaseGame.Tests
{
    public class UiDraftTests
    {
        private const float Frame = 0.1f;

        private static DraftRoom OpenRoom(bool withFriends)
        {
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox", withFriends);
            return room;
        }

        private static void Run(DraftRoom room, float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame) room.Tick(Frame);
        }

        // ---- Room codes ----

        [TestCase("abc-234", "ABC234")]
        [TestCase(" a b c 2 3 4 5 6", "ABC234")]
        [TestCase("O0I1L", "")]
        [TestCase(null, "")]
        public void RoomCode_NormalizeKeepsOnlyCodeCharacters(string typed, string expected) =>
            Assert.AreEqual(expected, RoomCode.Normalize(typed));

        [Test]
        public void RoomCode_FormatAddsTheDashToCompleteCodesOnly()
        {
            Assert.AreEqual("ABC-234", RoomCode.Format("ABC234"));
            Assert.AreEqual("ABC", RoomCode.Format("ABC"));
        }

        // ---- The pretend room ----

        [Test]
        public void Room_AloneCannotStartAndBotsFillIt()
        {
            DraftRoom room = OpenRoom(false);
            Assert.IsNotEmpty(room.WaitingFor());

            while (room.AddBot()) { }

            Assert.AreEqual(8, room.Players.Count);
            Assert.AreEqual(8, room.Players.Select(p => p.Seat).Distinct().Count(), "Every player needs their own seat.");
            Assert.AreEqual(8, room.Players.Select(p => p.Name).Distinct().Count());
            Assert.IsEmpty(room.WaitingFor());
        }

        [Test]
        public void Room_FriendsJoinThenGetReady()
        {
            DraftRoom room = OpenRoom(true);
            Run(room, 6f);
            Assert.AreEqual(4, room.Players.Count);
            Assert.IsNotEmpty(room.WaitingFor());
            Run(room, 4f);
            Assert.IsEmpty(room.WaitingFor());
        }

        [Test]
        public void Room_LockedRoomKeepsFriendsOut()
        {
            DraftRoom room = OpenRoom(true);
            room.SetLocked(true);
            Run(room, 10f);
            Assert.AreEqual(1, room.Players.Count);
        }

        [Test]
        public void Room_SmallerGameMovesPlayersIntoItsSeats()
        {
            DraftRoom room = OpenRoom(false);
            while (room.AddBot()) { }
            room.SetGame(BoardGame.HomeStretch);

            Assert.AreEqual(4, room.Players.Count);
            Assert.IsTrue(room.Players.All(p => p.Seat < 4));
            Assert.Contains(room.You, room.Players.ToList());
        }

        // ---- The pretend table ----

        [Test]
        public void Table_DealGivesEveryoneAHandAndYouSomethingToPlay()
        {
            var table = new DraftTable(7, 20f);
            table.Deal(4, 5);
            CollectionAssert.AreEqual(new[] { 7, 7, 7, 7 }, table.Counts);
            Assert.IsTrue(table.IsYourTurn);
            Assert.IsTrue(table.Hand.Any(table.IsPlayable));
        }

        [Test]
        public void Table_CardThatDoesNotMatchStaysInHand()
        {
            var table = new DraftTable(7, 20f);
            table.Deal(4, 5);
            int bad = table.Hand.ToList().FindIndex(card => !table.IsPlayable(card));
            Assert.GreaterOrEqual(bad, 0, "Seed 5 needs a card that does not match.");
            Assert.IsFalse(table.Play(bad));
            Assert.AreEqual(7, table.Hand.Count);
        }

        [Test]
        public void Table_EveryGameEndsWithOneEmptyHand([Values(2, 4, 8)] int players, [Values(1, 2, 3)] int seed)
        {
            var table = new DraftTable(7, 20f);
            var winners = new List<int>();
            table.OnFinished += winners.Add;
            table.Deal(players, seed);

            for (int step = 0; step < 200000 && !table.IsFinished; step++)
            {
                if (table.IsPickingColour) table.PickColour(CardColour.Blue);
                else if (table.IsYourTurn)
                {
                    int playable = table.Hand.ToList().FindIndex(table.IsPlayable);
                    if (playable < 0 || !table.Play(playable)) table.Draw();
                }
                else table.Tick(Frame);
                Assert.AreEqual(table.Hand.Count, table.Counts[0]);
            }

            Assert.AreEqual(1, winners.Count, "The game has to end, once.");
            Assert.AreEqual(0, table.Counts[winners[0]]);
        }

        [Test]
        public void Table_RunningOutOfTimeDrawsForYou()
        {
            var table = new DraftTable(7, 2f);
            table.Deal(3, 1);
            for (int i = 0; i < 25 && table.Turn == 0; i++) table.Tick(Frame);
            Assert.AreEqual(8, table.Hand.Count);
            Assert.AreNotEqual(0, table.Turn);
        }
    }
}
