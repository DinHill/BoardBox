using System;
using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Rules.FullMoon;

namespace BaseGame.Gameplay.Draft
{
    /// <summary>
    /// UI DRAFT ONLY: a room connection and voice with nobody on the other end, for Play mode without the room
    /// server. Your own messages show in the chat, and nobody else is there.
    /// </summary>
    public sealed class FakeRoomLink : IRoomLink, IVoiceService
    {
        private readonly DraftRoom room;

        public FakeRoomLink(DraftRoom room)
        {
            this.room = room ?? throw new ArgumentNullException(nameof(room));
            room.OnNotice += line => OnMessage?.Invoke(new RoomMessage(string.Empty, line, RoomMessageKind.System));
        }

        public event Action<RoomMessage> OnMessage;
        public event Action<RoomStatus> OnStatusChanged;
        public event Action OnChanged;
#pragma warning disable CS0067 // A pretend room never has these.
        public event Action<string, bool> OnSpeakingChanged;
        public event Action OnPeopleChanged;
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
        public event Action<VoiceProblem> OnProblem;
#pragma warning restore CS0067

        public RoomStatus Status { get; private set; }

        /// <summary>Always empty: nobody else can come in.</summary>
        public IReadOnlyList<RoomPerson> People => Array.Empty<RoomPerson>();
        public string YourId => room.You?.Id ?? string.Empty;
        public bool IsLocked => room.IsLocked;

        /// <summary>Always false: nobody else could find it.</summary>
        public bool IsListed => false;

        /// <summary>Always false: there is nobody to show the room to.</summary>
        public bool IsSettled => false;
        public VoiceState State { get; private set; }
        public bool IsMuted { get; private set; }
        public bool NeedsTap => false;

        public void Open(string code, string yourName, string avatar, bool isGrownUp, bool isJoining = false, bool fromList = false)
        {
            room.Open(code, yourName, avatar);
            SetStatus(RoomStatus.Open);
        }

        public void Close()
        {
            SetVoice(VoiceState.Off, false);
            SetStatus(RoomStatus.Closed);
        }

        public void SetGrownUp(bool isGrownUp) { }

        public void SendText(string text, ChatGroup group = ChatGroup.Everyone)
        {
            if (!string.IsNullOrWhiteSpace(text)) Echo(new RoomMessage(YourId, text.Trim(), RoomMessageKind.Text));
        }

        public void SendQuick(int quick, ChatGroup group = ChatGroup.Everyone) => Echo(new RoomMessage(YourId, string.Empty, RoomMessageKind.Quick, quick));
        public void SetLocked(bool locked) => room.SetLocked(locked);
        public void SetListed(bool listed) { }
        public void Kick(string playerId) => room.Remove(room.ById(playerId));
        public void MakeHost(string playerId) { }
        public void SetReady(bool isReady) { }
        public void AskHost() { }
        public void SayHere() { }

        // Full Moon with other people needs the room server. Alone, the screen runs a practice game itself.
        public void StartMoon(int bots, int talkSeconds) { }
        public void PickInMoon(int target) { }
        public void WantMoonVote() { }
        public void SayInMoon(MoonLine line, int about) { }

        // Nobody to play with.
        public void SendSetup(RoomSetup setup) { }
        public void TakeSeat(int seat) => room.MoveTo(seat);
        public void StartTable(RoomSetup setup, string build) { }
        public void StopTable() { }
        public void SendMove(string table, int at, bool isOwn, string move, int late) { }
        public void FinishTable(string table, int moves) { }

        public void Join(bool muted) => SetVoice(VoiceState.On, muted);
        public void Leave() => SetVoice(VoiceState.Off, false);
        public void SetMuted(bool muted) => SetVoice(State, muted);
        public void SetVolume(string playerId, float volume) { }
        public void SetHoldToTalk(bool on, bool held) { }

        /// <summary>Nothing happens by itself here.</summary>
        public void Tick(float deltaTime) { }

        private void Echo(RoomMessage message)
        {
            if (Status != RoomStatus.Open) return;
            OnMessage?.Invoke(message);
        }

        private void SetStatus(RoomStatus status)
        {
            if (Status == status) return;
            Status = status;
            OnStatusChanged?.Invoke(status);
        }

        private void SetVoice(VoiceState state, bool muted)
        {
            if (State == state && IsMuted == muted) return;
            State = state;
            IsMuted = muted;
            room.SetYourVoice(state == VoiceState.On, muted);
            OnChanged?.Invoke();
        }
    }
}
