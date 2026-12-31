using System.Collections.Generic;
using BaseGame.Gameplay.Draft;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// How to play, over the current screen. From Home it has a tab for every game. In a room it shows the chosen game, with
    /// the room's own settings under the steps.
    /// </summary>
    public sealed class GuidePanel
    {
        private const string OpenClass = "veil--open";
        private const string TabOnClass = "guide__tab--on";

        private readonly UIService ui;
        private readonly VisualElement veil;
        private readonly VisualElement panel;
        private readonly Label title;
        private readonly Label line;
        private readonly Label goal;
        private readonly GameCover cover;
        private readonly VisualElement steps;
        private readonly VisualElement roomRules;
        private readonly ScrollView body;
        private readonly Button close;
        private readonly VisualElement installGuide;
        private VisualElement opener;
        private readonly Dictionary<BoardGame, Button> tabs = new Dictionary<BoardGame, Button>();

        public GuidePanel(UIService ui, VisualElement veil, VisualElement content)
        {
            this.ui = ui;
            this.veil = veil;
            veil.Add(content);
            panel = content;
            title = content.Q<Label>("guide-title");
            line = content.Q<Label>("guide-line");
            goal = content.Q<Label>("guide-goal");
            cover = content.Q<GameCover>("guide-cover");
            steps = content.Q("guide-steps");
            roomRules = content.Q("guide-room");
            body = content.Q<ScrollView>("guide-body");
            close = content.Q<Button>("guide-close");
            close.clicked += Hide;
            installGuide = content.Q("install-guide");
            content.Q<Button>("install-toggle").clicked += () => installGuide.ToggleInClassList("guide__install--open");
            // Tapping beside the panel closes it.
            veil.RegisterCallback<ClickEvent>(click => { if (click.target == veil) Hide(); });

            VisualElement holder = content.Q("guide-tabs");
            foreach (BoardGame game in DraftRoom.Games)
            {
                BoardGame shown = game;
                var tab = new Button(() => Fill(shown, null)) { tooltip = UiText.GameName(game) };
                tab.RemoveFromClassList(Button.ussClassName);
                tab.AddToClassList("guide__tab");
                tab.AddToClassList(RoomScreen.ArtClass(game));
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("icon");
                icon.AddToClassList(RoomScreen.IconClass(game));
                tab.Add(icon);
                holder.Add(tab);
                tabs[game] = tab;
            }
        }

        public bool IsOpen { get; private set; }

        /// <param name="room">The room you are in, or null on Home: then every game can be picked.</param>
        public void Show(BoardGame game, DraftRoom room)
        {
            if (!IsOpen) opener = veil.panel?.focusController.focusedElement as VisualElement;
            panel.EnableInClassList("guide--all", room == null);
            Fill(game, room);
            IsOpen = true;
            veil.AddToClassList(OpenClass);
            close.schedule.Execute(() => { if (IsOpen) close.Focus(); });
        }

        public void Hide()
        {
            if (!IsOpen) return;
            IsOpen = false;
            veil.RemoveFromClassList(OpenClass);
            cover.Stop();
            // Otherwise Enter would still press a button nobody can see.
            if (veil.panel?.focusController.focusedElement is VisualElement focused && veil.Contains(focused)) focused.Blur();
            if (opener?.panel != null && opener.canGrabFocus) opener.Focus();
            opener = null;
        }

        private void Fill(BoardGame game, DraftRoom room)
        {
            installGuide.RemoveFromClassList("guide__install--open");
            ui.Settings.KnowGame(game.ToString());
            foreach (KeyValuePair<BoardGame, Button> tab in tabs) tab.Value.EnableInClassList(TabOnClass, tab.Key == game);
            title.text = UiText.GameName(game);
            line.text = UiText.GameLine(game);
            goal.text = GuideText.Goal(game);
            cover.Game = game;
            cover.Play();
            body.scrollOffset = UnityEngine.Vector2.zero;

            steps.Clear();
            foreach (GuideStep step in GuideText.Steps(game, ui.Numbers, room)) steps.Add(MakeStep(step));

            roomRules.Clear();
            List<string> rules = room != null ? GuideText.RoomLines(room, ui.Numbers) : new List<string>();
            roomRules.style.display = rules.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (rules.Count == 0) return;
            roomRules.Add(MakeLabel(GuideText.InThisRoom, "guide__heading"));
            foreach (string rule in rules) roomRules.Add(MakeLabel(rule, "guide__rule"));
        }

        private static VisualElement MakeStep(GuideStep step)
        {
            var row = new VisualElement();
            row.AddToClassList("guide__step");
            row.Add(new GuideArt(step.Picture));
            var words = new VisualElement();
            words.AddToClassList("guide__words");
            words.Add(MakeLabel(step.Title, "guide__heading"));
            words.Add(MakeLabel(step.Text, "guide__text"));
            row.Add(words);
            return row;
        }

        private static Label MakeLabel(string text, string look)
        {
            var label = new Label(text);
            label.AddToClassList(look);
            return label;
        }
    }
}
