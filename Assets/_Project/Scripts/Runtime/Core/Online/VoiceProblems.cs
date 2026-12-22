namespace BaseGame.Core.Online
{
    /// <summary>Reads the reason voice ended, as the room server and the browser name it.</summary>
    public static class VoiceProblems
    {
        public static VoiceProblem Read(string name) => name switch
        {
            null or "" => VoiceProblem.None,
            "age" => VoiceProblem.NeedsAge,
            "full" => VoiceProblem.Full,
            "off" => VoiceProblem.NotSetUp,
            "budget" => VoiceProblem.ClosedThisMonth,
            "unsupported" => VoiceProblem.NotSupported,
            _ => VoiceProblem.NotWorking
        };
    }
}
