using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>Nickname and avatar, then into the room.</summary>
    public sealed class NameScreen : UiScreen
    {
        private const int MinLength = 2;

        private readonly TextField nickname;
        private readonly AvatarView preview;
        private readonly Button join;
        private readonly List<Button> choices = new List<Button>();
        private int avatar;

        public NameScreen(UIService ui, VisualElement root) : base(ui, root)
        {
            nickname = root.Q<TextField>("nickname");
            preview = root.Q<AvatarView>("preview");
            join = root.Q<Button>("join");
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
            nickname.RegisterCallback<KeyDownEvent>(key =>
            {
                if (key.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Join();
            }, TrickleDown.TrickleDown);
            root.Q<Button>("random").clicked += Randomize;
            root.Q<Button>("back").clicked += () => ui.Show(ScreenId.Home);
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
            join.text = Ui.IsChangingProfile ? UiText.SaveProfile : UiText.JoinRoom;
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

        private void Join()
        {
            if (Nickname.Length >= MinLength) Ui.UseProfile(Nickname, Avatar);
        }

        private void RefreshJoin() => join.SetEnabled(Nickname.Length >= MinLength);

        private void Pick(int index)
        {
            avatar = index;
            preview.Avatar = UiText.Avatars[index];
            for (int i = 0; i < choices.Count; i++) choices[i].EnableInClassList("avatar-choice--on", i == index);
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
