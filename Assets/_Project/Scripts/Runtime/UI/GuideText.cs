using System.Collections.Generic;
using BaseGame.Data;
using BaseGame.Gameplay.Draft;
using BaseGame.Rules.BillionStreet;

namespace BaseGame.UI
{
    /// <summary>The picture next to a step of a guide. <see cref="GuidePanel"/> makes it from the game's own pieces.</summary>
    public enum GuidePicture
    {
        CardSeven, CardBack, CardSkip, CardWild, CardOne, Tap,
        Die, Horse, DieSix, Sent, Star, Home,
        Dice, Buy, Build, Coin, Swap, Trophy,
        Cross, Five, Blocked, Warning,
        Firecracker, Bucket, Tiptoe, Peek, NoWay,
        Role, Moon, Seer, Guard, Talk, Vote, Witch, Hunter, Cupid
    }

    /// <summary>One step of a guide: a picture, a few words and a line.</summary>
    public readonly struct GuideStep
    {
        public GuideStep(GuidePicture picture, string title, string text)
        {
            Picture = picture;
            Title = title;
            Text = text;
        }

        public GuidePicture Picture { get; }
        public string Title { get; }
        public string Text { get; }
    }

    /// <summary>
    /// How to play, in the words players read: the goal and the steps of every game, and a line for every room setting.
    /// Every guide fits on one screen, so it leaves out what the table itself explains.
    /// </summary>
    public static class GuideText
    {
        public const string Title = "How to play";
        public const string InThisRoom = "In this room";
        public const string NewHere = "New here?";
        public const string Hint = "First time? The ? at the top explains the game";
        public const string Open = "How to play";

        public static string Goal(BoardGame game) => game switch
        {
            BoardGame.HomeStretch => "Race all your horses round the board and bring them home first.",
            BoardGame.BillionStreet => "Buy cities, collect rent and be the richest at the end.",
            BoardGame.FiveInARow => "Be the first to get five of your marks in a row.",
            BoardGame.ShortFuse => "Don't draw a Firecracker. The last player left wins.",
            BoardGame.FullMoon => "The village wins when every wolf is out. The wolves win when they are as many as the others.",
            _ => "Be the first to play all your cards."
        };

        /// <summary>The steps of a game.</summary>
        /// <param name="room">The room whose settings count, or null for the usual ones.</param>
        public static List<GuideStep> Steps(BoardGame game, GameNumbers numbers, DraftRoom room = null)
        {
            DraftRoom settings = room != null && room.Game == game ? room : UsualRoom(game);
            return game switch
            {
                BoardGame.HomeStretch => HomeStretch(numbers, settings),
                BoardGame.BillionStreet => BillionStreet(numbers, settings),
                BoardGame.FiveInARow => FiveInARow(settings),
                BoardGame.ShortFuse => ShortFuse(numbers),
                BoardGame.FullMoon => FullMoon(settings),
                _ => LastCard(numbers)
            };
        }

        /// <summary>What a room setting does, as it is set now.</summary>
        public static string About(DraftOption option, BoardGame game, GameNumbers numbers)
        {
            int picked = option.Selected;
            switch (option.Label)
            {
                case RoomOptions.TurnSpeed:
                    var speed = (TurnSpeed)picked;
                    int seconds = numbers.TurnSeconds(game, speed);
                    if (seconds == 0) return "No timer: the game waits for everyone.";
                    return seconds + " seconds a turn" + (game == BoardGame.BillionStreet ? ", and " + numbers.ReserveSeconds(speed) + " extra once a game." : ".");
                case RoomOptions.GameLength: return picked == 0 ? "The first to play all their cards wins." : "More rounds, until somebody has " + numbers.Cards.RaceTarget + " points.";
                case RoomOptions.Stacking: return "Answer a +2 with a +2, or a +4 with a +4. Whoever can't draws them all.";
                case RoomOptions.Mix: return "+2 and +4 also go on each other. Needs Stacking.";
                case RoomOptions.DoublePlay: return "Play two cards at once when they are exactly the same.";
                case RoomOptions.DrawUntilPlay: return "Keep drawing until you get a card that fits.";
                case RoomOptions.SevenZero: return "A 7 swaps your hand with somebody. A 0 passes every hand on.";
                case RoomOptions.JumpIn: return "Play a card that is exactly like the top one, even out of turn.";
                case RoomOptions.NoChallenge: return "Nobody can call a +4 a bluff.";
                case RoomOptions.Dice: return picked == 0 ? "One roll, one move." : "Use each die once, in either order, on one or two horses.";
                case RoomOptions.RuleSet: return picked == 0 ? "Stars and starts are safe. Finish on an exact roll." : "No passing or safe squares. Stop on the gate before climbing.";
                case RoomOptions.Horses: return picked == 0 ? "The full race." : "A shorter race. Default for Vietnamese games with three or four players.";
                case RoomOptions.ExtraAfterCapture: return "Roll again after you send a horse back.";
                case RoomOptions.ExtraAfterHome: return "Roll again when a horse gets home.";
                case RoomOptions.AutoMove: return "Moves automatically only when both die and horse are unambiguous.";
                case RoomOptions.Match:
                    BillionStreetConfig street = numbers.Street(picked == 1);
                    return "The richest wins after " + street.RoundCap + " rounds" + (street.TimeCap > 0f ? " or " + (int)(street.TimeCap / 60f) + " minutes." : ".");
                case RoomOptions.WinBySide: return "Own every city and the resort on one side of the board to win at once.";
                case RoomOptions.WinByGroups: return "Own every city of any " + numbers.Street(false).GroupsToWin + " colours to win at once.";
                case RoomOptions.WinByResorts: return "Own all " + numbers.Street(false).ResortRents.Count + " resorts to win at once.";
                case RoomOptions.Trading: return "Classic only. Tap a name before rolling to propose one trade per turn.";
                case RoomOptions.Auctions: return "Bid for unbought properties. Each bid restarts the clock.";
                case RoomOptions.Buyouts: return "After paying rent, you can buy the city unless it has a landmark.";
                case RoomOptions.WinsNeeded: return picked == 0 ? "One win decides the match." : "The first to win " + (picked + 1) + " games wins the match.";
                case RoomOptions.BotLevel: return picked == 0 ? "They make mistakes." : picked == 1 ? "They block you, and never miss a win." : "They plan several moves ahead.";
                case RoomOptions.BlockedEnds: return "Exactly five does not win with the other player's marks at both ends.";
                case RoomOptions.Swap2: return "After X, O, X, the other player chooses a side or adds two marks.";
                case RoomOptions.Ghosts: return "Players who are out vote on who gets a card.";
                case RoomOptions.Seer: return "Checks one player each night. Adds a second wolf at 6+ players.";
                case RoomOptions.Guard: return "Protects one player each night. Must switch targets.";
                case RoomOptions.Witch: return "One heal and one poison per game. Can use both in one night.";
                case RoomOptions.Hunter: return "When out, takes one living player down with them.";
                case RoomOptions.Cupid: return "Links two lives. A mixed pair wins only as the last two.";
                case RoomOptions.TalkTime: return "How long the village can talk before every vote.";
                default: return string.Empty;
            }
        }

        /// <summary>The settings that count in a room, one line each. Switches that are off are left out.</summary>
        public static List<string> RoomLines(DraftRoom room, GameNumbers numbers)
        {
            var lines = new List<string>();
            foreach (DraftOption option in room.Options)
            {
                if (option.Choices == null && !option.IsOn) continue;
                string name = option.Choices == null ? option.Label : option.Label + ", " + option.Choices[option.Selected];
                lines.Add(name + ": " + About(option, room.Game, numbers));
            }
            return lines;
        }

        private static DraftRoom UsualRoom(BoardGame game)
        {
            var room = new DraftRoom();
            room.Open(string.Empty, string.Empty, string.Empty);
            room.SetGame(game);
            return room;
        }

        private static List<GuideStep> LastCard(GameNumbers numbers) => new List<GuideStep>
        {
            new GuideStep(GuidePicture.CardSeven, "Match the top card", "Play a card with the same colour, number or symbol. Cards that fit are lit."),
            new GuideStep(GuidePicture.CardBack, "Or draw one", "Tap the deck. If the new card fits, you can play it at once."),
            new GuideStep(GuidePicture.CardSkip, "Action cards", "Skip: the next player waits. Reverse: the other way round. +" + numbers.Cards.DrawTwo + ": the next player draws " + numbers.Cards.DrawTwo + "."),
            new GuideStep(GuidePicture.CardWild, "Wild cards", "They change the colour. A +" + numbers.Cards.WildDrawFour + " also makes the next player draw " + numbers.Cards.WildDrawFour + "."),
            new GuideStep(GuidePicture.CardOne, "Call Last card!", "Press the button when you have one card left. If somebody catches you first, you draw " + numbers.Cards.MissedCall + "."),
            new GuideStep(GuidePicture.Tap, "Play a card", "Tap it, or drag it onto the table. On a phone, a full hand needs a second tap.")
        };

        private static List<GuideStep> HomeStretch(GameNumbers numbers, DraftRoom room)
        {
            bool isVietnamese = room.Choice(RoomOptions.RuleSet) == 1;
            int horses = numbers.Horses(room.Choice(RoomOptions.Horses) == 1).Horses;
            int limit = numbers.Horses(false).BonusLimit;
            bool pair = room.Choice(RoomOptions.Dice) == 1;
            string lucky = pair ? (isVietnamese ? "doubles or 1 + 6" : "a 6 or doubles") : isVietnamese ? "a 1 or a 6" : "a 6";
            string bonus = pair && !isVietnamese ? "doubles" : lucky;
            var steps = new List<GuideStep>
            {
                new GuideStep(GuidePicture.Die, "Roll and move", pair ? "Tap a die, then a lit horse. Use the other die on the same horse or another. Each landing counts." : "Tap the die, then a lit horse. Hover to preview its path. Tap a name for the last ten rolls."),
                new GuideStep(GuidePicture.Horse, "Leave the stable", "You need " + lucky + " to bring a horse out."),
                new GuideStep(GuidePicture.DieSix, "Roll again", "After " + bonus + " you roll once more. The " + Nth(limit) + " one in a row is lost."),
                new GuideStep(GuidePicture.Sent, "Send them back", "Land exactly on another player's horse, and it goes back to its stable.")
            };
            if (isVietnamese)
            {
                steps.Add(new GuideStep(GuidePicture.Warning, "No passing", "A horse cannot jump over another one, not even your own."));
                steps.Add(new GuideStep(GuidePicture.Home, "Climb your column", "Stop exactly at your gate, then go up. Fill the top " + horses + " squares to win."));
            }
            else
            {
                steps.Add(new GuideStep(GuidePicture.Star, "Safe squares", "Nobody can send you back from a star or a start square."));
                steps.Add(new GuideStep(GuidePicture.Home, "Get home", "Go round once and up your own column. The last roll has to be exact."));
            }
            return steps;
        }

        private static List<GuideStep> BillionStreet(GameNumbers numbers, DraftRoom room)
        {
            BillionStreetConfig street = numbers.Street(room.Choice(RoomOptions.Match) == 1);
            var ways = new List<string>();
            if (room.IsOn(RoomOptions.WinBySide)) ways.Add("a whole side of the board");
            if (room.IsOn(RoomOptions.WinByGroups)) ways.Add("all cities of " + street.GroupsToWin + " colours");
            if (room.IsOn(RoomOptions.WinByResorts)) ways.Add("all " + street.ResortRents.Count + " resorts");
            var steps = new List<GuideStep>
            {
                new GuideStep(GuidePicture.Dice, "Roll and go round", "Doubles roll again. Passing Start pays " + street.Salary + "." +
                    (street.HasTrading && room.IsOn(RoomOptions.Trading) ? " Tap a name to trade before rolling. Bots decline." : "")),
                new GuideStep(GuidePicture.Buy, "Buy", "Buy an unowned city or resort when you land on it." +
                    (room.IsOn(RoomOptions.Auctions) ? " If you pass, the highest bid before time runs out wins." : "")),
                new GuideStep(GuidePicture.Build, "Build", "Add up to 3 houses to the city you stand on. With 3, come back for a landmark."),
                new GuideStep(GuidePicture.Coin, "Collect rent", "Whoever stops on your place pays you. More houses, more rent."),
                ways.Count > 0
                    ? new GuideStep(GuidePicture.Trophy, "Win at once", "Own " + Either(ways) + ".")
                    : new GuideStep(GuidePicture.Trophy, "The end", "After " + street.RoundCap + " rounds the richest player wins.")
            };
            if (room.IsOn(RoomOptions.Buyouts))
                steps.Insert(4, new GuideStep(GuidePicture.Swap, "Buy it from them", "After paying rent, you can buy that city for " + street.BuyoutRate + " times its worth. Landmarks stay."));
            return steps;
        }

        private static List<GuideStep> FiveInARow(DraftRoom room)
        {
            int wins = room.Choice(RoomOptions.WinsNeeded) + 1;
            var steps = new List<GuideStep>
            {
                room.IsOn(RoomOptions.Swap2)
                    ? new GuideStep(GuidePicture.Cross, "Swap2", "Place X, O, X. Your rival picks a side or adds O and X for you to choose. O goes next. A missed choice gives you X.")
                    : new GuideStep(GuidePicture.Cross, "Take turns", "The starting queue is shuffled in group games. The winner stays and the next challenger starts."),
                new GuideStep(GuidePicture.Five, "Make five", "Across, down or diagonal. Six or more wins too.")
            };
            if (room.IsOn(RoomOptions.BlockedEnds))
                steps.Add(new GuideStep(GuidePicture.Blocked, "Blocked at both ends", "Exactly five does not win with the other player's marks at both ends."));
            steps.Add(new GuideStep(GuidePicture.Warning, "Watch out for three", "Three in a row with free ends soon becomes five. Block it."));
            steps.Add(new GuideStep(GuidePicture.Tap, "Place a mark", "Tap twice or click once. At timeout you play the highlighted square if free. Otherwise a bot moves for you."));
            steps.Add(new GuideStep(GuidePicture.Trophy, "The match", (wins == 1 ? "One win decides it." : "The first to win " + wins + " games.") + " With more than two players, the winner stays and the next one plays."));
            return steps;
        }

        private static List<GuideStep> ShortFuse(GameNumbers numbers) => new List<GuideStep>
        {
            new GuideStep(GuidePicture.CardBack, "Your turn", "Play as many cards as you like, or none. Then draw one, and your turn is over."),
            new GuideStep(GuidePicture.Firecracker, "Firecracker", "Draw it and you are out, unless you have a Water Bucket."),
            new GuideStep(GuidePicture.Bucket, "Water Bucket", "It works by itself. Then you hide the Firecracker in the deck again."),
            new GuideStep(GuidePicture.Tiptoe, "Don't draw", "Tiptoe ends your turn. Pass the Box does too, and the next player takes " + numbers.Fuse.BoxTurns + " turns."),
            new GuideStep(GuidePicture.Peek, "Look and shuffle", "Peek shows the next " + numbers.Fuse.PeekCount + " cards. Shake shuffles them. Gimme gets you a card."),
            new GuideStep(GuidePicture.NoWay, "No Way and Snacks", "No Way stops a card if you are quick: " + numbers.StopSeconds + " seconds. Two of the same Snack take a card from somebody.")
        };

        private static List<GuideStep> FullMoon(DraftRoom room)
        {
            var steps = new List<GuideStep>
            {
                new GuideStep(GuidePicture.Role, "Your secret role", "Only you can see it. Wolves know each other."),
                new GuideStep(GuidePicture.Moon, "First round", !room.Deck.Seer
                    ? "One wolf. With 5 players, discuss and vote before the first attack. With 6 or more, the wolf attacks first."
                    : room.Deck.Guard && room.Deck.Witch
                        ? "The wolves can attack on the first night. There are two wolves at 6 or more players."
                        : "At 5 players the lone wolf can attack right away. At 6 or more, two wolves wait until the second night.")
            };
            if (room.IsOn(RoomOptions.Seer))
                steps.Add(new GuideStep(GuidePicture.Seer, "Seer", "Finds out whether one player is a wolf each night."));
            if (room.IsOn(RoomOptions.Guard))
                steps.Add(new GuideStep(GuidePicture.Guard, "Guard", "Protects one player every night. Must switch targets."));
            if (room.IsOn(RoomOptions.Cupid))
                steps.Add(new GuideStep(GuidePicture.Cupid, "Cupid", "Link two lives. Lovers cannot vote each other out. A wolf and a villager in love must be the last two alive."));
            if (room.IsOn(RoomOptions.Witch))
                steps.Add(new GuideStep(GuidePicture.Witch, "Witch", "Save the wolves' target or poison a player. Each potion works once. You may use both together."));
            if (room.IsOn(RoomOptions.Hunter))
                steps.Add(new GuideStep(GuidePicture.Hunter, "Hunter", "When you go out, choose one living player to take with you. If time runs out, the shot is random."));
            steps.Add(new GuideStep(GuidePicture.Talk, "Day", "Talk for " + RoomOptions.TalkSeconds[room.Choice(RoomOptions.TalkTime)] + " seconds. Tap a player to say what you think of them."));
            steps.Add(new GuideStep(GuidePicture.Vote, "Vote", "Most votes: out, and the role is shown. A tie or Skip: nobody goes."));
            return steps;
        }

        private static string Nth(int number) => number == 2 ? "second" : number == 3 ? "third" : number + "th";

        private static string Either(List<string> ways) => ways.Count == 1 ? ways[0]
            : string.Join(", ", ways.GetRange(0, ways.Count - 1)) + " or " + ways[ways.Count - 1];
    }
}
