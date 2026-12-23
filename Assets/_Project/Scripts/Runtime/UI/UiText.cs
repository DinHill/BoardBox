using BaseGame.Core;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.HomeStretch;

namespace BaseGame.UI
{
    /// <summary>
    /// Player-facing text that code sets, in one place. It moves to string tables, with the text in
    /// the UXML files, when the Localization package is added.
    /// </summary>
    public static class UiText
    {
        public const string VoiceJoined = "You're in voice. Your microphone is on";
        public const string VoiceJoinedMuted = "You're in voice, muted. Tap the microphone to talk";
        public const string VoiceLeft = "You left voice";
        public const string TapToHear = "Tap anywhere to hear voice";
        public const string ChatReconnecting = "Chat is reconnecting...";
        public const string MessageHidden = "Message hidden";
        public const string AgeTitle = "What year were you born?";
        public const string AgeText = "This decides which kinds of chat you can use. The year itself is never sent or saved.";
        public const string AgeUnder13 = "You can use quick chat and emotes";
        public const string OnlyHost = "Only the host can do that";
        public const string PlayTogetherLater = "Playing together comes with the next step. Chat and voice work now.";
        public const string RoomEnded = "You're out of the room";
        public const string VoiceMuted = "You're muted";
        public const string VoiceUnmuted = "Your microphone is on";
        public const string CodeCopied = "Room code copied";
        public const string LinkCopied = "Invite link copied";
        public const string NoRoom = "No room with that code. Check the letters and try again.";
        public const string TableFull = "The table is full";
        public const string YourTurn = "Your turn";
        public const string PickColour = "Pick a colour";
        public const string PickSwap = "Swap with who?";
        public const string PlayIt = "Play it";
        public const string KeepIt = "Keep it";
        public const string DrewCard = "You drew a card that fits";
        public const string PlayTwo = "You have two of these";
        public const string BothCards = "Play both";
        public const string OneCard = "Play one";
        public const string ChallengeTitle = "Challenge it?";
        public const string Challenge = "Challenge";
        public const string Catch = "Catch!";
        public const string Caught = "Caught!";
        public const string Skipped = "Skipped";
        public const string Reversed = "Reversed";
        public const string SkipShout = "Skip!";
        public const string ReverseShout = "Reverse!";
        public const string Swapped = "Swapped";
        public const string Passed = "No cards left";
        public const string Reshuffled = "The pile was shuffled into the deck";
        public const string HandsPassed = "Everyone passed their hand on";
        public const string RollFirst = "Roll the die first";
        public const string PickHorse = "Pick a horse";
        public const string NoMove = "No move";
        public const string RollAgain = "Roll again!";
        public const string ThreeInARow = "3 in a row: lost";
        public const string Captured = "Sent back!";
        public const string Home = "Home!";
        public const string NextRound = "Next round";
        public const string RoundTie = "Nobody wins this round";
        public const string NotYourTurn = "Wait for your turn";
        public const string NoMatch = "That card does not match the pile";
        public const string LastCard = "Last card!";
        public const string NextUp = "Next up";
        public const string TapAgain = "Tap again to place";
        public const string FiveShout = "Five!";
        public const string RowDraw = "Nobody can make five: a draw";
        public const string InviteTitle = "Play Board Box with me";
        public const string JoinRoom = "Join";
        public const string SaveProfile = "Save";
        public const string LeaveTitle = "Leave the room?";
        public const string LeaveText = "Your seat is freed for someone else.";
        public const string ForgetTitle = "Forget me?";
        public const string ForgetText = "This clears your name, avatar and settings from this device.";
        public const string Forgotten = "Forgotten. You start fresh next time.";

        public static readonly string[] QuickPhrases =
        {
            "Hi!", "Good game!", "Your turn!", "Nice move!", "Oops!", "Hurry up!", "Thanks!", "Sorry!", "Well played!", "One more?", "Be right back", "Wait for me!"
        };

        /// <summary>The emotes' picture names. They follow the phrases in quick chat numbers.</summary>
        public static readonly string[] Emotes =
        {
            "laugh", "wow", "cool", "cry", "angry", "love", "clap", "think", "party", "sleep", "thumbs-up", "thumbs-down"
        };

        /// <summary>The quick chat number the Last card button sends.</summary>
        public static int LastCardQuick => QuickPhrases.Length + Emotes.Length;

        public static readonly string[] Avatars =
        {
            "fox", "cat", "dog", "panda", "owl", "frog", "bear", "rabbit", "turtle", "duck", "elephant", "tiger",
            "lion", "koala", "monkey", "pig", "cow", "chicken", "penguin", "wolf", "mouse", "hamster", "octopus", "hedgehog"
        };

        public static readonly string[] NameAdjectives = { "Lucky", "Sleepy", "Brave", "Clever", "Jolly", "Quiet", "Speedy", "Sunny" };

        public static string GameName(BoardGame game) => game switch
        {
            BoardGame.HomeStretch => "Home Stretch",
            BoardGame.BillionStreet => "Billion Street",
            BoardGame.FiveInARow => "Five in a Row",
            _ => "Last Card"
        };

        public static string GameLine(BoardGame game) => game switch
        {
            BoardGame.HomeStretch => "2 to 4 players, 15 to 35 min",
            BoardGame.BillionStreet => "2 to 4 players, 20 to 30 min",
            BoardGame.FiveInARow => "2 to 8 players, 5 to 15 min",
            _ => "2 to 8 players, 5 to 15 min"
        };

        /// <summary>The emote for a quick chat number, or null when it is a phrase.</summary>
        public static string EmoteOf(int quick)
        {
            int emote = quick - QuickPhrases.Length;
            return emote >= 0 && emote < Emotes.Length ? Emotes[emote] : null;
        }

        /// <summary>What a chat line says. Empty for emotes.</summary>
        public static string LineOf(RoomMessage message) => message.Kind switch
        {
            RoomMessageKind.Hidden => MessageHidden,
            RoomMessageKind.Quick when message.Quick >= 0 && message.Quick < QuickPhrases.Length => QuickPhrases[message.Quick],
            RoomMessageKind.Quick when message.Quick == LastCardQuick => LastCard,
            RoomMessageKind.Quick => string.Empty,
            _ => message.Text
        };

        public static string Notice(ChatNotice notice) => notice switch
        {
            ChatNotice.TooFast => "Slow down a little",
            ChatNotice.Shortened => "Your message was too long, so it was cut",
            _ => "Answer the age question to chat"
        };

        public static string Problem(VoiceProblem problem) => problem switch
        {
            VoiceProblem.NoMicrophone => "Board Box needs the microphone for voice. You can still listen.",
            VoiceProblem.Full => "Voice is full: 8 people can talk at once",
            VoiceProblem.NotSetUp => "Voice is not set up on this server. Chat still works.",
            VoiceProblem.ClosedThisMonth => "Voice is closed for the rest of this month. Chat still works.",
            VoiceProblem.NotSupported => "Voice only works in the browser version",
            VoiceProblem.NeedsAge => "Answer the age question to use voice",
            _ => "Voice isn't working right now. Chat still works."
        };

        public static string Ended(RoomEnd reason) => reason switch
        {
            RoomEnd.OpenedElsewhere => "You opened this room in another tab or window.",
            RoomEnd.Kicked => "The host removed you. You can come back in 10 minutes.",
            RoomEnd.Full => "This room is full.",
            RoomEnd.Locked => "The host locked this room.",
            RoomEnd.SignIn => "Your sign-in did not work. Refresh the page and try again.",
            _ => "Something went wrong with the connection. Join again with the room code."
        };

        public static string CopyFailed(string text) => "Your browser did not allow copying: " + text;
        public static string Draw(int cards) => cards > 0 ? "Draw " + cards : "Draw";
        public static string Drew(int cards) => "+" + cards;
        public static string Answer(int cards) => "Stack or draw " + cards;
        public static string MustDraw(int cards) => "You draw " + cards;
        public static string TurnOf(string name, int cards) => name + "'s turn, +" + cards;
        public static string ChallengeText(string name, int cards, int wrong) =>
            name + " played a Wild Draw Four. If they could have played the colour, they draw " + cards + ". If not, you draw " + wrong + ".";
        public static string ChallengeWon(string name, int cards) => name + " was bluffing and draws " + cards;
        public static string ChallengeLost(string name, int cards) => "No bluff: " + name + " draws " + cards;
        public static string RoundWon(string name, bool isYou, int points) => (isYou ? "You win" : name + " wins") + " the round: " + Points(points);
        public static string Points(int points) => points == 1 ? "1 point" : points + " points";
        public static string CannotLeave(bool isVietnamese, bool isStartTaken) =>
            isStartTaken ? "Your start square is taken" : isVietnamese ? "It needs a 1 or a 6 to leave" : "It needs a 6 to leave";
        public static string CannotUse(int roll) => "That horse can't use a " + roll;

        /// <summary>Where a horse is, for the horse bar.</summary>
        public static string HorsePlace(int step) => step switch
        {
            HomeStretchBoard.Stable => "Stable",
            HomeStretchBoard.Home => "Home",
            HomeStretchBoard.Gate => "Gate",
            > HomeStretchBoard.Gate => "H" + (step - HomeStretchBoard.Gate),
            _ => step + "/" + HomeStretchBoard.Gate
        };
        public static string RaceResult(int home, int captures) => home + " home, " + (captures == 1 ? "1 capture" : captures + " captures");
        public static string GameWon(string name, bool isYou) => (isYou ? "You win" : name + " wins") + " this game";
        public static string GamesWon(int games) => games == 1 ? "1 game won" : games + " games won";

        /// <param name="ahead">How many people in the queue play before you.</param>
        public static string QueuePlace(int ahead) => ahead == 0 ? "You play next" : ahead == 1 ? "1 player before you" : ahead + " players before you";
        public static string TurnOf(string name) => name + "'s turn";
        public static string PlayerCount(int here, int seats) => here + " of " + seats;
        public static string Cards(int count) => count == 1 ? "1 card" : count + " cards";
        public static string Wins(string name, bool isYou) => isYou ? "You win!" : name + " wins!";
        public const string Tie = "It's a tie!";
    }
}
