using System;
using System.Collections.Generic;
using System.Linq;
using BaseGame.Core;
using BaseGame.Core.Online;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using BaseGame.UI;
using BaseGame.Rules.FullMoon;
using NUnit.Framework;

namespace BaseGame.Tests
{
    public class RoomLinkTests
    {
        /// <summary>A connection that says only what a test tells it to.</summary>
        private sealed class ScriptedTransport : IRoomTransport
        {
            private readonly Queue<string> inbox = new Queue<string>();
            private Func<string> makeHello;

            public List<string> Sent { get; } = new List<string>();
            public bool IsOpen { get; private set; }
            public string Hello => makeHello();

            public void Open(string server, string code, Func<string> hello)
            {
                makeHello = hello;
                IsOpen = true;
            }

            public void Send(string json) => Sent.Add(json);
            public void Close() => IsOpen = false;
            public bool TryRead(out string json) => inbox.TryDequeue(out json);
            public void Arrive(string json) => inbox.Enqueue(json.Replace('\'', '"'));
        }

        private const string Welcome = "{'t':'welcome','id':'me','secret':'s1','people':[{'id':'an','name':'An','avatar':'cat','host':true,'voice':true,'muted':false},"
            + "{'id':'me','name':'Lucky Fox','avatar':'fox','host':false,'voice':false,'muted':false}],'locked':false,'voice':true}";

        private ScriptedTransport transport;
        private RoomLink link;
        private List<RoomMessage> lines;

        [SetUp]
        public void SetUp()
        {
            transport = new ScriptedTransport();
            link = new RoomLink(transport, "http://localhost");
            lines = new List<RoomMessage>();
            link.OnMessage += lines.Add;
            link.Open("KTM482", "Lucky Fox", "fox", true);
        }

        private void Arrive(params string[] messages)
        {
            foreach (string message in messages) transport.Arrive(message);
            link.Tick(0f);
        }

        private void Enter() => Arrive("{'t':'status','state':'open','reason':0}", Welcome);

        [Test]
        public void Link_ReadsATableAndItsMoves()
        {
            RoomTable table = null;
            RoomSetup setup = null;
            var moves = new List<TableMove>();
            var news = new List<string>();
            link.OnTable += seen => table = seen;
            link.OnSetup += seen => setup = seen;
            link.OnTableMove += moves.Add;
            link.OnTableSeat += (id, seat, isAway) => news.Add(id + " " + seat + " " + isAway);
            link.OnTableDriver += news.Add;
            link.OnTableOff += isStopped => news.Add("off " + isStopped);
            Enter();
            Assert.IsFalse(link.IsSettled);
            Arrive("{'t':'setup','setup':{'game':3,'options':[1,2],'seats':['me','','bot:frog:0']}}",
                "{'t':'table','waited':500,'table':{'id':'t1','build':'b','seed':'18446744073709551615','setup':{'game':3,'options':[1],'seats':['me','bot:frog:0']},"
                + "'driver':'me','age':1500,'moves':['0 0 5'],'seats':[{'id':'me','name':'Lucky Fox','avatar':'fox','bot':false,'away':false},{'id':'bot:frog:0','name':'','avatar':'frog','bot':true,'away':false}]}}",
                "{'t':'table-play','id':'t1','at':1,'move':'1 1 6'}", "{'t':'table-seat','id':'t1','seat':1,'away':true}", "{'t':'table-driver','driver':'an'}", "{'t':'table-off','stopped':true}");
            Assert.IsTrue(link.IsSettled);
            CollectionAssert.AreEqual(new[] { "me", "", "bot:frog:0" }, setup.seats);
            Assert.AreEqual(2000f, table.age);
            CollectionAssert.AreEqual(new[] { "0 0 5" }, table.moves);
            Assert.AreEqual("1 1 6", moves[0].Text);
            CollectionAssert.AreEqual(new[] { "t1 1 True", "an", "off True" }, news);
            var online = new OnlineTable(link, table, () => 0.0);
            Assert.AreEqual(ulong.MaxValue, online.Seed);
            Assert.AreEqual(0, online.YourSeat);
            Assert.AreEqual(2f, online.Age);

            Arrive("{'t':'status','state':'reconnecting','reason':0}");
            Assert.IsFalse(link.IsSettled, "The room may have changed since.");
        }

        [Test]
        public void Link_SendsWhatTheServerExpects()
        {
            Enter();
            transport.Sent.Clear();
            var setup = new RoomSetup { game = 3, options = new[] { 1 }, seats = new[] { "me", "bot:frog:0" } };
            link.SendSetup(setup);
            link.StartTable(setup, "b1");
            link.SendMove("t1", 4, true, "4 0 7", 0);
            link.FinishTable("t1", 5);
            link.SendMove("t1", 5, false, "5 0 7", 20);
            link.MakeHost("an");
            link.SetReady(true);
            link.AskHost();
            link.SayHere();
            StringAssert.Contains("\"late\":20", transport.Sent[4]);
            StringAssert.Contains("\"t\":\"make-host\"", transport.Sent[5]);
            StringAssert.Contains("\"id\":\"an\"", transport.Sent[5]);
            StringAssert.Contains("\"t\":\"ready\"", transport.Sent[6]);
            StringAssert.Contains("\"on\":true", transport.Sent[6]);
            StringAssert.Contains("\"t\":\"ask-host\"", transport.Sent[7]);
            StringAssert.Contains("\"t\":\"here\"", transport.Sent[8]);
            StringAssert.Contains("\"t\":\"setup\"", transport.Sent[0]);
            StringAssert.Contains("\"setup\":{\"game\":3,\"options\":[1],\"seats\":[\"me\",\"bot:frog:0\"]}", transport.Sent[0]);
            StringAssert.Contains("\"build\":\"b1\"", transport.Sent[1]);
            StringAssert.Contains("\"at\":4,\"own\":true,\"move\":\"4 0 7\"", transport.Sent[2]);
            StringAssert.Contains("\"at\":5", transport.Sent[3]);
        }

        [Test]
        public void Link_SaysThatSomebodyAsksForTheHost()
        {
            var asked = new List<string>();
            var notices = new List<ChatNotice>();
            link.OnHostAsked += (name, seconds) => asked.Add(name + " " + seconds);
            link.OnNotice += notices.Add;
            Enter();
            Arrive("{'t':'still-there','by':'An','ms':15000,'waited':2000}", "{'t':'notice','code':'asked'}", "{'t':'notice','code':'host-here'}",
                "{'t':'person','person':{'id':'an','name':'An','avatar':'cat','host':false,'ready':true}}");
            CollectionAssert.AreEqual(new[] { "An 13" }, asked);
            CollectionAssert.AreEqual(new[] { ChatNotice.HostAsked, ChatNotice.HostIsHere }, notices);
            Assert.IsTrue(link.People[0].ready);
        }

        [Test]
        public void Link_WelcomeFillsTheRoomWithoutJoinLines()
        {
            Enter();
            Assert.AreEqual(RoomStatus.Open, link.Status);
            Assert.AreEqual("me", link.YourId);
            CollectionAssert.AreEqual(new[] { "An", "Lucky Fox" }, link.People.Select(p => p.name));
            Assert.IsEmpty(lines);
        }

        [Test]
        public void Link_HelloSaysWhoYouAreAndWhoYouWere()
        {
            StringAssert.Contains("\"name\":\"Lucky Fox\"", transport.Hello);
            StringAssert.Contains("\"grownUp\":true", transport.Hello);
            Enter();
            StringAssert.Contains("\"id\":\"me\"", transport.Hello);
            StringAssert.Contains("\"secret\":\"s1\"", transport.Hello);
        }

        [Test]
        public void Link_ChatArrivesAsTextQuickOrHidden()
        {
            Enter();
            Arrive("{'t':'chat','from':'an','text':'Chào cả nhà','phrase':-1,'hidden':false}",
                "{'t':'chat','from':'an','text':'','phrase':12,'hidden':false}",
                "{'t':'chat','from':'an','text':'','phrase':-1,'hidden':true}");
            CollectionAssert.AreEqual(new[] { RoomMessageKind.Text, RoomMessageKind.Quick, RoomMessageKind.Hidden }, lines.Select(l => l.Kind));
            Assert.AreEqual("Chào cả nhà", lines[0].Text);
            Assert.AreEqual("laugh", UiText.EmoteOf(lines[1].Quick));
            Assert.AreEqual(UiText.MessageHidden, UiText.LineOf(lines[2]));
        }

        [Test]
        public void Link_FullMoonViewsAndLinesArrive()
        {
            var views = new List<MoonView>();
            var said = new List<MoonSaid>();
            var notices = new List<ChatNotice>();
            link.OnMoon += views.Add;
            link.OnMoonSaid += said.Add;
            link.OnNotice += notices.Add;
            Enter();
            Arrive("{'t':'moon','moon':{'phase':'night','day':2,'you':1,'out':-1,'winner':'','guarded':-1,'quiet':false,'left':12000,'players':[{'id':'an','name':'An','avatar':'owl','bot':false,'alive':true,'role':'','pick':-1,'done':false,'found':'wolf'},{'id':'me','name':'Lucky Fox','avatar':'fox','bot':false,'alive':true,'role':'seer','pick':0,'done':false,'found':''}]}}",
                "{'t':'moon-said','seat':0,'line':'suspect','about':1}",
                "{'t':'chat','from':'an','text':'hi','phrase':-1,'hidden':false,'group':'wolves'}",
                "{'t':'notice','code':'moon-people'}");
            Assert.AreEqual(MoonPhase.Night, views[0].Phase);
            Assert.AreEqual(MoonRole.Seer, views[0].YourRole);
            Assert.AreEqual("wolf", views[0].players[0].found);
            Assert.AreEqual(12000f, views[0].left);
            Assert.AreEqual((0, MoonLine.Suspect, 1), (said[0].Seat, said[0].Line, said[0].About));
            Assert.AreEqual(ChatGroup.Wolves, lines[0].Group);
            CollectionAssert.AreEqual(new[] { ChatNotice.NeedsPeople }, notices);
        }

        [Test]
        public void Link_SendsWhatYouDoInFullMoon()
        {
            Enter();
            link.StartMoon(2, 90);
            link.PickInMoon(-2);
            link.SayInMoon(MoonLine.Trust, 3);
            StringAssert.Contains("\"t\":\"moon-start\"", transport.Sent[0]);
            StringAssert.Contains("\"bots\":2", transport.Sent[0]);
            StringAssert.Contains("\"talk\":90", transport.Sent[0]);
            StringAssert.Contains("\"target\":-2", transport.Sent[1]);
            StringAssert.Contains("\"line\":\"trust\"", transport.Sent[2]);
            StringAssert.Contains("\"about\":3", transport.Sent[2]);
        }

        [Test]
        public void Link_TellsTheServerWhoALineIsFor()
        {
            var notices = new List<ChatNotice>();
            link.OnNotice += notices.Add;
            Enter();
            link.SendText("let us eat", ChatGroup.Wolves);
            link.SendQuick(3);
            StringAssert.Contains("\"group\":\"wolves\"", transport.Sent[0]);
            StringAssert.Contains("\"group\":\"\"", transport.Sent[1]);
            Arrive("{'t':'notice','code':'late'}");
            CollectionAssert.AreEqual(new[] { ChatNotice.TooLate }, notices);
        }

        [Test]
        public void Link_SaysWhenNoGameOfFullMoonRunsAndCountsTheTimeATabSlept()
        {
            MoonView view = null;
            int off = 0;
            link.OnMoon += moon => view = moon;
            link.OnMoonOff += () => off++;
            Enter();
            Arrive("{'t':'moon','waited':9000,'moon':{'phase':'talk','day':1,'you':0,'left':12000,'game':'g1','players':[{'id':'me','name':'Lucky Fox','alive':true,'away':true}]}}", "{'t':'moon-off'}");
            Assert.AreEqual(3000f, view.left);
            Assert.AreEqual("g1", view.game);
            Assert.IsTrue(view.players[0].away);
            Assert.AreEqual(1, off);
        }

        [Test]
        public void ServerVillage_TheClockRunsOnWhileTheTabSleeps()
        {
            double now = 100;
            var village = new ServerVillage(link, new MoonView { phase = "talk", left = 60_000f }, () => now);
            Assert.AreEqual(60f, village.TimeLeft, 0.01f);
            now += 45;
            Assert.AreEqual(15f, village.TimeLeft, 0.01f);
            now += 45;
            Assert.AreEqual(0f, village.TimeLeft);
        }

        [TestCase("night", "wolf", true, ChatGroup.Wolves, false)]
        [TestCase("night", "seer", true, ChatGroup.Everyone, true)]
        [TestCase("talk", "wolf", true, ChatGroup.Everyone, false)]
        [TestCase("talk", "wolf", false, ChatGroup.Ghosts, false)]
        [TestCase("night", "guard", false, ChatGroup.Ghosts, false)]
        [TestCase("over", "wolf", false, ChatGroup.Everyone, false)]
        public void ServerVillage_KnowsWhoCanReadYou(string phase, string role, bool alive, ChatGroup group, bool asleep)
        {
            var village = new ServerVillage(link, new MoonView { phase = phase, you = 0, players = new[] { new MoonSeatView { role = role, alive = alive } } });
            Assert.AreEqual(group, village.Audience);
            Assert.AreEqual(asleep, village.IsAsleep);
        }

        [Test]
        public void Link_SaysWhoCameLeftAndIsHost()
        {
            Enter();
            Arrive("{'t':'person','person':{'id':'b','name':'Bình','avatar':'owl','host':false,'voice':false,'muted':false},'joined':true}",
                "{'t':'left','id':'an','kicked':false}",
                "{'t':'person','person':{'id':'me','name':'Lucky Fox','avatar':'fox','host':true,'voice':false,'muted':false},'joined':false}",
                "{'t':'left','id':'b','kicked':true}");
            CollectionAssert.AreEqual(new[] { "Bình joined", "An left", "You are the host now", "Bình was kicked" }, lines.Select(l => l.Text));
            Assert.AreEqual(1, link.People.Count);
        }

        [Test]
        public void Link_SendsOnlyWhileOpen()
        {
            link.SendText("too early");
            Assert.IsEmpty(transport.Sent);
            Enter();
            link.SendText("  hi  ");
            link.SendText("   ");
            Assert.AreEqual(1, transport.Sent.Count);
            StringAssert.Contains("\"text\":\"hi\"", transport.Sent[0]);
        }

        [Test]
        public void Link_OnlyAFriendsCodeAsksForARoomThatIsThere()
        {
            StringAssert.Contains("\"join\":false", transport.Hello);
            link.Open("ABC234", "Lucky Fox", "fox", true, isJoining: true);
            StringAssert.Contains("\"join\":true", transport.Hello);
        }

        [Test]
        public void Link_KnowsWhetherStrangersCanFindTheRoom()
        {
            Enter();
            Assert.IsFalse(link.IsListed);
            link.SetListed(true);
            StringAssert.Contains("\"t\":\"list\"", transport.Sent[0]);
            Assert.IsFalse(link.IsListed, "only the server's answer counts");
            int changes = 0;
            link.OnPeopleChanged += () => changes++;
            Arrive("{'t':'listed','on':true}");
            Assert.IsTrue(link.IsListed);
            Assert.AreEqual(1, changes);
            link.Close();
            Assert.IsFalse(link.IsListed);
        }

        [Test]
        public void RoomList_ReadsTheServersAnswer_AndLeavesOutWhatItCannotOpen()
        {
            const string answer = "{\"rooms\":[{\"code\":\"KTM482\",\"game\":1,\"host\":\"An\",\"avatar\":\"cat\",\"taken\":2,\"seats\":4,\"playing\":true},"
                + "{\"code\":\"\",\"game\":1},{\"code\":\"ABC234\",\"game\":0,\"host\":\"Bo\",\"avatar\":\"fox\",\"taken\":1,\"seats\":8,\"playing\":false},"
                + "{\"code\":\"ABC235\",\"game\":19}]}";
            List<RoomListing> rooms = RoomList.Read(answer);
            CollectionAssert.AreEqual(new[] { "KTM482", "ABC234", "ABC235" }, rooms.Select(room => room.code));
            Assert.IsTrue(rooms[0].playing);
            var (all, extra) = RoomBrowser.Split(rooms, null);
            CollectionAssert.AreEqual(new[] { "KTM482", "ABC234" }, all.Select(room => room.code));
            Assert.IsEmpty(extra);
            var (here, others) = RoomBrowser.Split(rooms, BoardGame.HomeStretch);
            CollectionAssert.AreEqual(new[] { "KTM482" }, here.Select(room => room.code));
            CollectionAssert.AreEqual(new[] { "ABC234" }, others.Select(room => room.code), "a game from a newer version is not shown");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("<html>")]
        public void RoomList_NoRealAnswer_IsNoList(string answer) => Assert.IsNull(RoomList.Read(answer));

        [Test]
        public void Link_SelectionChecksTheListingOnlyUntilWelcome()
        {
            link.Open("KTM482", "Guest", "fox", true, isJoining: true, fromList: true);
            StringAssert.Contains("\"fromList\":true", transport.Hello);
            Enter();
            StringAssert.Contains("\"fromList\":false", transport.Hello);
            var ends = new List<RoomEnd>();
            link.OnEnded += ends.Add;
            Arrive("{'t':'status','state':'closed','reason':4010}");
            CollectionAssert.AreEqual(new[] { RoomEnd.StaleListing }, ends);
        }

        [Test]
        public void Link_NobodyOpenedTheRoom_SaysSo()
        {
            var ends = new List<RoomEnd>();
            link.OnEnded += ends.Add;
            Arrive("{'t':'status','state':'closed','reason':4008}");
            CollectionAssert.AreEqual(new[] { RoomEnd.NoRoom }, ends);
        }

        [Test]
        public void Link_ClosedByTheServerSaysWhy()
        {
            var ends = new List<RoomEnd>();
            link.OnEnded += ends.Add;
            Enter();
            Arrive("{'t':'status','state':'closed','reason':4003}");
            CollectionAssert.AreEqual(new[] { RoomEnd.Kicked }, ends);
            Assert.AreEqual(RoomStatus.Closed, link.Status);
            Assert.IsEmpty(link.People);
        }

        [Test]
        public void Link_NothingFromTheOldRoomIsReadAfterLeaving()
        {
            Enter();
            transport.Arrive("{'t':'chat','from':'an','text':'late','phrase':-1,'hidden':false}");
            link.Close();
            Assert.IsFalse(transport.IsOpen);
            link.Open("ABC234", "Lucky Fox", "fox", true);
            link.Tick(0f);
            Assert.IsEmpty(lines);
        }

        // ---- The age question ----

        [TestCase(2012, AgeGroup.GrownUp)]
        [TestCase(2013, AgeGroup.Under13)]
        [TestCase(2020, AgeGroup.Under13)]
        public void Age_TurningThirteenThisYearStillCountsAsUnder(int birthYear, AgeGroup expected) =>
            Assert.AreEqual(expected, AgeAnswer.GroupOf(birthYear, 2026));

        [TestCase(2027, false)]
        [TestCase(2026, true)]
        [TestCase(1906, true)]
        [TestCase(1905, false)]
        public void Age_ImpossibleYearsAreRefused(int birthYear, bool expected) =>
            Assert.AreEqual(expected, AgeAnswer.IsPossible(birthYear, 2026));

        [TestCase("1998", true)]
        [TestCase("98", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        [TestCase("19a8", false)]
        [TestCase("2027", false)]
        public void Age_OnlyAWholeYearCounts(string typed, bool expected) =>
            Assert.AreEqual(expected, AgeAnswer.IsYear(typed, 2026, out _));

        // ---- Real people at the table ----

        private static RoomPerson Person(string id, bool host = false) => new RoomPerson { id = id, name = id, avatar = "cat", host = host };

        [Test]
        public void Room_SyncKeepsYouAndBotsAndFollowsThePeople()
        {
            var room = new DraftRoom();
            room.Open("KTM482", "Lucky Fox", "fox");
            room.AddBot();
            DraftPlayer you = room.You;

            room.Sync(new[] { Person("an", true), Person("me") }, "me", false);
            Assert.AreSame(you, room.ById("me"));
            Assert.IsFalse(you.IsHost);
            Assert.IsTrue(room.ById("an").IsHost);
            Assert.AreEqual(3, room.Players.Count);
            Assert.AreEqual(3, room.Players.Select(p => p.Seat).Distinct().Count());

            room.Sync(new[] { Person("me", true) }, "me", true);
            Assert.IsNull(room.ById("an"));
            Assert.IsTrue(you.IsHost);
            Assert.IsTrue(room.IsLocked);
            Assert.AreEqual(2, room.Players.Count);
        }

        [Test]
        public void LandingPage_OnlyOpensKnownGames()
        {
            string[] names = { "last-card", "home-stretch", "billion-street", "five-in-a-row", "short-fuse", "full-moon" };
            for (int i = 0; i < names.Length; i++) Assert.AreEqual((BoardGame)i, UIService.GameFromLink("?create=" + names[i]));
            Assert.IsNull(UIService.GameFromLink("?create=99"));
            Assert.IsNull(UIService.GameFromLink("?room=ABC234"));
        }

        [Test]
        public void Room_SeatMovesRespectOccupantsAndQueueOrder()
        {
            var room = new DraftRoom();
            room.Open("KTM482", "me", "fox");
            room.SetGame(BoardGame.HomeStretch);
            room.AddBot(1);
            Assert.IsFalse(room.MoveTo(1));
            Assert.IsFalse(room.MoveTo(4));
            Assert.IsTrue(room.MoveTo(3));
            Assert.AreSame(room.You, room.AtSeat(3));
            var people = new[] { Person("me", true), Person("a"), Person("b"), Person("c"), Person("d") };
            room.Sync(people, "me", false);
            room.Remove(room.AtSeat(1));
            Assert.AreEqual("c", room.AtSeat(1).Id);
            Assert.AreEqual(-1, room.ById("d").Seat);
            room.SetGame(BoardGame.LastCard);
            Assert.GreaterOrEqual(room.ById("d").Seat, 0);
        }

        [Test]
        public void Room_PeopleWithoutASeatWatchAndSitDownLater()
        {
            var room = new DraftRoom();
            room.Open("KTM482", "me", "fox");
            List<RoomPerson> people = Enumerable.Range(0, 9).Select(i => Person("p" + i)).Prepend(Person("me", true)).ToList();
            room.Sync(people, "me", false);
            Assert.AreEqual(10, room.Players.Count);
            Assert.AreEqual(2, room.Players.Count(p => p.Seat < 0));

            people.RemoveAt(1);
            room.Sync(people, "me", false);
            Assert.AreEqual(1, room.Players.Count(p => p.Seat < 0));
        }

        [Test]
        public void Quick_EveryNumberHasALineOrAnEmote()
        {
            Assert.AreEqual(12, UiText.QuickPhrases.Length);
            Assert.AreEqual(12, UiText.Emotes.Length);
            for (int quick = 0; quick <= UiText.LastCardQuick; quick++)
            {
                var message = new RoomMessage("me", string.Empty, RoomMessageKind.Quick, quick);
                Assert.IsTrue(UiText.LineOf(message).Length > 0 || UiText.EmoteOf(quick) != null, "Quick chat " + quick);
            }
        }
    }
}
