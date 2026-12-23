using System.Collections.Generic;
using BaseGame.Gameplay;
using BaseGame.Gameplay.Draft;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A game's table: what every game shares. You are always player 0, and the others follow by seat.</summary>
    public abstract class GameScreen : UiScreen
    {
        /// <summary>How long the table stays in view after the last move, in seconds.</summary>
        protected const float EndPause = 1.4f;
        protected const int You = 0;
        private const int RoomSeats = 8;
        private const int TurnBuzz = 40;

        private readonly List<DraftPlayer> players = new List<DraftPlayer>();
        private readonly List<PlayerPlate> plates = new List<PlayerPlate>();
        private int lastDecider = -1;

        protected GameScreen(UIService ui, VisualElement root) : base(ui, root) { }

        public override bool HasTopBar => true;
        public override bool IsAtTable => true;

        protected IReadOnlyList<DraftPlayer> Players => players;

        /// <summary>One plate for each player the game can have, made once.</summary>
        protected List<PlayerPlate> Plates => plates;

        /// <summary>Starts a new game with everyone in the room.</summary>
        public abstract void Begin(DraftRoom room, ulong seed);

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

        /// <summary>Seats everyone and says who plays by themselves: everyone but you.</summary>
        protected List<bool> TakeSeats(DraftRoom room)
        {
            players.Clear();
            lastDecider = -1;
            var bots = new List<bool>();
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
            ShowPlates();
        }

        private void ShowPlates()
        {
            for (int i = 0; i < plates.Count; i++) plates[i].style.display = i < players.Count ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Shows who is talking and whose time is running. A phone buzzes when your turn starts.</summary>
        /// <param name="timeLeft">From 1 to 0. No timer shows for player -1.</param>
        protected void ShowLive(int decider, float timeLeft)
        {
            if (decider != lastDecider && decider == You)
            {
                if (Ui.Settings.Vibration) Ui.Page.Vibrate(TurnBuzz);
                // Somebody who is reading or writing cannot see the table.
                if (Ui.IsChatOverTable) Ui.Toast(UiText.YourTurn);
            }
            lastDecider = decider;
            for (int i = 0; i < players.Count; i++)
                plates[i].SetLive(players[i].IsSpeaking && !players[i].IsMutedForMe, i == decider ? timeLeft : -1f);
        }

        /// <summary>Tells you when the game moved for you. The others only see the move.</summary>
        protected void WatchTime(BoardMatch match) => match.OnTimeOver += seat => { if (seat == You) Ui.Toast(UiText.TimeOver); };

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
