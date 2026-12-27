using System;
using System.Collections.Generic;
using BaseGame.Rules.FullMoon;
using UnityEngine;

namespace BaseGame.Core.Online
{
    /// <summary>The real room connection: turns the server's messages into people, chat lines and voice events.</summary>
    public sealed class RoomLink : IRoomLink
    {
        private readonly IRoomTransport transport;
        private readonly string server;
        private readonly List<RoomPerson> people = new List<RoomPerson>();
        private string roomCode;
        private string yourName;
        private string yourAvatar;
        private string secret;
        private bool isGrownUp;
        private bool isJoining;
        private bool fromList;

        public RoomLink(IRoomTransport transport, string server)
        {
            this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
            this.server = server;
        }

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

        /// <summary>Voice, microphone and sound news from the browser, for <see cref="WebVoice"/>.</summary>
        internal event Action<RoomEvent> OnVoiceEvent;

        public RoomStatus Status { get; private set; }
        public IReadOnlyList<RoomPerson> People => people;
        public string YourId { get; private set; } = string.Empty;
        public bool IsLocked { get; private set; }
        public bool IsListed { get; private set; }
        public bool IsSettled { get; private set; }

        public void Open(string code, string yourName, string avatar, bool isGrownUp, bool isJoining = false, bool fromList = false)
        {
            Close();
            roomCode = code;
            this.yourName = yourName;
            yourAvatar = avatar;
            this.isGrownUp = isGrownUp;
            this.isJoining = isJoining;
            this.fromList = fromList;
            secret = string.Empty;
            SetStatus(RoomStatus.Connecting);
            transport.Open(server, roomCode, Hello);
        }

        public void Close()
        {
            if (Status == RoomStatus.Closed) return;
            transport.Close();
            // Anything still waiting belongs to the room just left.
            while (transport.TryRead(out _)) { }
            Clear();
            SetStatus(RoomStatus.Closed);
        }

        public void SetGrownUp(bool isGrownUp)
        {
            this.isGrownUp = isGrownUp;
            Send(new RoomCommand { t = "age", grownUp = isGrownUp });
        }

        public void SendText(string text, ChatGroup group = ChatGroup.Everyone)
        {
            if (!string.IsNullOrWhiteSpace(text)) Send(new RoomCommand { t = "chat", text = text.Trim(), group = NameOf(group) });
        }

        public void SendQuick(int quick, ChatGroup group = ChatGroup.Everyone) => Send(new RoomCommand { t = "quick", phrase = quick, group = NameOf(group) });
        public void SetLocked(bool locked) => Send(new RoomCommand { t = "lock", on = locked });
        public void SetListed(bool listed) => Send(new RoomCommand { t = "list", on = listed });
        public void Kick(string playerId) => Send(new RoomCommand { t = "kick", id = playerId });
        public void MakeHost(string playerId) => Send(new RoomCommand { t = "make-host", id = playerId });
        public void SetReady(bool isReady) => Send(new RoomCommand { t = "ready", on = isReady });
        public void AskHost() => Send(new RoomCommand { t = "ask-host" });
        public void SayHere() => Send(new RoomCommand { t = "here" });

        public void StartMoon(int bots, int talkSeconds) => Send(new RoomCommand { t = "moon-start", bots = bots, talk = talkSeconds });
        public void PickInMoon(int target) => Send(new RoomCommand { t = "moon-pick", target = target });
        public void WantMoonVote() => Send(new RoomCommand { t = "moon-ready" });
        public void SayInMoon(MoonLine line, int about) => Send(new RoomCommand { t = "moon-say", line = MoonNames.Of(line), about = about });

        public void TakeSeat(int seat) => Send(new RoomCommand { t = "take-seat", at = seat });
        public void SendSetup(RoomSetup setup) => Send(new RoomCommand { t = "setup", setup = setup });
        public void StartTable(RoomSetup setup, string build) => Send(new RoomCommand { t = "table-start", setup = setup, build = build });
        public void StopTable() => Send(new RoomCommand { t = "table-stop" });
        public void SendMove(string table, int at, bool isOwn, string move, int late) =>
            Send(new RoomCommand { t = "table-play", id = table, at = at, own = isOwn, move = move, late = late });
        public void FinishTable(string table, int moves) => Send(new RoomCommand { t = "table-over", id = table, at = moves });

        public void Tick(float deltaTime)
        {
            while (Status != RoomStatus.Closed && transport.TryRead(out string json)) Receive(json);
        }

        private string Hello() => JsonUtility.ToJson(new RoomCommand
        {
            t = "hello", name = yourName, avatar = yourAvatar, grownUp = isGrownUp, id = YourId, secret = secret, join = isJoining, fromList = fromList
        });

        private void Send(RoomCommand command)
        {
            if (Status == RoomStatus.Open) transport.Send(JsonUtility.ToJson(command));
        }

        private void Receive(string json)
        {
            RoomEvent message;
            try
            {
                message = JsonUtility.FromJson<RoomEvent>(json);
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("[BaseGame] The room server sent a message that is not JSON.");
                return;
            }

            switch (message.t)
            {
                case "status": ReadStatus(message); break;
                case "welcome": ReadWelcome(message); break;
                case "person": ReadPerson(message); break;
                case "left": ReadLeft(message); break;
                case "locked":
                    IsLocked = message.on;
                    Say(IsLocked ? "The room is locked" : "The room is open");
                    OnPeopleChanged?.Invoke();
                    break;
                case "listed":
                    IsListed = message.on;
                    Say(IsListed ? "Listing enabled while unlocked with an open seat" : "The room is not in the room list any more");
                    OnPeopleChanged?.Invoke();
                    break;
                case "chat": ReadChat(message); break;
                case "still-there": OnHostAsked?.Invoke(message.by, Mathf.Max(0f, message.ms - message.waited) / 1000f); break;
                case "speaking": OnSpeakingChanged?.Invoke(message.id, message.on); break;
                case "notice":
                    OnNotice?.Invoke(NoticeOf(message.code));
                    break;
                case "moon":
                    // The browser may have held it back while the tab slept.
                    message.moon.left = Mathf.Max(0f, message.moon.left - message.waited);
                    OnMoon?.Invoke(message.moon);
                    break;
                case "moon-off": OnMoonOff?.Invoke(); break;
                case "setup": OnSetup?.Invoke(message.setup); break;
                case "table":
                    IsSettled = true;
                    message.table.age += message.waited;
                    OnTable?.Invoke(message.table);
                    break;
                case "table-off":
                    IsSettled = true;
                    OnTableOff?.Invoke(message.stopped);
                    break;
                case "table-play": OnTableMove?.Invoke(new TableMove(message.id, message.at, message.move)); break;
                case "table-seat": OnTableSeat?.Invoke(message.id, message.seat, message.away); break;
                case "table-driver": OnTableDriver?.Invoke(message.driver); break;
                case "moon-said": OnMoonSaid?.Invoke(new MoonSaid(message.seat, MoonNames.Read<MoonLine>(message.line), message.about)); break;
                case "voice":
                case "mic":
                case "tap": OnVoiceEvent?.Invoke(message); break;
            }
        }

        private void ReadStatus(RoomEvent message)
        {
            switch (message.state)
            {
                case "connecting": SetStatus(RoomStatus.Connecting); break;
                case "open": SetStatus(RoomStatus.Open); break;
                case "reconnecting": SetStatus(RoomStatus.Reconnecting); break;
                case "closed":
                    Clear();
                    SetStatus(RoomStatus.Closed);
                    OnEnded?.Invoke(EndOf(message.reason));
                    break;
            }
        }

        private void ReadWelcome(RoomEvent message)
        {
            fromList = false;
            YourId = message.id;
            secret = message.secret;
            IsLocked = message.locked;
            IsListed = message.listed;
            people.Clear();
            if (message.people != null) people.AddRange(message.people);
            OnPeopleChanged?.Invoke();
        }

        private void ReadPerson(RoomEvent message)
        {
            RoomPerson person = message.person;
            int index = people.FindIndex(p => p.id == person.id);
            bool isNewHost = person.host && (index < 0 || !people[index].host);
            if (index < 0) people.Add(person);
            else people[index] = person;
            OnPeopleChanged?.Invoke();
            if (!person.voice) OnSpeakingChanged?.Invoke(person.id, false);
            if (message.joined) Say(person.name + " joined");
            if (isNewHost) Say(person.id == YourId ? "You are the host now" : person.name + " is the host now");
        }

        private void ReadLeft(RoomEvent message)
        {
            int index = people.FindIndex(p => p.id == message.id);
            if (index < 0) return;
            string name = people[index].name;
            people.RemoveAt(index);
            Say(name + (message.kicked ? " was kicked" : " left"));
            OnPeopleChanged?.Invoke();
        }

        private void ReadChat(RoomEvent message)
        {
            RoomMessageKind kind = message.phrase >= 0 ? RoomMessageKind.Quick : message.hidden ? RoomMessageKind.Hidden : RoomMessageKind.Text;
            OnMessage?.Invoke(new RoomMessage(message.from, message.text, kind, message.phrase, GroupOf(message.group)));
        }

        private static ChatGroup GroupOf(string group) => group == "wolves" ? ChatGroup.Wolves : group == "ghosts" ? ChatGroup.Ghosts : ChatGroup.Everyone;

        private static string NameOf(ChatGroup group) => group == ChatGroup.Wolves ? "wolves" : group == ChatGroup.Ghosts ? "ghosts" : string.Empty;

        private static ChatNotice NoticeOf(string code) => code switch
        {
            "seat-taken" => ChatNotice.SeatTaken,
            "private-deal" => ChatNotice.PrivateDeal,
            "spectators" => ChatNotice.Spectators,
            "slow" => ChatNotice.TooFast,
            "cut" => ChatNotice.Shortened,
            "night" => ChatNotice.Night,
            "late" => ChatNotice.TooLate,
            "moon-people" => ChatNotice.NeedsPeople,
            "asked" => ChatNotice.HostAsked,
            "host-here" => ChatNotice.HostIsHere,
            _ => ChatNotice.NeedsAge
        };

        private void Say(string line) => OnMessage?.Invoke(new RoomMessage(string.Empty, line, RoomMessageKind.System));

        private void Clear()
        {
            people.Clear();
            YourId = string.Empty;
            IsLocked = false;
            IsListed = false;
        }

        private void SetStatus(RoomStatus status)
        {
            if (Status == status) return;
            if (status != RoomStatus.Open) IsSettled = false;
            Status = status;
            OnStatusChanged?.Invoke(status);
        }

        // The numbers are CLOSE in web/src/protocol.ts.
        private static RoomEnd EndOf(int reason) => reason switch
        {
            4001 => RoomEnd.OpenedElsewhere,
            4003 => RoomEnd.Kicked,
            4004 => RoomEnd.Full,
            4005 => RoomEnd.Locked,
            4006 => RoomEnd.SignIn,
            4007 => RoomEnd.BadMessage,
            4008 => RoomEnd.NoRoom,
            4010 => RoomEnd.StaleListing,
            4009 => RoomEnd.CodeTaken,
            _ => RoomEnd.Error
        };
    }
}
