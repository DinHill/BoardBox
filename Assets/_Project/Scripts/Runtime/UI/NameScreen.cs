using System.Collections.Generic;
using System.Text;
using BaseGame.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>Nickname, avatar and year of birth: the first thing a new player sees. Later only the nickname and avatar, to change them.</summary>
    public sealed class NameScreen : UiScreen
    {
        private const int MinLength = 2;

        private readonly TextField nickname;
        private readonly AvatarView preview;
        private readonly VisualElement ageField;
        private readonly TextField year;
        private readonly Button back;
        private readonly Button join;
        private readonly List<Button> choices = new List<Button>();
        private int avatar;

        public NameScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            nickname = root.Q<TextField>("nickname");
            preview = root.Q<AvatarView>("preview");
            join = root.Q<Button>("join");
            back = root.Q<Button>("back");
            ageField = root.Q("age");
            year = root.Q<TextField>("year");
            year.keyboardType = TouchScreenKeyboardType.NumberPad;
            year.textEdition.placeholder = UiText.YearExample;
            preview.Seat = 0;

            VisualElement grid = root.Q("avatars");
            for (int i = 0; i < UiText.Avatars.Length; i++)
            {
                int index = i;
                var button = new Button(() => Pick(index)) { tooltip = UiText.Avatars[i] };
                button.RemoveFromClassList(Button.ussClassName);
                button.AddToClassList("avatar-choice");
                var picture = new VisualElement { pickingMode = PickingMode.Ignore };
                picture.AddToClassList("avatar-choice__picture");
                picture.AddToClassList("avatar-" + UiText.Avatars[i]);
                button.Add(picture);
                grid.Add(button);
                choices.Add(button);
            }

            nickname.RegisterValueChangedCallback(change =>
            {
                string clean = Clean(change.newValue);
                if (clean != change.newValue) nickname.SetValueWithoutNotify(clean);
                RefreshJoin();
            });
            year.RegisterValueChangedCallback(change =>
            {
                string digits = Digits(change.newValue);
                if (digits != change.newValue) year.SetValueWithoutNotify(digits);
                RefreshJoin();
            });
            nickname.RegisterCallback<KeyDownEvent>(JoinOnEnter, TrickleDown.TrickleDown);
            year.RegisterCallback<KeyDownEvent>(JoinOnEnter, TrickleDown.TrickleDown);
            root.Q<Button>("random").clicked += Randomize;
            back.clicked += () => ui.Show(ScreenId.Home);
            join.clicked += Join;
            Randomize();
        }

        // Someone who played here before sees their own name and avatar.
        public override void OnShow()
        {
            if (Ui.Profile.IsKnown)
            {
                int known = System.Array.IndexOf(UiText.Avatars, Ui.Profile.Avatar);
                if (known >= 0) Pick(known);
                nickname.value = Ui.Profile.Name;
            }
            // A new player has nowhere to go back to, and is asked for the year once.
            back.style.visibility = Ui.IsNewHere ? Visibility.Hidden : Visibility.Visible;
            ageField.style.display = AsksAge ? DisplayStyle.Flex : DisplayStyle.None;
            year.SetValueWithoutNotify(string.Empty);
            join.text = Ui.IsRoomWaiting ? UiText.JoinRoom : Ui.IsNewHere ? UiText.Continue : UiText.SaveProfile;
            RefreshJoin();
        }

        public string Nickname => nickname.value.Trim();
        public string Avatar => UiText.Avatars[avatar];

        /// <summary>A new random name and avatar: "Lucky Panda".</summary>
        public void Randomize()
        {
            Pick(Random.Range(0, UiText.Avatars.Length));
            string animal = UiText.Avatars[avatar];
            nickname.value = UiText.NameAdjectives[Random.Range(0, UiText.NameAdjectives.Length)]
                + " " + char.ToUpperInvariant(animal[0]) + animal.Substring(1);
            RefreshJoin();
        }

        private static bool AsksAge => AgeAnswer.Current == AgeGroup.NotAsked;

        private bool IsReady(out int birthYear)
        {
            birthYear = 0;
            return Nickname.Length >= MinLength && (!AsksAge || AgeAnswer.IsYear(year.value, System.DateTime.Now.Year, out birthYear));
        }

        private void JoinOnEnter(KeyDownEvent key)
        {
            if (key.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Join();
        }

        private void Join()
        {
            if (!IsReady(out int birthYear)) return;
            if (AsksAge) Ui.UseBirthYear(birthYear);
            Ui.UseProfile(Nickname, Avatar);
        }

        private void RefreshJoin() => join.SetEnabled(IsReady(out _));

        private void Pick(int index)
        {
            avatar = index;
            preview.Avatar = UiText.Avatars[index];
            for (int i = 0; i < choices.Count; i++) choices[i].EnableInClassList("avatar-choice--on", i == index);
        }

        private static string Digits(string typed)
        {
            var digits = new StringBuilder(typed.Length);
            foreach (char c in typed)
            {
                if (c is >= '0' and <= '9') digits.Append(c);
            }
            return digits.ToString();
        }

        // Letters (with Vietnamese accents), numbers and spaces only.
        private static string Clean(string typed)
        {
            var clean = new StringBuilder(typed.Length);
            foreach (char c in typed)
            {
                if (char.IsLetterOrDigit(c) || c == ' ' || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) clean.Append(c);
            }
            return clean.ToString();
        }
    }
}
