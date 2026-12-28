using System.Collections.Generic;
using BaseGame.Core;
using BaseGame.Gameplay.Draft;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>The main game picker for new and returning players.</summary>
    public sealed class HomeScreen : UiScreen
    {
        private const int FirstTileMs = 60;
        private const int NextTileMs = 80;
        private const float SwingDegrees = 1.6f;
        private const float SwingSpeed = 0.9f;

        private readonly CodeInput code = new CodeInput();
        private readonly VisualElement profile;
        private readonly AvatarView avatar;
        private readonly Label playerName;
        private bool moving;
        private readonly VisualElement lamp;
        private readonly VisualElement light;
        private readonly List<Button> tiles = new List<Button>();
        private readonly List<GameCover> covers;
        private readonly RoomBrowser browser;

        public HomeScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            profile = root.Q("profile");
            avatar = root.Q<AvatarView>("profile-avatar");
            playerName = root.Q<Label>("profile-name");
            playerName.enableRichText = false;
            root.Q("garland").generateVisualContent += DrawLights;
            lamp = root.Q("lamp");
            light = root.Q("light");
            covers = root.Query<GameCover>().ToList();
            if (ui.OpenRooms != null) browser = new RoomBrowser(ui, ui.OpenRooms);
            root.Q<Button>("profile").clicked += ui.ChangeProfile;
            root.Q<Button>("home-help").clicked += ui.ShowGuide;
            root.Q<Button>("home-settings").clicked += ui.ShowSettings;
            root.Q<Button>("browse").clicked += Browse;
            root.Q<Button>("create").clicked += () => ui.CreateRoom();
            foreach (BoardGame game in DraftRoom.Games)
            {
                var tile = root.Q<Button>("game-" + game);
                tile.clicked += () => PickGame(game);
                tiles.Add(tile);
            }
            root.Q<Button>("play-now").clicked += ui.PlayNow;
            root.Q<Button>("join").clicked += AskCode;
        }

        public void Browse()
        {
            if (Ui.HasRoomList) browser.Show();
        }

        public override void OnShow()
        {
            Root.Q<Button>("browse").style.display = Ui.HasRoomList ? DisplayStyle.Flex : DisplayStyle.None;
            ShowProfile();
            SetMotion(!UiMotion.Reduced && !Ui.Dialog.IsOpen);
            // The games come in one after the other.
            for (int i = 0; i < tiles.Count; i++)
            {
                Button tile = tiles[i];
                tile.EnableInClassList("game-tile--entering", !UiMotion.Reduced);
                if (UiMotion.Reduced) continue;
                tile.schedule.Execute(() => tile.RemoveFromClassList("game-tile--entering")).StartingIn(FirstTileMs + i * NextTileMs);
            }
        }

        public override void OnHide()
        {
            SetMotion(false);
            browser?.Close();
        }

        private void SetMotion(bool enabled)
        {
            moving = enabled;
            foreach (GameCover cover in covers)
            {
                if (enabled) cover.Play();
                else cover.Stop();
            }
            if (!enabled) lamp.style.rotate = light.style.rotate = new Rotate(0f);
        }

        // The lamp swings a little, and its light with it.
        public override void Tick(float deltaTime)
        {
            browser?.Tick(deltaTime);
            bool animate = !UiMotion.Reduced && !Ui.Dialog.IsOpen && Application.isFocused;
            if (animate != moving) SetMotion(animate);
            if (!moving) return;
            float swing = Mathf.Sin(Time.unscaledTime * SwingSpeed) * SwingDegrees;
            lamp.style.rotate = new Rotate(swing);
            light.style.rotate = new Rotate(swing);
        }

        // Two strings drape from the edges toward the lamp. Paint once per layout,
        // leaving the existing swinging light and animated game covers to do the motion.
        private static void DrawLights(MeshGenerationContext context)
        {
            var bounds = context.visualElement.contentRect;
            var pen = context.painter2D;
            float radius = Mathf.Clamp(bounds.width / 220f, 3f, 9f);
            int count = Mathf.Clamp(Mathf.RoundToInt(bounds.width / 155f), 5, 13);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 Point(float t) => new Vector2(bounds.width * (0.5f + side * 0.5f * t),
                    bounds.height * (2.1f * t * (1f - t) - 0.08f));
                pen.strokeColor = new Color32(44, 23, 47, 255);
                pen.lineWidth = radius * 0.5f;
                pen.BeginPath();
                pen.MoveTo(Point(0));
                for (int i = 1; i <= 32; i++) pen.LineTo(Point(i / 32f));
                pen.Stroke();
                for (int i = 1; i < count; i++)
                {
                    Vector2 center = Point((float)i / count) + Vector2.up * radius * 1.4f;
                    Color tone = i % 3 == 0 ? new Color32(255, 157, 118, 255) : new Color32(255, 214, 126, 255);
                    for (int layer = 3; layer >= 1; layer--)
                    {
                        tone.a = layer == 1 ? 1f : 0.09f;
                        pen.fillColor = tone;
                        pen.BeginPath();
                        pen.Arc(center, radius * layer, Angle.Degrees(0), Angle.Degrees(360));
                        pen.Fill();
                    }
                }
            }
        }

        private void PickGame(BoardGame game)
        {
            if (Ui.HasRoomList) browser.Show(game);
            else Ui.CreateRoom(game);
        }

        // Who plays on this device, once it knows.
        private void ShowProfile()
        {
            profile.style.visibility = Ui.Profile.IsKnown ? Visibility.Visible : Visibility.Hidden;
            if (!Ui.Profile.IsKnown) return;
            playerName.text = Ui.Profile.Name;
            avatar.Avatar = Ui.Profile.Avatar;
            avatar.Seat = 0;
        }

        private void AskCode() => AskCode(string.Empty);

        public void AskCode(string previous)
        {
            code.SetCode(previous, true);
            Ui.Dialog.Show("Join with code", previous.Length == 0 ? "Type the 6 characters your friend sent you." : UiText.Ended(RoomEnd.NoRoom), "Join",
                () => Ui.JoinRoom(code.Code), "Cancel", content: code, canConfirm: () => RoomCode.IsComplete(code.Code));
            code.OnChanged -= OnCodeChanged;
            code.OnChanged += OnCodeChanged;
        }

        private void OnCodeChanged(string typed) => Ui.Dialog.Refresh();
    }
}
