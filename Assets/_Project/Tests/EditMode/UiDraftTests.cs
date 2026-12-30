using System.Linq;
using BaseGame.Core;
using BaseGame.Gameplay.Draft;
using NUnit.Framework;

namespace BaseGame.Tests
{
    public class UiDraftTests
    {
        private static DraftRoom OpenRoom()
        {
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox");
            return room;
        }

        [Test]
        public void PracticeStartsTheSelectedGameWithPlayableSeats()
        {
            foreach (BoardGame game in DraftRoom.Games)
            {
                DraftRoom room = OpenRoom();
                room.PreparePractice(game);
                Assert.AreEqual(game, room.Game);
                Assert.AreEqual(string.Empty, room.WaitingFor(), game.ToString());
                int bots = game == BoardGame.FullMoon ? room.Deck.Minimum - 1 :
                    game == BoardGame.FiveInARow ? 1 : 3;
                Assert.AreEqual(bots, room.BotCount, game.ToString());
            }
        }

        [Test]
        public void FillMissingSeatsStopsAtTheMinimumAndDoesNotStartTheGame()
        {
            foreach (BoardGame game in DraftRoom.Games)
            {
                var room = OpenRoom();
                room.SetGame(game);
                int needed = game == BoardGame.FullMoon ? room.Deck.Minimum - 1 : 1;
                Assert.AreEqual(needed, room.MissingPlayers);
                room.FillMissingSeats();
                room.FillMissingSeats();
                Assert.AreEqual(needed, room.BotCount);
                Assert.AreEqual(0, room.MissingPlayers);
                Assert.AreEqual(string.Empty, room.WaitingFor());
            }
        }

        // ---- Room codes ----

        [TestCase("abc 234", "ABC234")]
        [TestCase("https://example.org/r/abc-234/?from=chat", "ABC234")]
        [TestCase("http://localhost:8787/?room=KTM482", "KTM482")]
        [TestCase("https://example.org/r/ABC2345", "")]
        [TestCase("https://example.org/other", "")]
        public void RoomInputReadsOnlyTheInviteCode(string input, string expected) =>
            Assert.AreEqual(expected, RoomCode.FromInput(input));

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

        [TestCase("frog")]
        [TestCase("tiger")]
        [TestCase("elephant")]
        public void Room_EveryoneAtAFullTableHasTheirOwnAnimal(string yours)
        {
            var room = new DraftRoom();
            room.Open("KTM482", "Sleepy Turtle", yours);
            room.AddBot();
            room.AddBot();
            room.Sync(new[]
            {
                new RoomPerson { id = "me", name = "Sleepy Turtle", avatar = yours, host = true },
                new RoomPerson { id = "friend", name = "Quiet Turtle", avatar = "turtle" }
            }, "me", false);
            while (room.AddBot()) { }

            Assert.AreEqual(room.MaxSeats, room.Players.Select(player => player.Avatar).Distinct().Count());
            Assert.AreEqual(yours, room.You.Avatar);
            Assert.AreEqual("turtle", room.ById("friend").Avatar, "People keep the animal they picked.");
        }

        [Test]
        public void Room_AloneCannotStartAndBotsFillIt()
        {
            DraftRoom room = OpenRoom();
            Assert.IsNotEmpty(room.WaitingFor());

            while (room.AddBot()) { }

            Assert.AreEqual(8, room.Players.Count);
            Assert.AreEqual(8, room.Players.Select(p => p.Seat).Distinct().Count(), "Every player needs their own seat.");
            Assert.AreEqual(8, room.Players.Select(p => p.Name).Distinct().Count());
            Assert.IsEmpty(room.WaitingFor());
        }

        [Test]
        public void Room_SmallerGameMovesPlayersIntoItsSeats()
        {
            DraftRoom room = OpenRoom();
            while (room.AddBot()) { }
            room.SetGame(BoardGame.HomeStretch);

            Assert.AreEqual(4, room.Players.Count);
            Assert.IsTrue(room.Players.All(p => p.Seat < 4));
            Assert.Contains(room.You, room.Players.ToList());
        }
    }
}
