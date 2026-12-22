using System;

namespace BaseGame.Core.Online
{
    /// <summary>Voice where there is none: the Editor and desktop builds. Joining says so.</summary>
    public sealed class NullVoice : IVoiceService
    {
#pragma warning disable CS0067 // Nothing ever changes here.
        public event Action OnChanged;
#pragma warning restore CS0067
        public event Action<VoiceProblem> OnProblem;

        public VoiceState State => VoiceState.Off;
        public bool IsMuted => false;
        public bool NeedsTap => false;

        public void Join(bool muted) => OnProblem?.Invoke(VoiceProblem.NotSupported);
        public void Leave() { }
        public void SetMuted(bool muted) { }
        public void SetVolume(string playerId, float volume) { }
        public void SetHoldToTalk(bool on, bool held) { }
    }
}
