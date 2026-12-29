using System;
using System.Collections.Generic;
using BaseGame.Core.Online;
using BaseGame.Gameplay.Draft;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>What a tap on a game shows: the open rooms you can join, this game's first, and a button for a new room.</summary>
    public sealed class RoomBrowser
    {
        private readonly UIService ui;
        private readonly RoomList list;
        private readonly ScrollView view = new ScrollView();
        private readonly Button refresh;
        private BoardGame? game;
        private bool isOpen;

        public RoomBrowser(UIService ui, RoomList list)
        {
            this.ui = ui;
            this.list = list;
            view.AddToClassList("room-list");
            view.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            refresh = new Button(() => { list.Open(); Fill(); }) { text = UiText.RefreshRooms };
            refresh.RemoveFromClassList(Button.ussClassName);
            refresh.AddToClassList("btn");
            refresh.AddToClassList("btn--secondary");
            list.OnChanged += Fill;
        }

        public void Show(BoardGame? game = null)
        {
            this.game = game;
            isOpen = true;
            list.Open();
            Fill();
            view.scrollOffset = UnityEngine.Vector2.zero;
            ui.Dialog.Show(game.HasValue ? UiText.GameName(game.Value) + " rooms" : UiText.BrowseRooms, string.Empty,
                UiText.CreateNewRoom, () => ui.CreateRoom(game), null, content: view, extraAction: refresh, closeOnly: true);
        }

        public void Tick(float deltaTime)
        {
            if (!isOpen) return;
            if (ui.Dialog.IsOpen && view.panel != null) list.Tick(deltaTime);
            else Close();
        }

        public void Close()
        {
            isOpen = false;
            list.Close();
        }

        /// <summary>Splits the rooms into the ones that play this game and the others, each in the order they came.</summary>
        public static (List<RoomListing> Here, List<RoomListing> Others) Split(IReadOnlyList<RoomListing> rooms, BoardGame? game)
        {
            var here = new List<RoomListing>();
            var others = new List<RoomListing>();
            foreach (RoomListing room in rooms)
            {
                // A game that this version does not know yet.
                if (!Enum.IsDefined(typeof(BoardGame), room.game)) continue;
                (!game.HasValue || (BoardGame)room.game == game ? here : others).Add(room);
            }
            return (here, others);
        }

        private void Fill()
        {
            view.Clear();
            view.RemoveFromClassList("room-list--status");
            refresh.SetEnabled(list.State != RoomListState.Loading);
            if (list.State != RoomListState.Ready)
            {
                ShowStatus(list.State == RoomListState.Loading ? "icon-clock" : "icon-warning");
                AddLine(list.State == RoomListState.Loading ? UiText.LookingForRooms : UiText.NoRoomList, "body-text");
                return;
            }
            (List<RoomListing> here, List<RoomListing> others) = Split(list.Rooms, game);
            if (here.Count == 0 && others.Count == 0)
            {
                ShowStatus("icon-users");
                AddLine(UiText.NoListedRooms, "h3");
                AddLine(UiText.EmptyRoomHint, "body-text");
                return;
            }
            if (here.Count == 0) AddLine(UiText.NoOpenRooms, "body-text");
            foreach (RoomListing room in here) view.Add(Row(room));
            if (others.Count == 0) return;
            AddLine(UiText.OtherGames, "h3");
            foreach (RoomListing room in others) view.Add(Row(room));
        }

        private void ShowStatus(string symbol)
        {
            view.scrollOffset = UnityEngine.Vector2.zero;
            view.AddToClassList("room-list--status");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("icon");
            icon.AddToClassList(symbol);
            view.Add(icon);
        }

        private void AddLine(string text, string look)
        {
            var line = new Label(text);
            line.AddToClassList(look);
            line.AddToClassList("room-list__line");
            view.Add(line);
        }

        private Button Row(RoomListing room)
        {
            var row = new Button(() =>
            {
                ui.Dialog.Hide();
                ui.JoinListedRoom(room.code);
            });
            row.RemoveFromClassList(Button.ussClassName);
            row.AddToClassList("room-list__row");
            row.Add(new AvatarView { Avatar = room.avatar, Seat = 0 });
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.AddToClassList("room-list__words");
            // Somebody else's text: no markup from it.
            var host = new Label(room.host) { enableRichText = false };
            host.AddToClassList("h3");
            words.Add(host);
            var line = new Label(UiText.RoomLine((BoardGame)room.game, room.taken, room.seats, room.playing));
            line.AddToClassList("caption");
            words.Add(line);
            row.Add(words);
            var join = new Label(room.playing ? UiText.WatchRoom : UiText.JoinRoom) { pickingMode = PickingMode.Ignore };
            join.AddToClassList("room-list__join");
            row.Add(join);
            return row;
        }
    }
}
