using System;
using BaseGame.Gameplay.Draft;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>A player at a game table: portrait with timer, name, one number, and a short word that pops up over the portrait.</summary>
    public sealed class PlayerPlate : VisualElement
    {
        private const int SayMs = 1600;

        private readonly AvatarView avatar = new AvatarView();
        private readonly VisualElement words = new VisualElement { pickingMode = PickingMode.Ignore };
        private readonly Label playerName = new Label();
        private readonly Label count = new Label();
        private readonly Label second = new Label { pickingMode = PickingMode.Ignore };
        private readonly Label say = new Label { pickingMode = PickingMode.Ignore };
        private readonly IVisualElementScheduledItem hideSay;
        private string shownName;
        private string tapText;
        private Action onTap;

        /// <param name="icon">The icon in front of the number, for example "icon-cards-three-fill". Null for none.</param>
        public PlayerPlate(string icon)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("plate");
            playerName.AddToClassList("plate__name");
            playerName.enableRichText = false;
            count.AddToClassList("plate__count");
            words.AddToClassList("plate__words");
            say.AddToClassList("plate__say");
            var number = new VisualElement { pickingMode = PickingMode.Ignore };
            number.AddToClassList("plate__cards");
            if (icon != null)
            {
                var picture = new VisualElement();
                picture.AddToClassList("icon");
                picture.AddToClassList(icon);
                picture.AddToClassList("plate__cards-icon");
                number.Add(picture);
            }
            number.Add(count);
            words.Add(playerName);
            words.Add(number);
            Add(avatar);
            Add(words);
            second.AddToClassList("plate__second");
            second.style.display = DisplayStyle.None;
            Add(second);
            Add(say);
            hideSay = schedule.Execute(() => say.RemoveFromClassList("plate__say--open"));
            hideSay.Pause();
            RegisterCallback<ClickEvent>(_ => onTap?.Invoke());
        }

        /// <param name="colour">The seat colour of the ring, 0 to 7.</param>
        public void Show(DraftPlayer player, int colour)
        {
            avatar.Avatar = player.Avatar;
            avatar.Seat = colour;
            shownName = player.IsYou ? "You" : player.Name;
            playerName.text = tapText ?? shownName;
            say.RemoveFromClassList("plate__say--open");
        }

        /// <summary>The portrait's width and height.</summary>
        public void SetAvatarSize(float size)
        {
            avatar.style.width = avatar.style.height = size;
            say.style.top = size * 0.5f - 18f;
        }

        public void ShowEmote(string emote) => avatar.ShowEmote(emote);

        /// <summary>Pops a word or two up over the portrait, for example "Skipped".</summary>
        public void Say(string text)
        {
            say.text = text;
            say.AddToClassList("plate__say--open");
            hideSay.ExecuteLater(SayMs);
        }

        /// <param name="isWarning">Red, for example for a player with one card left.</param>
        public void SetNumber(string text, bool isWarning = false)
        {
            count.text = text;
            EnableInClassList("plate--last", isWarning);
        }

        /// <summary>A smaller line under the name, for example everything a player owns. It takes room once it is used.</summary>
        public void SetSecond(string text)
        {
            second.text = text;
            second.style.display = DisplayStyle.Flex;
        }

        /// <param name="timer">The time left from 1 to 0, or -1 when it is not this player's turn.</param>
        public void SetLive(bool speaking, float timer)
        {
            avatar.Speaking = speaking;
            avatar.Timer = timer;
            EnableInClassList("plate--turn", timer >= 0f);
        }

        /// <summary>Makes the whole plate a button that says <paramref name="text"/>. Null makes it a plain plate again.</summary>
        public void SetTap(string text, Action tapped)
        {
            onTap = tapped;
            if (tapText == text) return;
            tapText = text;
            playerName.text = text ?? shownName;
            pickingMode = text != null ? PickingMode.Position : PickingMode.Ignore;
            EnableInClassList("plate--tap", text != null);
        }
    }
}
