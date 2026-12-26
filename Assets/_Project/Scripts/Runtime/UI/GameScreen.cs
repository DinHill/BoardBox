using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// A game's table: what every game shares. On your own you are player 0. With friends the seats have the same order on
    /// every device, and the table is turned so that you still sit at your own place.
    /// </summary>
    public abstract class GameScreen : UiScreen
    {
        /// <summary>How long the table stays in view after the last move, in seconds.</summary>
        protected const float EndPause = 1.4f;
        private const int RoomSeats = 8;
        private const int TurnBuzz = 40;
        private const int NudgeMs = 180;
        private const float RowGap = 8f;

        private readonly List<DraftPlayer> players = new List<DraftPlayer>();
        private readonly List<PlayerPlate> plates = new List<PlayerPlate>();
        private PlayerPlate[] places;
        private OnlineTable tableToJoin;
        private readonly LastSeconds lastSeconds = new LastSeconds();
        private int lastDecider = -1;

        protected GameScreen(UIService ui, VisualElement root) : base(ui, root) { }

        public override bool HasTopBar => true;
        public override bool IsAtTable => true;

        protected IReadOnlyList<DraftPlayer> Players => players;

        /// <summary>One plate for each player the game can have, made once. The first one is made for your own place.</summary>
        protected List<PlayerPlate> Plates => plates;

        /// <summary>Your seat, or -1 when you only watch.</summary>
        protected int You { get; private set; }

        /// <summary>The seat at the near side of the table: yours, or the first one when you watch.</summary>
        protected int Near => Mathf.Max(0, You);

        /// <summary>The game with friends, or null when only bots play along.</summary>
        protected OnlineTable Online { get; private set; }

        /// <summary>The seat at a place of the table. Place 0 is the near side, and the others follow in turn order.</summary>
        protected int SeatAt(int place) => (Near + place) % players.Count;

        /// <summary>True while the arrow keys point at places on the board, so they must not move between buttons.</summary>
        public virtual bool UsesArrows => false;

        /// <summary>The place of a seat, the other way round from <see cref="SeatAt"/>.</summary>
        protected int PlaceOf(int seat) => (seat - Near + players.Count) % players.Count;

        /// <summary>Starts a new game with everyone in the room.</summary>
        public abstract void Begin(DraftRoom room, ulong seed);

        /// <summary>Sits down at a table with friends, wherever the game is now.</summary>
        public void Join(DraftRoom room, OnlineTable table)
        {
            tableToJoin = table;
            Begin(room, table.Seed);
            tableToJoin = null;
            for (int seat = 0; seat < players.Count; seat++) plates[seat].SetAway(players[seat].IsAway);
            // It ended while your page was in the background.
            if (table.Match.IsOver) ShowResults();
        }

        /// <summary>Somebody left the table or went quiet, and a bot plays on, or they came back.</summary>
        public void ShowSeat(int seat)
        {
            DraftPlayer player = players[seat];
            plates[seat].SetAway(player.IsAway);
            bool isInRoom = Ui.Room.ById(player.Id) != null;
            plates[seat].Say(!player.IsAway ? UiText.CameBack : isInRoom ? UiText.BotPlays : UiText.LeftTable);
        }

        /// <summary>The connection is back: asks again for a move that may have got lost.</summary>
        public virtual void AskAgain() { }

        /// <summary>Who won, once the last move has been shown.</summary>
        protected abstract void ShowResults();

        public override void OnHide() => Ui.Prompt.Hide();

        public override void ShowEmote(string playerId, string emote)
        {
            int player = players.FindIndex(someone => someone.Id == playerId);
            if (player >= 0) plates[player].ShowEmote(emote);
        }

        public override VisualElement PortraitOf(string playerId)
        {
            int player = players.FindIndex(someone => someone.Id == playerId);
            return player >= 0 ? plates[player] : null;
        }

        /// <summary>Seats everyone and says who plays by themselves: everyone but you, or with friends only the bots.</summary>
        protected List<bool> TakeSeats(DraftRoom room)
        {
            players.Clear();
            lastDecider = -1;
            var bots = new List<bool>();
            Online = tableToJoin;
            if (Online != null)
            {
                players.AddRange(Online.Players);
                foreach (DraftPlayer player in players) bots.Add(player.IsBot || player.IsAway);
                You = Online.YourSeat;
                ShowPlates();
                return bots;
            }
            You = 0;
            for (int i = 0; i < RoomSeats; i++)
            {
                DraftPlayer player = room.AtSeat((room.You.Seat + i) % RoomSeats);
                if (player == null) continue;
                players.Add(player);
                bots.Add(!player.IsYou);
            }
            ShowPlates();
            return bots;
        }

        /// <summary>Seats these players, for a game that somebody else dealt.</summary>
        protected void SetPlayers(IReadOnlyList<DraftPlayer> seated)
        {
            players.Clear();
            players.AddRange(seated);
            lastDecider = -1;
            You = 0;
            Online = null;
            ShowPlates();
        }

        private void ShowPlates()
        {
            places ??= plates.ToArray();
            Root.EnableInClassList("table--watching", You < 0);
            for (int i = 0; i < places.Length; i++)
            {
                plates[i < players.Count ? SeatAt(i) : i] = places[i];
                places[i].style.display = i < players.Count ? DisplayStyle.Flex : DisplayStyle.None;
                places[i].SetAway(false);
            }
        }

        /// <summary>Shows who is talking and whose time is running. A phone buzzes when your turn starts.</summary>
        /// <param name="timeLeft">From 1 to 0. No timer shows for player -1.</param>
        /// <param name="secondsLeft">Your last seconds tick. -1 without a timer.</param>
        protected void ShowLive(int decider, float timeLeft, float secondsLeft = -1f)
        {
            // While a bot plays for you there is nothing to call you for.
            bool isYours = decider >= 0 && decider == You && !players[You].IsAway;
            CountDown(isYours ? secondsLeft : -1f);
            if (decider != lastDecider && isYours)
            {
                Sound(SoundId.YourTurn);
                if (Ui.Settings.Vibration) Ui.Page.Vibrate(TurnBuzz);
                // Somebody who is reading or writing cannot see the table.
                if (Ui.IsTableCovered) Ui.Toast(UiText.YourTurn);
            }
            lastDecider = decider;
            int countdown = isYours && secondsLeft > 0f && secondsLeft <= LastSeconds.From
                ? Mathf.CeilToInt(secondsLeft) : 0;
            for (int i = 0; i < players.Count; i++)
            {
                DraftPlayer player = Online == null ? players[i] : Ui.Room.ById(players[i].Id);
                plates[i].SetLive(player != null && player.IsSpeaking && !player.IsMutedForMe,
                    i == decider ? timeLeft : -1f, i == decider ? countdown : 0);
            }
        }

        /// <summary>Ticks in the last seconds. Call every frame, with -1 while there is nothing to hurry for.</summary>
        protected void CountDown(float secondsLeft)
        {
            if (lastSeconds.Tick(secondsLeft)) Sound(SoundId.Warning);
        }

        /// <summary>Says with a sound what happened at the table.</summary>
        /// <param name="seat">Whose move it was: the others are a little quieter than you. -1 for the table itself.</param>
        protected void Sound(SoundId id, int seat = -1, float delay = 0f) =>
            Ui.Sounds.Play(id, seat < 0 || seat == You ? 1f : Ui.Sounds.OthersVolume, delay);

        /// <summary>It is your turn once more, for example after a bonus roll: the same chime as when it came to you.</summary>
        protected void ChimeAgain(int seat)
        {
            if (seat >= 0 && seat == You && lastDecider == You) Sound(SoundId.YourTurn);
        }

        /// <summary>
        /// Call once for every new match. It tells you when the game moved for you (the others only see the move), and
        /// with friends it brings the match to where the game is now.
        /// </summary>
        protected void Follow(BoardMatch match)
        {
            match.OnTimeOver += seat => { if (seat == You) Ui.Toast(UiText.TimeOver); };
            Online?.Attach(match);
        }

        /// <summary>You tapped too early: the line that says whose turn it is jumps, instead of a message that repeats it.</summary>
        protected void Nudge(Label status)
        {
            Sound(SoundId.Refused);
            status.AddToClassList("nudge");
            status.schedule.Execute(() => status.RemoveFromClassList("nudge")).StartingIn(NudgeMs);
        }

        /// <summary>How far down a short message has to go so that it covers no player.</summary>
        /// <param name="layer">What the message lies in.</param>
        /// <param name="top">Where it would go without players.</param>
        public float FreeRowFor(VisualElement layer, float top, float height)
        {
            var taken = new List<Vector2>();
            float origin = layer.worldBound.yMin;
            for (int seat = 0; seat < players.Count; seat++)
            {
                Rect plate = plates[seat].worldBound;
                if (plate.height > 0f) taken.Add(new Vector2(plate.yMin - origin, plate.yMax - origin));
            }
            return FreeRow(taken, top, height);
        }

        /// <summary>The first place from <paramref name="top"/> down where nothing in <paramref name="taken"/> (from, to) is in the way.</summary>
        public static float FreeRow(List<Vector2> taken, float top, float height)
        {
            taken.Sort((a, b) => a.x.CompareTo(b.x));
            foreach (Vector2 row in taken)
            {
                if (row.x < top + height && row.y > top) top = row.y + RowGap;
            }
            return top;
        }

        /// <summary>The free space of an element, or zero before its first layout.</summary>
        protected static Vector2 SizeOf(VisualElement area)
        {
            var size = new Vector2(area.resolvedStyle.width, area.resolvedStyle.height);
            return float.IsNaN(size.x) || size.x <= 0f || size.y <= 0f ? Vector2.zero : size;
        }

        protected static void Place(VisualElement element, Rect rect)
        {
            element.style.left = rect.x;
            element.style.top = rect.y;
            element.style.width = rect.width;
            element.style.height = rect.height;
        }
    }
}
