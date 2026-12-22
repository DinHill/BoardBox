using System;

namespace BaseGame.Core
{
    public enum VoiceState { Off, Joining, On }

    /// <summary>Why voice ended or did not start.</summary>
    public enum VoiceProblem { None, NeedsAge, Full, NotSetUp, ClosedThisMonth, NotWorking, NotSupported, NoMicrophone }

    /// <summary>
    /// Group voice for the room. The room server connects people, so join a room first.
    /// The game only sees this interface, so the service behind it can change.
    /// </summary>
    public interface IVoiceService
    {
        /// <summary>Raised when <see cref="State"/>, <see cref="IsMuted"/> or <see cref="NeedsTap"/> changed.</summary>
        event Action OnChanged;
        event Action<VoiceProblem> OnProblem;

        VoiceState State { get; }
        bool IsMuted { get; }

        /// <summary>The browser blocks sound until the player taps anywhere.</summary>
        bool NeedsTap { get; }

        /// <summary>Joins voice. Call it from a tap or click: browsers ask for the microphone then.</summary>
        void Join(bool muted);
        void Leave();
        void SetMuted(bool muted);

        /// <summary>How loud you hear one player, from 0 to 1. Only for you.</summary>
        void SetVolume(string playerId, float volume);

        /// <summary>Push to talk. While on, the microphone only sends sound while <paramref name="held"/> is true.</summary>
        void SetHoldToTalk(bool on, bool held);
    }
}
