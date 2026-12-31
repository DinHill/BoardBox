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
        private readonly VisualElement logo;
        private float fadeTop, fadeBottom, titleTop, sideInset;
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
            logo = root.Q(className: "home__logo");
            root.Q(className: "home__stage").RegisterCallback<GeometryChangedEvent>(_ => FrameScene());
            title.parent.RegisterCallback<GeometryChangedEvent>(_ => FrameScene());
            logo.RegisterCallback<GeometryChangedEvent>(_ => FrameScene());
            count = root.Q<Label>("featured-count");
            root.Q<Button>("previous").clicked += () => Select(selected - 1);
            root.Q<Button>("next").clicked += () => Select(selected + 1);
            covers = root.Query<GameCover>().ToList();
            if (ui.OpenRooms != null) browser = new RoomBrowser(ui, ui.OpenRooms);
            root.Q<Button>("profile").clicked += ui.ChangeProfile;
            root.Q<Button>("home-help").clicked += ui.ShowGuide;
            root.Q<Button>("home-settings").clicked += ui.ShowSettings;
            ui.BindFullscreen(root.Q<Button>("home-fullscreen"));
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
                var check = new VisualElement { pickingMode = PickingMode.Ignore };
                check.AddToClassList("icon");
                check.AddToClassList("icon-check");
                check.AddToClassList("game-tile__check");
                tile.Add(check);
                int index = tiles.Count;
                tile.clicked += () =>
                {
                    if (selected == index) PickGame(game);
                    else Select(index);
                };
                tiles.Add(tile);
            }
            Select(selected);
            root.Q<Button>("play-now").clicked += () => ui.PlayNow(FeaturedGame);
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
            float width = frame.height * Mathf.Clamp(frame.width / frame.height, 1.55f, 1.9f);
            if (upright)
            {
                // Measure the open space between the header and title, including the device's safe area.
                float header = StageY(logo) + logo.layout.height;
                titleTop = StageY(title);
                if (!(titleTop > header)) return;
                width = Mathf.Clamp((titleTop - header) * 3.8f, frame.width * 0.85f, frame.width * 2.12f);
                float middle = (header + titleTop) * 0.5f;
                float h = width / aspect;
                fadeTop = Mathf.Max(0f, middle - 0.38f * h);
                fadeBottom = middle + 0.46f * h;
                titleTop = Mathf.Min(titleTop, fadeBottom - 2f);
                sideInset = 0f;
                for (int i = 0; i < scenery.childCount; i++)
                {
                    Vector2 focus = PortraitFocus(DraftRoom.Games[i]);
                    float x = frame.width * 0.5f - focus.x * width;
                    // Keep the same blended margins throughout a crossfade on short screens.
                    sideInset = Mathf.Max(sideInset, Mathf.Max(x, frame.width - x - width));
                    scenery[i].style.translate = new Translate(x, middle - focus.y * h);
                }
            }
            else
            {
                foreach (VisualElement painting in scenery.Children()) painting.style.translate = StyleKeyword.Null;
            }
            float height = width / aspect;
            scenery.style.width = width;
            scenery.style.height = height;
            scenery.style.left = upright ? 0f : (frame.width - width) * 0.5f;
            scenery.style.top = upright ? 0f : (frame.height * 0.88f - height) * 0.42f;
            shade.MarkDirtyRepaint();
        }

        // Use layout positions so the screen entrance animation cannot move the crop.
        private float StageY(VisualElement item)
        {
            float y = 0f;
            for (; item != null && item != scenery.parent.parent; item = item.parent) y += item.layout.y;
            return y;
        }

        // Normalized centres of the subjects, independent for both paintings during a crossfade.
        private static Vector2 PortraitFocus(BoardGame game) => game switch
        {
            BoardGame.LastCard => new Vector2(0.614f, 0.52f),
            BoardGame.HomeStretch => new Vector2(0.637f, 0.39f),
            BoardGame.BillionStreet => new Vector2(0.65f, 0.42f),
            BoardGame.FiveInARow => new Vector2(0.655f, 0.42f),
            BoardGame.ShortFuse => new Vector2(0.60f, 0.40f),
            _ => new Vector2(0.595f, 0.39f)
        };

        public BoardGame FeaturedGame => DraftRoom.Games[selected];

        private void Select(int index)
        {
            selected = (index + tiles.Count) % tiles.Count;
            BoardGame game = FeaturedGame;
            for (int i = 0; i < tiles.Count; i++)
                tiles[i].EnableInClassList("game-tile--selected", i == selected);
            title.text = UiText.GameName(game);
            string genre = game switch
            {
                BoardGame.LastCard => "Card matching",
                BoardGame.HomeStretch => "Dice race",
                BoardGame.BillionStreet => "Property trading",
                BoardGame.FiveInARow => "Strategy",
                BoardGame.ShortFuse => "Push your luck",
                BoardGame.FullMoon => "Social deduction",
                _ => string.Empty
            };
            count.text = genre + "  ·  " + tiles[selected].Q<Label>(className: "small").text;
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
            if (Ui.Fit.IsUpright)
            {
                DrawPortraitShade(context, area.width, area.height);
                if (sideInset > 0f) DrawWings(context, area, sideInset + 1f, area.width * 0.09f);
                return;
            }
            // Feather the edges into the plum stage on ultrawide displays.
            float inset = (area.width - area.height * 1.9f) * 0.5f;
            if (inset > 0f)
            {
                DrawWings(context, area, inset + 1f, area.height * 0.16f);
            }
            var mesh = context.Allocate(8, 18);
            for (int i = 0; i < 4; i++)
            {
                float t = i switch { 0 => 0f, 1 => 0.12f, 2 => 0.29f, _ => 0.5f };
                var tint = new Color32(32, 12, 44, (byte)(i == 1 || i == 2 ? 160 : 0));
                for (int edge = 0; edge < 2; edge++)
                {
                    var point = new Vector3(area.width * t, area.height * edge, Vertex.nearZ);
                    mesh.SetNextVertex(new Vertex { position = point, tint = tint });
                }
            }
            mesh.SetAllIndices(new ushort[] { 0, 2, 3, 0, 3, 1, 2, 4, 5, 2, 5, 3, 4, 6, 7, 4, 7, 5 });
        }

        private void DrawPortraitShade(MeshGenerationContext context, float width, float height)
        {
            // Both edges reach the solid stage colour before any painting ends.
            var mesh = context.Allocate(14, 36);
            float feather = (titleTop - fadeTop) * 0.22f;
            void Row(float y, byte opacity)
            {
                var tint = new Color32(35, 19, 47, opacity);
                mesh.SetNextVertex(new Vertex { position = new Vector3(0, y, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(width, y, Vertex.nearZ), tint = tint });
            }
            Row(0, 255);
            Row(fadeTop + 1f, 255);
            Row(fadeTop + feather, 0);
            Row(titleTop - feather, 0);
            Row(titleTop, 175);
            Row(fadeBottom - 1f, 255);
            Row(height, 255);
            mesh.SetAllIndices(new ushort[] { 0,3,2, 0,1,3, 2,5,4, 2,3,5, 4,7,6, 4,5,7,
                6,9,8, 6,7,9, 8,11,10, 8,9,11, 10,13,12, 10,11,13 });
        }

        private static void DrawWings(MeshGenerationContext context, Rect area, float inset, float feather)
        {
            var mesh = context.Allocate(12, 24);
            void Column(float x, byte opacity)
            {
                var tint = new Color32(35, 19, 47, opacity);
                mesh.SetNextVertex(new Vertex { position = new Vector3(x, 0, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(x, area.height, Vertex.nearZ), tint = tint });
            }
            Column(0, 255);
            Column(inset, 255);
            Column(inset + feather, 0);
            Column(area.width - inset - feather, 0);
            Column(area.width - inset, 255);
            Column(area.width, 255);
            mesh.SetAllIndices(new ushort[] { 0,2,3, 0,3,1, 2,4,5, 2,5,3, 6,8,9, 6,9,7, 8,10,11, 8,11,9 });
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
            Ui.Dialog.Show("Join with code", previous.Length == 0 ? "Enter the 6-character code or paste an invite link." : UiText.Ended(RoomEnd.NoRoom), "Join",
                () => Ui.JoinRoom(code.Code), "Cancel", content: code, canConfirm: () => RoomCode.IsComplete(code.Code));
            code.OnChanged -= OnCodeChanged;
            code.OnChanged += OnCodeChanged;
        }

        private void OnCodeChanged(string typed) => Ui.Dialog.Refresh();
    }
}
