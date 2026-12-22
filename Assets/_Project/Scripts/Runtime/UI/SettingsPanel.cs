using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// Settings over the current screen. In the draft Voice, Hold V to talk, Interface size and
    /// Reduce motion do something, and nothing is saved.
    /// </summary>
    public sealed class SettingsPanel
    {
        private const string OpenClass = "veil--open";
        private static readonly string[] SizeNames = { "Small", "Normal", "Large" };
        private static readonly float[] Sizes = { 0.9f, 1f, 1.15f };

        private readonly VisualElement veil;

        public SettingsPanel(UIService ui, VisualElement veil, VisualElement content)
        {
            this.veil = veil;
            veil.Add(content);
            veil.Q<Button>("close").clicked += Hide;

            var size = veil.Q<SegmentedChoice>("size");
            size.SetChoices(SizeNames, 1);
            size.OnPicked += index => ui.SetInterfaceSize(Sizes[index]);

            veil.Q<Slider>("voice-volume").RegisterValueChangedCallback(change => ui.SetVoiceVolume(change.newValue / 100f));
            veil.Q<SwitchToggle>("hold").OnChanged += ui.SetHoldToTalk;
            // Phones have no V key.
            if (Application.isMobilePlatform) veil.Q("hold-row").style.display = DisplayStyle.None;
            veil.Q<SwitchToggle>("motion").OnChanged += ui.SetReducedMotion;
            veil.Q<SwitchToggle>("vibration").SetWithoutNotify(true);
            veil.Q<Button>("forget").clicked += () => ui.Dialog.Show(UiText.ForgetTitle, UiText.ForgetText, "Forget me", ui.Forget, "Cancel", danger: true);
            veil.Q<Label>("version").text = "Version " + Application.version;
        }

        public bool IsOpen { get; private set; }

        public void Show()
        {
            IsOpen = true;
            veil.AddToClassList(OpenClass);
        }

        public void Hide()
        {
            IsOpen = false;
            veil.RemoveFromClassList(OpenClass);
        }
    }
}
