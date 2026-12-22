#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace BaseGame.Core.Online
{
    /// <summary>Voice in the browser. The page does the work (web/public/room-client.js): this passes on the buttons and the news.</summary>
    public sealed class WebVoice : IVoiceService
    {
        [DllImport("__Internal")] private static extern void BoardBoxVoiceJoin(bool muted);
        [DllImport("__Internal")] private static extern void BoardBoxVoiceLeave();
        [DllImport("__Internal")] private static extern void BoardBoxVoiceMute(bool muted);
        [DllImport("__Internal")] private static extern void BoardBoxVoiceVolume(string playerId, float volume);
        [DllImport("__Internal")] private static extern void BoardBoxVoiceHold(bool on, bool held);

        private bool holdOn;
        private bool holdHeld;

        public WebVoice(RoomLink link)
        {
            link.OnVoiceEvent += Receive;
            link.OnStatusChanged += status => { if (status == RoomStatus.Closed) Stop(); };
        }

        public event Action OnChanged;
        public event Action<VoiceProblem> OnProblem;

        public VoiceState State { get; private set; }
        public bool IsMuted { get; private set; }
        public bool NeedsTap { get; private set; }

        public void Join(bool muted) => BoardBoxVoiceJoin(muted);
        public void Leave() => BoardBoxVoiceLeave();
        public void SetMuted(bool muted) => BoardBoxVoiceMute(muted);
        public void SetVolume(string playerId, float volume) => BoardBoxVoiceVolume(playerId, volume);

        public void SetHoldToTalk(bool on, bool held)
        {
            if (holdOn == on && holdHeld == held) return;
            holdOn = on;
            holdHeld = held;
            BoardBoxVoiceHold(on, held);
        }

        // Leaving the room ends voice in the page too.
        private void Stop()
        {
            State = VoiceState.Off;
            NeedsTap = false;
            OnChanged?.Invoke();
        }

        private void Receive(RoomEvent news)
        {
            VoiceProblem problem = VoiceProblem.None;
            switch (news.t)
            {
                case "voice":
                    State = news.state == "on" ? VoiceState.On : news.state == "joining" ? VoiceState.Joining : VoiceState.Off;
                    IsMuted = news.muted;
                    problem = VoiceProblems.Read(news.problem);
                    break;
                case "mic":
                    if (!news.ok) problem = VoiceProblem.NoMicrophone;
                    break;
                case "tap":
                    NeedsTap = news.needed;
                    break;
            }
            OnChanged?.Invoke();
            if (problem != VoiceProblem.None) OnProblem?.Invoke(problem);
        }
    }
}
#endif
