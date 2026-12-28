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
        private const int ShakeFrameMs = 16;
        private const float ShakeSeconds = 0.4f;
        private const float CountSeconds = 0.4f;

        // With a fan of cards behind it, the portrait leaves them some room at the top.
        private const float FanRoom = 0.17f;
        private const float FanReach = 0.7f;

        private readonly AvatarView avatar = new AvatarView();
        private readonly VisualElement words = new VisualElement { pickingMode = PickingMode.Ignore };
        private readonly Label playerName = new Label();
        private readonly Label count = new Label();
        private readonly Label countdown = new Label { pickingMode = PickingMode.Ignore };
        private int shownSecond = -1;
        private readonly Label second = new Label { pickingMode = PickingMode.Ignore };
        private readonly Label say = new Label { pickingMode = PickingMode.Ignore };
        private readonly IVisualElementScheduledItem hideSay;
        private readonly IVisualElementScheduledItem shake;
        private readonly IVisualElementScheduledItem counting;
        private readonly CardFan fan;
        private int moneyFrom;
        private int moneyShown;
        private int money = -1;
        private float countStart;
        private float shakeStart;
        private string shownName;
        private string tapText;
        private Action onTap;

        /// <param name="icon">The icon in front of the number, for example "icon-cards-three-fill". Null for none.</param>
        /// <param name="hasFan">True to show the player's cards behind the portrait. See <see cref="SetFan"/>.</param>
        public PlayerPlate(string icon, bool hasFan = false)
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
            if (hasFan)
            {
                fan = new CardFan();
                Add(fan);
            }
            Add(avatar);
            countdown.AddToClassList("plate__clock");
            avatar.Add(countdown);
            SetCountdown(0);
            Add(words);
            second.AddToClassList("plate__second");
            second.style.display = DisplayStyle.None;
            Add(second);
            Add(say);
            hideSay = schedule.Execute(() => say.RemoveFromClassList("plate__say--open"));
            hideSay.Pause();
            shake = schedule.Execute(ShakeOn).Every(ShakeFrameMs);
            shake.Pause();
            counting = schedule.Execute(CountOn).Every(ShakeFrameMs);
            counting.Pause();
            RegisterCallback<ClickEvent>(_ => onTap?.Invoke());
        }

        /// <summary>The portrait, where cards and coins fly to.</summary>
        public VisualElement Portrait => avatar;

        /// <param name="colour">The seat colour of the ring, 0 to 7.</param>
        public void Show(DraftPlayer player, int colour)
        {
            SetCountdown(0);
            avatar.Avatar = player.Avatar;
            avatar.Seat = colour;
            shownName = player.IsYou ? UiText.You : player.Name;
            playerName.text = tapText ?? shownName;
            say.RemoveFromClassList("plate__say--open");
        }

        /// <summary>The player left, and a bot plays for them.</summary>
        public void SetAway(bool isAway) => EnableInClassList("plate--away", isAway);

        /// <summary>The portrait's width and height.</summary>
        public void SetAvatarSize(float size)
        {
            float portrait = fan != null ? size * (1f - FanRoom) : size;
            avatar.style.width = avatar.style.height = portrait;
            avatar.style.marginTop = size - portrait;
            say.style.top = size * 0.5f - 18f;
            if (fan == null) return;
            float reach = size * FanReach;
            fan.style.width = reach * 2f;
            fan.style.height = reach;
            fan.style.top = size - portrait * 0.5f - reach;
        }

        /// <summary>How many cards to fan out behind the portrait.</summary>
        public void SetFan(int cards)
        {
            if (fan != null) fan.Count = cards;
        }

        /// <summary>Something bad happened to this player: the plate shakes for a moment.</summary>
        public void Shake()
        {
            if (UiMotion.Reduced) return;
            shakeStart = Time.unscaledTime;
            shake.Resume();
        }

        private void ShakeOn()
        {
            float left = 1f - (Time.unscaledTime - shakeStart) / ShakeSeconds;
            if (left <= 0f || UiMotion.Reduced)
            {
                shake.Pause();
                style.translate = StyleKeyword.Null;
                return;
            }
            style.translate = new Translate(Mathf.Sin(left * Mathf.PI * 6f) * 10f * left, 0f);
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
            counting.Pause();
            money = -1;
            count.text = text;
            EnableInClassList("plate--last", isWarning);
        }

        /// <summary>The money this player has. It counts up or down to the new amount.</summary>
        /// <param name="atOnce">Without counting, for a new game.</param>
        public void SetMoney(int amount, bool atOnce = false)
        {
            if (atOnce || money < 0 || UiMotion.Reduced)
            {
                counting.Pause();
                money = moneyShown = amount;
                count.text = StreetText.Coins(amount);
                return;
            }
            if (amount == money) return;
            moneyFrom = moneyShown;
            money = amount;
            countStart = Time.unscaledTime;
            counting.Resume();
        }

        private void CountOn()
        {
            float amount = UiMotion.Reduced ? 1f : Mathf.Clamp01((Time.unscaledTime - countStart) / CountSeconds);
            moneyShown = Mathf.RoundToInt(Mathf.Lerp(moneyFrom, money, amount * (2f - amount)));
            count.text = StreetText.Coins(moneyShown);
            if (amount >= 1f) counting.Pause();
        }

        /// <summary>A smaller line under the name, for example everything a player owns. It takes room once it is used.</summary>
        public void SetSecond(string text)
        {
            second.text = text;
            second.style.display = DisplayStyle.Flex;
        }

        /// <param name="timer">The time left from 1 to 0, or -1 when it is not this player's turn.</param>
        public void SetLive(bool speaking, float timer, int seconds = 0)
        {
            avatar.Speaking = speaking;
            avatar.Timer = timer;
            EnableInClassList("plate--turn", timer >= 0f);
            SetCountdown(seconds);
        }

        private void SetCountdown(int seconds)
        {
            if (shownSecond == seconds) return;
            shownSecond = seconds;
            countdown.style.display = seconds > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (seconds > 0) countdown.text = seconds.ToString();
        }

        /// <summary>Makes the whole plate a button that says <paramref name="text"/>. Null makes it a plain plate again.</summary>
        public void SetTap(string text, Action tapped)
        {
            onTap = tapped;
            pickingMode = tapped != null ? PickingMode.Position : PickingMode.Ignore;
            if (tapText == text) return;
            tapText = text;
            playerName.text = text ?? shownName;
            EnableInClassList("plate--tap", text != null);
        }
    }
}
