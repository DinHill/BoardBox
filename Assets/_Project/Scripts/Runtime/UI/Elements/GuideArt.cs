using BaseGame.Rules.FullMoon;
using BaseGame.Rules.LastCard;
using BaseGame.Rules.ShortFuse;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A small picture for one step of a guide, made of the game's own cards, dice and pieces.</summary>
    public sealed class GuideArt : VisualElement
    {
        private const float Side = 76f;
        private const float DieSide = 50f;
        private const float HorseWidth = 54f;
        private const int LineMarks = 5;

        private readonly GuidePicture picture;

        public GuideArt(GuidePicture picture)
        {
            this.picture = picture;
            pickingMode = PickingMode.Ignore;
            AddToClassList("guide-art");
            generateVisualContent += Draw;
            Build();
        }

        private void Build()
        {
            switch (picture)
            {
                case GuidePicture.CardSeven: AddCard(new PlayingCard(CardColour.Blue, CardKind.Number, 7)); break;
                case GuidePicture.CardBack: AddCard(null); break;
                case GuidePicture.CardSkip: AddCard(new PlayingCard(CardColour.Red, CardKind.Skip)); break;
                case GuidePicture.CardWild: AddCard(new PlayingCard(CardColour.Wild, CardKind.WildDrawFour)); break;
                case GuidePicture.CardOne: AddCard(new PlayingCard(CardColour.Green, CardKind.Number, 1)); break;
                case GuidePicture.Firecracker: AddFuse(FuseCard.Firecracker); break;
                case GuidePicture.Bucket: AddFuse(FuseCard.WaterBucket); break;
                case GuidePicture.Tiptoe: AddFuse(FuseCard.Tiptoe); break;
                case GuidePicture.Peek: AddFuse(FuseCard.Peek); break;
                case GuidePicture.NoWay: AddFuse(FuseCard.NoWay); break;
                case GuidePicture.Role: AddRole(MoonRole.Unknown); break;
                case GuidePicture.Seer: AddRole(MoonRole.Seer); break;
                case GuidePicture.Witch: AddRole(MoonRole.Witch); break;
                case GuidePicture.Cupid: AddRole(MoonRole.Cupid); break;
                case GuidePicture.Hunter: AddRole(MoonRole.Hunter); break;
                case GuidePicture.Guard: AddRole(MoonRole.Guard); break;
                case GuidePicture.Die: AddDie(5, 0f); break;
                case GuidePicture.DieSix: AddDie(6, 0f); break;
                case GuidePicture.Dice:
                    AddDie(3, -13f, 40f, -10f);
                    AddDie(6, 13f, 40f, 12f);
                    break;
                case GuidePicture.Horse: AddHorse(0, 0f); break;
                case GuidePicture.Sent: AddHorse(1, -58f); break;
                case GuidePicture.Tap: AddIcon("icon-hand-palm", UiPalette.Seat(1)); break;
                case GuidePicture.Home: AddIcon("icon-horse-fill", UiPalette.Seat(2)); break;
                case GuidePicture.Buy: AddIcon("icon-buildings-fill", UiPalette.Seat(1)); break;
                case GuidePicture.Swap: AddIcon("icon-arrows-left-right", UiPalette.Seat(4)); break;
                case GuidePicture.Trophy: AddIcon("icon-trophy", UiPalette.GoldDark); break;
                case GuidePicture.Warning: AddIcon("icon-warning", UiPalette.Seat(5)); break;
                case GuidePicture.Moon: AddIcon("icon-moon-stars-fill", UiPalette.Ink); break;
                case GuidePicture.Talk: AddIcon("icon-chat-circle-dots", UiPalette.Seat(2)); break;
                case GuidePicture.Vote: AddIcon("icon-hand-palm", UiPalette.Danger); break;
            }
        }

        private void AddCard(PlayingCard? card)
        {
            var view = new CardView(Side);
            if (card.HasValue) view.Show(card.Value);
            else view.ShowBack();
            Add(view);
        }

        private void AddFuse(FuseCard card)
        {
            var view = new FuseCardView();
            view.SetHeight(Side);
            view.Show(card);
            Add(view);
        }

        private void AddRole(MoonRole role)
        {
            var view = new RoleCardView();
            view.SetHeight(Side);
            view.Show(role);
            Add(view);
        }

        private void AddDie(int value, float shift, float size = DieSide, float lean = 0f)
        {
            var die = new DieView { Value = value };
            die.style.position = Position.Absolute;
            die.style.width = die.style.height = size;
            die.style.left = (Side - size) * 0.5f + shift;
            die.style.top = (Side - size) * 0.5f + shift * 0.5f;
            die.style.rotate = new Rotate(lean);
            Add(die);
        }

        private void AddHorse(int colour, float lean)
        {
            var horse = new HorseView(colour);
            horse.style.width = HorseWidth;
            horse.style.height = HorseWidth * HorseView.Tall;
            horse.style.rotate = new Rotate(lean);
            Add(horse);
        }

        private void AddIcon(string iconClass, Color colour)
        {
            AddToClassList("guide-art--icon");
            style.backgroundColor = colour;
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("icon");
            icon.AddToClassList(iconClass);
            icon.AddToClassList("guide-art__icon");
            Add(icon);
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            Rect box = contentRect;
            switch (picture)
            {
                case GuidePicture.Star:
                    Paint.RoundedBox(painter, box, box.width * 0.2f, UiPalette.CreamShade);
                    Paint.Star(painter, box.center, box.width * 0.36f, UiPalette.Gold);
                    break;
                case GuidePicture.Coin:
                    for (int i = 0; i < 4; i++) EffectsLayer.Coin(painter, box.center + new Vector2(i % 2 * 2f, 14f - i * 9f), box.width * 0.58f);
                    break;
                case GuidePicture.Build:
                    // The houses have cream walls, so they need a dark ground on the cream panel.
                    Paint.RoundedBox(painter, box, box.width * 0.26f, UiPalette.Seat(2));
                    StreetArt.Buildings(painter, new Rect(box.x + box.width * 0.08f, box.center.y - box.height * 0.2f, box.width * 0.84f, box.height * 0.4f), 3);
                    break;
                case GuidePicture.Cross:
                    Paper(painter, box);
                    Mark(painter, box.center, box.width * 0.8f, 0);
                    break;
                case GuidePicture.Five:
                    Paper(painter, box);
                    for (int i = 0; i < LineMarks; i++) Mark(painter, box.center + new Vector2(i - 2, 2 - i) * box.width * 0.18f, box.width * 0.22f, 0);
                    break;
                case GuidePicture.Blocked:
                    Paper(painter, box);
                    for (int i = -1; i <= LineMarks; i++) Mark(painter, box.center + new Vector2(i - 2, 2 - i) * box.width * 0.14f, box.width * 0.18f, i < 0 || i == LineMarks ? 1 : 0);
                    break;
            }
        }

        private static void Paper(Painter2D painter, Rect box)
        {
            Paint.RoundedBox(painter, box, box.width * 0.16f, UiPalette.CreamLight);
            Paint.RoundedLine(painter, box, box.width * 0.16f, 2f, UiPalette.CreamEdge);
        }

        private static void Mark(Painter2D painter, Vector2 at, float size, int mark) =>
            FiveInARowBoardView.DrawMark(painter, at, size, mark, Color.Lerp(UiPalette.Seat(mark), UiPalette.Ink, 0.15f), 1f, mark + 3);
    }
}
