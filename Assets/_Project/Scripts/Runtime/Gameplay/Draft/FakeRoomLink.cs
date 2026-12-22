using System;
using System.Collections.Generic;
using BaseGame.Core;

namespace BaseGame.Gameplay.Draft
{
    /// <summary>
    /// UI DRAFT ONLY: a room connection and voice with nobody on the other end, for Play mode without the room
    /// server. Friends answer with ready-made lines and take turns "speaking", so the panels can be judged.
    /// </summary>
    public sealed class FakeRoomLink : IRoomLink, IVoiceService
    {
        private const float FirstLineDelay = 7f;
        private const float ReplyDelay = 1.6f;
        private const float SpeakLength = 1.8f;
        private const float SpeakGap = 1.2f;

        private static readonly string[] OpeningLines = { "Hi everyone!", "Chờ mình một chút nhé", "Ready when you are" };
        private static readonly string[] Replies = { "Haha, nice one", "Let's go!", "One more after this?", "I have the worst cards", "Good game!" };

        private readonly DraftRoom room;
        private int openingIndex;
        private int replyIndex;
        private int speakerIndex;
        private float openingTimer = FirstLineDelay;
        private float replyTimer = -1f;
        private float speakTimer = SpeakGap;
        private DraftPlayer speaker;

        public FakeRoomLink(DraftRoom room)
        {
            this.room = room ?? throw new ArgumentNullException(nameof(room));
            room.OnNotice += line => OnMessage?.Invoke(new RoomMessage(string.Empty, line, RoomMessageKind.System));
        }

        public event Action<RoomMessage> OnMessage;
        public event Action<string, bool> OnSpeakingChanged;
        public event Action<RoomStatus> OnStatusChanged;
        public event Action OnChanged;
#pragma warning disable CS0067 // A pretend room never has these.
        public event Action OnPeopleChanged;
        public event Action<ChatNotice> OnNotice;
        public event Action<RoomEnd> OnEnded;
        public event Action<VoiceProblem> OnProblem;
#pragma warning restore CS0067

        /// <summary>Whether pretend friends walk into the next room.</summary>
        public bool FriendsJoin { get; set; } = true;

        public RoomStatus Status { get; private set; }

        /// <summary>Always empty: <see cref="DraftRoom"/> makes up its own people.</summary>
        public IReadOnlyList<RoomPerson> People => Array.Empty<RoomPerson>();
        public string YourId => room.You?.Id ?? string.Empty;
        public bool IsLocked => room.IsLocked;
        public VoiceState State { get; private set; }
        public bool IsMuted { get; private set; }
        public bool NeedsTap => false;

        public void Open(string code, string yourName, string avatar, bool isGrownUp)
        {
            openingIndex = 0;
            openingTimer = FirstLineDelay;
            replyTimer = -1f;
            speaker = null;
            speakTimer = SpeakGap;
            room.Open(code, yourName, avatar, FriendsJoin);
            SetStatus(RoomStatus.Open);
        }

        public void Close()
        {
            SetVoice(VoiceState.Off, false);
            SetStatus(RoomStatus.Closed);
        }

        public void SetGrownUp(bool isGrownUp) { }

        public void SendText(string text)
        {
            if (!string.IsNullOrWhiteSpace(text)) Echo(new RoomMessage(YourId, text.Trim(), RoomMessageKind.Text));
        }

        public void SendQuick(int quick) => Echo(new RoomMessage(YourId, string.Empty, RoomMessageKind.Quick, quick));
        public void SetLocked(bool locked) => room.SetLocked(locked);
        public void Kick(string playerId) => room.Remove(room.ById(playerId));

        public void Join(bool muted) => SetVoice(VoiceState.On, muted);
        public void Leave() => SetVoice(VoiceState.Off, false);
        public void SetMuted(bool muted) => SetVoice(State, muted);
        public void SetVolume(string playerId, float volume) { }
        public void SetHoldToTalk(bool on, bool held) { }

        public void Tick(float deltaTime)
        {
            if (Status != RoomStatus.Open) return;
            room.Tick(deltaTime);

            if (openingIndex < OpeningLines.Length && (openingTimer -= deltaTime) <= 0f)
            {
                openingTimer = ReplyDelay * 2f;
                if (Say(openingIndex, OpeningLines[openingIndex])) openingIndex++;
            }

            if (replyTimer > 0f && (replyTimer -= deltaTime) <= 0f)
            {
                Say(replyIndex, Replies[replyIndex % Replies.Length]);
                replyIndex++;
            }

            TickSpeaking(deltaTime);
        }

        private void Echo(RoomMessage message)
        {
            if (Status != RoomStatus.Open) return;
            OnMessage?.Invoke(message);
            replyTimer = ReplyDelay;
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

        private void TickSpeaking(float deltaTime)
        {
            speakTimer -= deltaTime;
            if (speakTimer > 0f) return;

            if (speaker != null)
            {
                OnSpeakingChanged?.Invoke(speaker.Id, false);
                speaker = null;
                speakTimer = SpeakGap;
                return;
            }

            speakTimer = SpeakLength;
            for (int i = 0; i < room.Players.Count; i++)
            {
                DraftPlayer next = room.Players[speakerIndex++ % room.Players.Count];
                if (!next.InVoice || next.IsMuted || next.IsBot || next.IsMutedForMe) continue;
                speaker = next;
                OnSpeakingChanged?.Invoke(next.Id, true);
                return;
            }
        }

        private bool Say(int index, string line)
        {
            int friends = 0;
            foreach (DraftPlayer player in room.Players)
            {
                if (!player.IsYou && !player.IsBot) friends++;
            }
            if (friends == 0) return false;

            int pick = index % friends;
            foreach (DraftPlayer player in room.Players)
            {
                if (player.IsYou || player.IsBot || pick-- != 0) continue;
                OnMessage?.Invoke(new RoomMessage(player.Id, line, RoomMessageKind.Text));
                return true;
            }
            return false;
        }
    }
}
