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
        private readonly VisualElement scenery;
        private readonly VisualElement gameRow;
        private readonly VisualElement shade;
        private const float FadeSeconds = 0.48f;
        private readonly HomeStage props;
        private int outgoing = -1, incoming = -1;
        private readonly VisualElement sparkles;
        private readonly Label title;
        private readonly Label count;
        private int selected = System.Array.IndexOf(DraftRoom.Games, BoardGame.FullMoon);
        private float sparkleTime;
        private float fade = 1f;

        private readonly CodeInput code = new CodeInput();
        private readonly VisualElement profile;
        private readonly AvatarView avatar;
        private readonly Label playerName;
        private bool moving;
        private readonly List<Button> tiles = new List<Button>();
        private readonly List<GameCover> covers;
        private readonly RoomBrowser browser;

        public HomeScreen(UIService ui, VisualElement root, VisualElement stage) : base(ui, root)
        {
            profile = root.Q("profile");
            avatar = root.Q<AvatarView>("profile-avatar");
            playerName = root.Q<Label>("profile-name");
            playerName.enableRichText = false;
            gameRow = root.Q(className: "home__games");
            gameRow.RegisterCallback<GeometryChangedEvent>(_ => SizeTiles());
            shade = stage.Q("shade");
            shade.generateVisualContent += DrawShade;
            scenery = stage.Q("scenery");
            stage.RegisterCallback<GeometryChangedEvent>(_ => FrameScene());
            props = new HomeStage(stage.Q("frame"));
            sparkles = stage.Q("sparkles");
            sparkles.generateVisualContent += DrawSparkles;
            title = root.Q<Label>("featured-title");
            count = root.Q<Label>("featured-count");
            root.Q<Button>("previous").clicked += () => Select(selected - 1);
            root.Q<Button>("next").clicked += () => Select(selected + 1);
            covers = root.Query<GameCover>().ToList();
            if (ui.OpenRooms != null) browser = new RoomBrowser(ui, ui.OpenRooms);
            root.Q<Button>("profile").clicked += ui.ChangeProfile;
            root.Q<Button>("home-help").clicked += ui.ShowGuide;
            root.Q<Button>("home-settings").clicked += ui.ShowSettings;
            root.Q<Button>("browse").clicked += Browse;
            root.Q<Button>("create").clicked += () => ui.CreateRoom(DraftRoom.Games[selected]);
            foreach (BoardGame game in DraftRoom.Games)
            {
                var painting = new VisualElement { pickingMode = PickingMode.Ignore };
                painting.AddToClassList("home__painting");
                painting.AddToClassList("home__scene--" + game);
                painting.style.display = DisplayStyle.None;
                scenery.Add(painting);
                var tile = root.Q<Button>("game-" + game);
                int index = tiles.Count;
                tile.clicked += () =>
                {
                    if (selected == index) PickGame(game);
                    else Select(index);
                };
                tiles.Add(tile);
            }
            Select(selected);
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
            if (!enabled)
            {
                props.Stop();
                ShowImmediately();
            }
        }

        public override void OnLayoutChanged()
        {
            FrameScene();
            SizeTiles();
        }

        private void SizeTiles()
        {
            float pixels = gameRow.scaledPixelsPerPoint;
            if (!(gameRow.contentRect.width > 0f && pixels > 0f)) return;
            // Use an integral pixel width so rounding adjacent edges cannot
            // give neighbouring 1:1 buttons different dimensions.
            float fraction = Ui.Fit.IsUpright ? 0.308f : 0.153f;
            float side = Mathf.Floor(gameRow.contentRect.width * pixels * fraction) / pixels;
            foreach (Button tile in tiles) tile.style.width = side;
        }

        private void FrameScene()
        {
            Rect frame = scenery.parent.contentRect;
            if (!(frame.width > 0 && frame.height > 0)) return;
            bool upright = Ui.Fit.IsUpright;
            // Keep square tiles within the available height, even on short, wide windows.
            gameRow.style.maxWidth = Mathf.Min(1650f, Ui.Fit.Size.y * (upright ? 0.66f : 1.46f));

            // All six paintings share the same canvas. Scale both axes together,
            // keeping the subject above the tiles and the stage independent.
            const float aspect = 1672f / 941f;
            float width = frame.height * (upright ? 1.12f : Mathf.Clamp(frame.width / frame.height, 1.55f, 1.9f));
            float height = width / aspect;
            scenery.style.width = width;
            scenery.style.height = height;
            scenery.style.left = (frame.width - width) * (upright ? 0.71f : 0.5f);
            scenery.style.top = upright ? 0f : (frame.height * 0.88f - height) * 0.42f;
            shade.MarkDirtyRepaint();
        }

        private void Select(int index)
        {
            selected = (index + tiles.Count) % tiles.Count;
            BoardGame game = DraftRoom.Games[selected];
            for (int i = 0; i < tiles.Count; i++)
                tiles[i].EnableInClassList("game-tile--selected", i == selected);
            title.text = UiText.GameName(game);
            count.text = tiles[selected].Q<Label>(className: "small").text;
            if (!moving || UiMotion.Reduced)
            {
                ShowImmediately();
                return;
            }
            props.Bounce();
            if (fade >= 1f) StartFade();
            else if (selected == outgoing)
            {
                // Reverse in place. Keep the same stacking order and opacity.
                (incoming, outgoing) = (outgoing, incoming);
                fade = 1f - fade;
                if (fade >= 1f) ShowImmediately();
            }
        }

        private void ShowImmediately()
        {
            for (int i = 0; i < scenery.childCount; i++)
                scenery[i].style.display = i == selected ? DisplayStyle.Flex : DisplayStyle.None;
            scenery[selected].style.opacity = 1f;
            incoming = selected;
            outgoing = -1;
            fade = 1f;
        }

        private void StartFade()
        {
            if (selected == incoming) return;
            outgoing = incoming;
            incoming = selected;
            fade = 0f;
            scenery[incoming].style.opacity = incoming > outgoing ? 0f : 1f;
            scenery[incoming].style.display = DisplayStyle.Flex;
        }

        private void AdvanceFade(float deltaTime)
        {
            // Keep the rear image opaque. Finish early on rapid taps and
            // coalesce pending selections so we never draw a third painting.
            float duration = incoming == selected ? FadeSeconds : 0.12f;
            fade = Mathf.Min(1f, fade + deltaTime / duration);
            float t = Mathf.SmoothStep(0f, 1f, fade);
            scenery[Mathf.Max(incoming, outgoing)].style.opacity = incoming > outgoing ? t : 1f - t;
            if (fade >= 1f)
            {
                scenery[outgoing].style.display = DisplayStyle.None;
                StartFade();
            }
        }

        public override void Tick(float deltaTime)
        {
            browser?.Tick(deltaTime);
            bool animate = !UiMotion.Reduced && !Ui.Dialog.IsOpen && Application.isFocused;
            if (animate != moving) SetMotion(animate);
            if (!moving) return;
            if (fade < 1f) AdvanceFade(deltaTime);
            props.Tick(deltaTime);
            sparkleTime += deltaTime;
            if (deltaTime >= 0.05f || sparkleTime % 0.05f < deltaTime)
                sparkles.MarkDirtyRepaint();
        }

        private void DrawSparkles(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            var area = sparkles.contentRect;
            for (int i = 0; i < 18; i++)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(sparkleTime * 1.8f + i * 2.3f);
                float x = area.width * ((i * 0.618f + 0.08f) % 1f);
                float y = area.height * (0.14f + (i * 0.397f % 0.72f)) + 6 * Mathf.Sin(i + sparkleTime);
                float r = 1f + 4f * pulse;
                pen.fillColor = new Color(1f, 0.85f, 0.52f, pulse * 0.8f);
                pen.BeginPath();
                pen.MoveTo(new Vector2(x, y - r));
                pen.LineTo(new Vector2(x + r * 0.6f, y));
                pen.LineTo(new Vector2(x, y + r));
                pen.LineTo(new Vector2(x - r * 0.6f, y));
                pen.ClosePath();
                pen.Fill();
            }
        }

        // Shade only the title area, leaving the center of the scenery bright.
        private void DrawShade(MeshGenerationContext context)
        {
            var area = context.visualElement.contentRect;
            bool upright = Ui.Fit.IsUpright;
            // Feather the edges into the plum stage on ultrawide displays.
            float inset = (area.width - area.height * 1.9f) * 0.5f;
            if (inset > 0f)
            {
                float feather = area.height * 0.16f;
                DrawWing(context, inset - 1f, inset + feather, area.height);
                DrawWing(context, area.width - inset - feather, area.width - inset + 1f, area.height, true);
            }
            var mesh = context.Allocate(8, 18);
            for (int i = 0; i < 4; i++)
            {
                float t = upright ? i switch { 0 => 0.29f, 1 => 0.42f, 2 => 0.58f, _ => 1f }
                                  : i switch { 0 => 0f, 1 => 0.12f, 2 => 0.29f, _ => 0.5f };
                var tint = new Color32(32, 12, 44, (byte)(i == 1 || i == 2 ? 160 : 0));
                for (int edge = 0; edge < 2; edge++)
                {
                    var point = new Vector3(area.width * (upright ? edge : t),
                        area.height * (upright ? t : edge), Vertex.nearZ);
                    mesh.SetNextVertex(new Vertex { position = point, tint = tint });
                }
            }
            mesh.SetAllIndices(upright
                ? new ushort[] { 0, 3, 2, 0, 1, 3, 2, 5, 4, 2, 3, 5, 4, 7, 6, 4, 5, 7 }
                : new ushort[] { 0, 2, 3, 0, 3, 1, 2, 4, 5, 2, 5, 3, 4, 6, 7, 4, 7, 5 });
        }

        private static void DrawWing(MeshGenerationContext context, float left, float right, float height, bool reverse = false)
        {
            var mesh = context.Allocate(4, 6);
            for (int i = 0; i < 4; i++)
            {
                bool start = i < 2;
                mesh.SetNextVertex(new Vertex {
                    position = new Vector3(start ? left : right, i % 2 * height, Vertex.nearZ),
                    tint = new Color32(35, 19, 47, start != reverse ? (byte)255 : (byte)0)
                });
            }
            mesh.SetAllIndices(new ushort[] { 0, 2, 3, 0, 3, 1 });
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
