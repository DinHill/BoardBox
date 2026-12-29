using BaseGame.Core;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.FullMoon;
using BaseGame.Rules.HomeStretch;
using BaseGame.Rules.LastCard;
using BaseGame.Rules.ShortFuse;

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
        public const string JoinVoice = "Join voice";
        public const string Joining = "Joining...";
        public const string MicOn = "Mic on";
        public const string Muted = "Muted";
        public const string You = "You";
        public const string NobodyHere = "Nobody else is here yet. Send a friend the link and talk here.";
        public const string OpenToRead = "New message. Open the chat to read it";
        public const string SayHi = "No messages yet. Say hi!";
        public const string ChatKey = "T opens and closes the chat";
        public const string VoiceLeft = "You left voice";
        public const string TapToHear = "Tap anywhere to hear voice";
        public const string ChatReconnecting = "Chat is reconnecting...";
        public const string LostConnection = "Connection lost. Trying again...";
        public const string ServiceUnavailable = "We can't reach the room service. Check your connection or try again in a minute.";
        public const string HoldVoice = "You're in voice. Hold V to talk.";
        public const string Connected = "Connected again";
        public const string GameEnded = "The game ended while you were away";
        public const string ChatAsleep = "The village sleeps: no chat until morning";
        public const string ProtectedLastNight = "Last protected";
        public const string BotPlays = "A bot plays";
        public const string SaidAlready = "You already said that today";
        public const string MessageHidden = "Message hidden";
        public const string AgeTitle = "What year were you born?";
        public const string AgeText = "This decides which kinds of chat you can use. The year itself is never sent or saved.";
        public const string AgeUnder13 = "You can use quick chat and emotes";
        public const string OnlyHost = "Only the host can do that";
        public const string LeftTable = "Left";
        public const string Ready = "I'm ready";
        public const string NotReady = "I'm not ready";
        public const string HostAway = "Host away?";
        public const string Start = "Start";
        public const string Wait = "Wait";
        public const string MakeHost = "Make host";
        public const string YouAreHost = "You are the host now";
        public const string StillThere = "Are you still there?";
        public const string ImHere = "I'm here";
        public const string InviteFriends = "Invite friends";
        public const string InviteText = "The link is copied: paste it in a chat. A phone can also scan this.";
        public const string ScanText = "Scan this with a phone, or type the code.";
        public const string CameBack = "Back";
        public const string Rematch = "Rematch";
        public const string YouWatch = "You are watching. You can play in the next game";
        public const string ChangeGame = "Change game";
        public const string HostEnded = "The host ended the game";
        public const string OtherVersion = "Not everyone has the same version of the game. If something looks wrong, reload the page";
        public const string Scores = "Scores";
        public const string BackToRoom = "Back to the room";
        public const string KeepPlaying = "Keep playing";
        public const string EndForAll = "End game for all";
        public const string PlayTogether = "Go back to the room to start a game together.";
        public const string RoomEnded = "You're out of the room";
        public const string VoiceMuted = "You're muted";
        public const string VoiceUnmuted = "Your microphone is on";
        public const string CodeCopied = "Room code copied";
        public const string LinkCopied = "Invite link copied";
        public const string CreateRoom = "Create room";
        public const string NoRoomTitle = "No room with that code";
        public const string NoRoom = "No room with that code. Check the letters and try again.";
        public const string TableFull = "The table is full";
        public const string YourTurn = "Your turn";
        public const string TimeOver = "Time's up. The game moved for you";
        public const string PickColour = "Pick a colour";
        public const string PickSwap = "Swap with who?";
        public const string PlayIt = "Play it";
        public const string KeepIt = "Keep it";
        public const string DrewCard = "You drew a card that fits";
        public const string PlayTwo = "You have two of these";
        public const string BothCards = "Play both";
        public const string OneCard = "Play one";
        public const string Back = "Back";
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
        public const string OnlyStack = "Only a card that draws helps now, or draw";
        public const string TapToRaise = "Tap it again to play";
        public const string NoMatch = "That card does not match the pile";
        public const string LastCard = "Last card!";
        public const string NextUp = "Next up";
        public const string TapAgain = "Tap again to place";
        public const string FiveShout = "Five!";
        public const string RowDraw = "A draw";
        public const string RowDrawWhy = "Nobody can make five any more";
        public const string NoWay = "No Way";
        public const string NoWayShout = "No Way!";
        public const string YesWayShout = "Yes Way!";
        public const string StopIt = "Stop it?";
        public const string AnyoneStops = "Who stops it?";
        public const string Stopped = "Stopped";
        public const string Picked = "Picked!";
        public const string Peeks = "Peeking";
        public const string UhOh = "Uh-oh!";
        public const string Firecracker = "A Firecracker!";
        public const string BoomShout = "Boom!";
        public const string SavedShout = "Splash!";
        public const string Saved = "Saved";
        public const string Hidden = "Hidden";
        public const string Out = "Out";
        public const string LastStanding = "Last one standing";
        public const string TakeFrom = "From who?";
        public const string PickHelped = "Who gets a card?";
        public const string BucketWaits = "It works by itself when you draw a Firecracker";
        public const string NoWayWaits = "Play it right after somebody's card";
        public const string NeedsPair = "You need two of the same";
        public const string TapToPlay = "Tap again to play";
        public const string TapToGive = "Tap again to give";
        public const string WindowIsYours = "Wait a moment: somebody may stop your card";
        public const string PeekText = "Read left to right, starting at the top.";
        public const string GotIt = "Got it";
        public const string HideTitle = "Hide the Firecracker";
        public const string HideText = "Nobody sees where you put it.";
        public const string HideIt = "Hide it";
        public const string Top = "Top";
        public const string Middle = "Middle";
        public const string Bottom = "Bottom";
        public const string Awoo = "Awooo!";
        public const string VoteShout = "Vote!";
        public const string Voted = "Voted";
        public const string Skip = "Skip";
        public const string WantsVote = "Ready to vote";
        public const string NotWolf = "Not a wolf";
        public const string WolvesOnly = " (wolves)";
        public const string GhostsOnly = " (ghosts)";
        public const string InviteTitle = "Play Board Box with me";
        public const string JoinRoom = "Join";
        public const string WatchRoom = "Watch";
        public const string HiddenByLock = "Hidden while locked. Unlock to let friends join.";
        public const string HiddenByCapacity = "Hidden while full. Remove a bot or free a seat.";
        public const string BrowseRooms = "Browse rooms";
        public const string RefreshRooms = "Refresh";
        public const string NoListedRooms = "No open rooms yet";
        public const string EmptyRoomHint = "Create a room or join with a code from Home.";
        public const string RoomAccess = "Who can join?";
        public const string RoomPrivacy = "Private rooms require a code or link. In a public room, anyone can see your name and avatar, join and chat.";
        public const string ListRoom = "Create public";
        public const string PrivateRoom = "Create private";
        public const string CreateNewRoom = "Create room";
        public const string LookingForRooms = "Looking for open rooms...";
        public const string NoOpenRooms = "No open rooms for this game right now.";
        public const string NoRoomList = "The room list is not available right now. You can still create a room or join with a code.";
        public const string OtherGames = "Other games";
        public const string ShowInList = "Show in room list";
        public static string WhoCanJoin(bool isListed) => isListed ? "Anyone can join, chat and talk" : "Only people with your link or code can join";
        public const string SaveProfile = "Save";
        public const string Continue = "Continue";
        public const string YearExample = "Year";
        public const string LeaveTitle = "Leave the room?";
        public const string LeaveText = "Your seat is freed for someone else.";
        public static string LeaveTable(string code) => "A bot plays for you. Come back with the code " + code + " to take your seat again.";
        public const string LeaveBots = "Leaving ends your game against the bots.";
        public const string LeaveEmpty = "Nobody else is here. The room code works for 10 more minutes.";
        public const string ForgetTitle = "Forget me?";
        public const string ForgetText = "This clears your name, avatar, age answer and settings, and forgets the rooms in this tab.";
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
            BoardGame.ShortFuse => "Short Fuse",
            BoardGame.FullMoon => "Full Moon",
            _ => "Last Card"
        };

        public static string RoleName(MoonRole role) => role switch
        {
            MoonRole.Wolf => "Wolf",
            MoonRole.Seer => "Seer",
            MoonRole.Guard => "Guard",
            MoonRole.Witch => "Witch",
            MoonRole.Hunter => "Hunter",
            MoonRole.Cupid => "Cupid",
            MoonRole.Villager => "Villager",
            _ => string.Empty
        };

        public static string MoonTitle(MoonPhase phase, int day) => phase switch
        {
            MoonPhase.Match => "Cupid",
            MoonPhase.Potions => "Witch",
            MoonPhase.Shot => "Last shot",
            MoonPhase.Night => "Night " + day,
            MoonPhase.Morning => "Morning",
            MoonPhase.Talk => "Day " + day,
            MoonPhase.Vote => "Vote",
            MoonPhase.Verdict => "Votes",
            _ => "Full Moon"
        };

        /// <summary>Behind a name in the chat, when not everyone can read the line.</summary>
        public static string GroupOf(ChatGroup group) => group == ChatGroup.Wolves ? WolvesOnly : group == ChatGroup.Ghosts ? GhostsOnly : string.Empty;

        /// <summary>Over the chat, when not everyone can read you now. Empty when everyone can.</summary>
        public static string OnlyFor(ChatGroup group) => group == ChatGroup.Wolves ? "Only the wolves can read you now"
            : group == ChatGroup.Ghosts ? "Only players who are out can read you" : string.Empty;

        /// <summary>The line in the text field was meant for fewer people than would read it now.</summary>
        public static string SendAgain(ChatGroup readers) => readers == ChatGroup.Ghosts ? "Only players who are out will read this now. Send again?"
            : "Everyone will read this now. Send again?";

        public static string CheckThem(string name) => "Tap " + name + " again to find out";

        /// <summary>What happens now, or what there is for you to do.</summary>
        /// <param name="nameOf">The name of a seat, "You" for your own.</param>
        public static string MoonNews(MoonView view, System.Func<int, string> nameOf)
        {
            switch (view.Phase)
            {
                case MoonPhase.Roles: return view.IsWatching ? "You are watching this game" : RoleText(view.YourRole);
                case MoonPhase.Match:
                    if (view.YourRole != MoonRole.Cupid) return "Cupid is choosing two lovers";
                    return view.lovers.Length switch
                    {
                        0 => "Tap two different players to link their lives. You may pick yourself.",
                        1 => "Pick a second lover. First pick — " + nameOf(view.lovers[0]),
                        _ => "The lovers are linked"
                    };
                case MoonPhase.Potions:
                    if (!view.IsAlive || view.YourRole != MoonRole.Witch) return "The village sleeps while the Witch decides";
                    string attack = view.victim >= 0 ? "Attacked — " + nameOf(view.victim) + ". " : "";
                    string poison = view.canPoison ? "Tap to poison, or wait." : view.YourPick >= 0 ? "Poisoned " + nameOf(view.YourPick) : "Poison used.";
                    return attack + (view.canHeal ? "Heal to save. " : "") + poison;
                case MoonPhase.Shot:
                    return view.YourRole != MoonRole.Hunter ? "The Hunter has one last shot"
                        : view.YourPick >= 0 ? "Shot chosen" : "Tap a player to shoot. Time out and the shot is random.";
                case MoonPhase.Night: return (view.partner >= 0 && view.IsAlive ? "Partner — " + nameOf(view.partner) + ". " : "") + NightLine(view, nameOf);
                case MoonPhase.Morning or MoonPhase.Verdict when view.fallen.Length > 1:
                    return "Out — " + string.Join(", ", System.Array.ConvertAll(view.fallen, seat => nameOf(seat)));
                case MoonPhase.Morning:
                    return view.@out < 0 ? "Everyone is still here" : IsOut(view, nameOf) + " attacked in the night";
                case MoonPhase.Talk:
                    return view.IsAlive ? "Who is a wolf? Tap a player to say something about them" : "The village is talking. You can listen";
                case MoonPhase.Vote:
                    if (!view.IsAlive) return "The village is voting";
                    return view.YourPick == MoonGame.None ? "Who has to go? Tap a player, or Skip"
                        : view.YourPick == MoonGame.Skip ? "You voted to skip" : "You voted for " + nameOf(view.YourPick);
                case MoonPhase.Verdict:
                    return view.@out < 0 ? "Nobody has to go" : IsOut(view, nameOf) + " sent away";
                default: return TeamWins(view.winner);
            }
        }

        private static string IsOut(MoonView view, System.Func<int, string> nameOf) => nameOf(view.@out) + (view.@out == view.you ? " were" : " was");

        private static string RoleText(MoonRole role) => role switch
        {
            MoonRole.Wolf => "You hunt at night. Don't get caught by day",
            MoonRole.Seer => "Every night you find out about one player",
            MoonRole.Guard => "Every night you protect one player",
            MoonRole.Witch => "One heal and one poison. You can use both in a single night.",
            MoonRole.Hunter => "When you go out, take one living player with you.",
            MoonRole.Cupid => "Link two lives. If one goes out, both do.",
            _ => "Find the wolves, and vote them out"
        };

        private static string NightLine(MoonView view, System.Func<int, string> nameOf)
        {
            if (view.IsWatching) return "The village sleeps";
            if (!view.IsAlive) return "You're out. Only the others who are out can hear you";
            int pick = view.YourPick;
            switch (view.YourRole)
            {
                case MoonRole.Wolf:
                    return view.quiet ? view.game.Length > 0 ? "No attack tonight. Only the wolves can chat now" : "No attack in the first night" : pick < 0 ? "Who do the wolves attack?" : "You attack " + nameOf(pick);
                case MoonRole.Seer:
                    return pick < 0 ? "Who do you want to know about?" : nameOf(pick) + (view.players[pick].found == "wolf" ? " is a wolf!" : " is not a wolf");
                case MoonRole.Guard:
                    return pick < 0 ? "Who do you protect?" : pick == view.you ? "You protect yourself" : "You protect " + nameOf(pick);
                default: return "You sleep. Morning comes soon";
            }
        }

        public static string TeamWins(string winner) => winner switch
        {
            "wolves" => "The wolves win!",
            "lovers" => "The lovers win!",
            "draw" => "Nobody survived",
            _ => "The village wins!"
        };
        public static string Votes(int votes) => votes == 1 ? "1 vote" : votes + " votes";
        public static string Hunted(int wolves) => wolves == 1 ? "Attacked" : "Attacked by " + wolves;
        public static string Clock(int seconds) => seconds / 60 + ":" + (seconds % 60).ToString("00");

        public static string AboutButton(MoonLine line) => line switch
        {
            MoonLine.Suspect => "I suspect them",
            MoonLine.Trust => "I trust them",
            MoonLine.Wolf => "I checked: a wolf",
            _ => "I checked: not a wolf"
        };

        /// <summary>For the bubble over a player.</summary>
        public static string SaidShort(MoonLine line, string about) => line switch
        {
            MoonLine.Suspect => about + "?!",
            MoonLine.Trust => "Trusts " + (about == "You" ? "you" : about),
            MoonLine.Seer => "I'm the seer",
            MoonLine.Wolf => about + ": wolf!",
            MoonLine.Clear => about + ": no wolf",
            _ => "Let's skip"
        };

        public static string SaidLong(MoonLine line, string about)
        {
            string them = about == "You" ? "you" : about;
            return line switch
            {
                MoonLine.Suspect => "I suspect " + them,
                MoonLine.Trust => "I trust " + them,
                MoonLine.Seer => "I'm the seer",
                MoonLine.Wolf => "I checked " + them + ": a wolf!",
                MoonLine.Clear => "I checked " + them + ": not a wolf",
                _ => "Let's skip the vote"
            };
        }

        public static string FuseName(FuseCard card) => card switch
        {
            FuseCard.Firecracker => "Firecracker",
            FuseCard.WaterBucket => "Water Bucket",
            FuseCard.PassTheBox => "Pass the Box",
            FuseCard.Tiptoe => "Tiptoe",
            FuseCard.Shake => "Shake",
            FuseCard.Peek => "Peek",
            FuseCard.Gimme => "Gimme",
            FuseCard.NoWay => "No Way",
            FuseCard.Cookie => "Cookie",
            FuseCard.Popcorn => "Popcorn",
            FuseCard.IceCream => "Ice Cream",
            FuseCard.Pizza => "Pizza",
            _ => "Burger"
        };

        /// <summary>What a Short Fuse card does, in one line.</summary>
        public static string FuseLine(FuseCard card, ShortFuseConfig rules) => card switch
        {
            FuseCard.Firecracker => "You are out, unless you have a Water Bucket",
            FuseCard.WaterBucket => "Saves you from a Firecracker",
            FuseCard.PassTheBox => "No draw. The next player takes " + rules.BoxTurns + " turns",
            FuseCard.Tiptoe => "End your turn without drawing",
            FuseCard.Shake => "Shuffle the deck",
            FuseCard.Peek => "See the next " + rules.PeekCount + " cards",
            FuseCard.Gimme => "A player gives you a card",
            FuseCard.NoWay => "Stops somebody's card, if you are quick",
            _ => "Two the same: take a random card"
        };

        public static string VotedFor(string name) => "You voted for " + name;
        public static string FuseShout(FuseCard card) => FuseName(card) + "!";
        public static string Turns(int turns) => turns + " turns";
        public static string YourTurns(int turns) => "Your turn, " + turns + " to go";
        public static string GiveTo(string name) => "Give " + name + " a card";
        public static string Gives(string name) => name + " picks a card";
        public static string Lost(string name, FuseCard card) => name + " got your " + FuseName(card);
        public static string GhostGift(string name, bool isYou) => "The ghosts gave " + (isYou ? "you" : name) + " a card";
        public static string PeekTitle(int cards) => cards == 1 ? "The last card" : "The next " + cards + " cards";
        public static string CardsAbove(int cards) => cards == 0 ? "It is the next card" : Cards(cards) + " on top of it";

        public static string RoomLine(BoardGame game, int taken, int seats, bool isPlaying) =>
            string.Format(isPlaying ? "{0}, {1} of {2}, playing now" : "{0}, {1} of {2}, waiting", GameName(game), taken, seats);

        public static string GameLine(BoardGame game) => game switch
        {
            BoardGame.HomeStretch => "2 to 4 players, 15 to 35 min",
            BoardGame.BillionStreet => "2 to 4 players, 20 to 30 min",
            BoardGame.FiveInARow => "2 to 8 players, 5 to 15 min",
            BoardGame.ShortFuse => "2 to 6 players, 5 to 10 min",
            BoardGame.FullMoon => "5 to 8 players, 5 to 10 min",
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
            ChatNotice.SeatTaken => "That seat is no longer available. Pick another empty seat.",
            ChatNotice.PrivateDeal => "This game has private cards. Wait in the room for the next round.",
            ChatNotice.Spectators => "Only ten people can watch. Free a seat or wait for players to get ready.",
            ChatNotice.TooFast => "Slow down a little",
            ChatNotice.Night => "The village sleeps. You can talk in the morning",
            ChatNotice.TooLate => "The night was over, so that was not sent",
            ChatNotice.NeedsPeople => "Full Moon needs 5 players. Fill the empty seats with bots",
            ChatNotice.HostAsked => "The host was asked. Without an answer in a few seconds, you become the host",
            ChatNotice.HostIsHere => "The host is still here",
            ChatNotice.Shortened => "Your message was too long, so it was cut",
            _ => "Answer the age question to chat"
        };

        public static string Problem(VoiceProblem problem) => problem switch
        {
            VoiceProblem.NoMicrophone => "No microphone, so you can only listen. Allow it in your phone or browser settings, or open the link in Chrome or Safari",
            VoiceProblem.Full => "Voice is full. Up to 8 people can talk at once. Chat still works.",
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
            RoomEnd.Full => "This room is full. Try again when someone leaves.",
            RoomEnd.CodeTaken => "Couldn't reserve a new room code. Please create a room again.",
            RoomEnd.Locked => "Ask the host to unlock this room, then try again.",
            RoomEnd.BadMessage => "The server could not read a game message. Reload the page and try again.",
            RoomEnd.StaleListing => "That room is no longer available. The list has been refreshed.",
            RoomEnd.NoRoom => "No room with that code. Check the letters or ask for a new link. Empty rooms close after 10 minutes.",
            RoomEnd.SignIn => "Your sign-in did not work. Refresh the page and try again.",
            _ => "We couldn't connect to the room. Check your connection or try again in a minute."
        };

        public static string CopyFailed(string text) => "Your browser did not allow copying: " + text;
        public static string Draw(int cards) => cards > 0 ? "Draw " + cards : "Draw";
        public static string Drew(int cards) => "+" + cards;
        public static string Answer(int cards) => "Stack or draw " + cards;
        public static string MustDraw(int cards) => "You draw " + cards;
        public static string TurnOf(string name, int cards) => name + "'s turn, +" + cards;

        /// <param name="colour">The colour that counted before the card.</param>
        public static string ChallengeText(string name, CardColour colour, int cards, int wrong) =>
            name + " played a Wild Draw Four on " + ColourName(colour) + ". If they also had a " + ColourName(colour) + " card, they draw " + cards + ". If not, you draw " + wrong + ".";
        public static string ChallengeWon(string name, bool isYou, int cards) => isYou ? "You were bluffing and draw " + cards : name + " was bluffing and draws " + cards;
        public static string ChallengeLost(string name, bool isYou, int cards) => "No bluff: " + (isYou ? "you draw " : name + " draws ") + cards;
        public static string ColourName(CardColour colour) => colour switch
        {
            CardColour.Red => "red",
            CardColour.Blue => "blue",
            CardColour.Green => "green",
            CardColour.Yellow => "yellow",
            _ => "any colour"
        };
        public static string ColourShout(CardColour colour) => colour switch
        {
            CardColour.Red => "Red!",
            CardColour.Blue => "Blue!",
            CardColour.Green => "Green!",
            _ => "Yellow!"
        };
        public static string RoundWon(string name, bool isYou, int points) => (isYou ? "You win" : name + " wins") + " the round: " + Points(points);
        public static string Points(int points) => points == 1 ? "1 point" : points + " points";

        /// <summary>Why a horse cannot move.</summary>
        /// <param name="step">Where the horse is.</param>
        public static string HorseBlocked(HomeStretchBlock why, int roll, int step, bool isVietnamese) => why switch
        {
            HomeStretchBlock.NeedsBonus => isVietnamese ? "It needs a 1 or a 6 to leave" : "It needs a 6 to leave",
            HomeStretchBlock.StartTaken => "Your start square is taken",
            HomeStretchBlock.InTheWay => "Another horse is in the way",
            HomeStretchBlock.TooFar => "A " + roll + " is too far for that horse",
            HomeStretchBlock.NeedsNextNumber => "That horse needs a " + (step - HomeStretchBoard.Gate + 1),
            HomeStretchBlock.AlreadyHome => "That horse is home",
            _ => "That horse can't use a " + roll
        };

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
        public static string GameWon(string name, bool isYou) => isYou ? "You win!" : name + " wins";
        public static string GamesWon(int games) => games == 1 ? "1 game won" : games + " games won";

        /// <param name="ahead">How many people in the queue play before you.</param>
        public static string QueuePlace(int ahead) => ahead == 0 ? "You play next" : ahead == 1 ? "1 player before you" : ahead + " players before you";
        public static string TurnOf(string name) => name + "'s turn";
        public static string IsHostNow(string name) => name + " is the host now";
        public static string StartWithout(System.Collections.Generic.IReadOnlyList<DraftPlayer> people) =>
            people.Count == 1 ? "Start without " + people[0].Name + "?" : "Start without " + people.Count + " players?";
        public const string StartWithoutText = "They are not ready. They can watch, and play in the next game.";
        public static string HostAsked(string name, int seconds) => name + " wants to play. Without an answer in " + seconds + " seconds, they become the host.";
        public static string WaitForHost(string host) => "Waiting for " + host + " to start";
        public static string FriendIsHere(string name) => name + " is here";
        public static string PlayerCount(int here, int seats) => here + " of " + seats;
        public static string Cards(int count) => count == 1 ? "1 card" : count + " cards";
        public static string Wins(string name, bool isYou) => isYou ? "You win!" : name + " wins!";
        public const string Tie = "It's a tie!";
    }
}
