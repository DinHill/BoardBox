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
    }
}
