using BaseGame.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// Settings over the current screen. Every choice works at once and is remembered on this device
    /// (<see cref="DeviceSettings"/>). The sound and music sliders stay hidden until the game has sounds.
    /// </summary>
    public sealed class SettingsPanel
    {
        private const string OpenClass = "veil--open";

        // A slider changes many times while it is dragged. One save after it rests is enough.
        private const int SaveDelayMs = 400;
        private static readonly string[] SizeNames = { "Small", "Normal", "Large" };
        private static readonly float[] Sizes = { 0.9f, 1f, 1.15f };

        private readonly UIService ui;
        private readonly VisualElement veil;
        private readonly SegmentedChoice size;
        private readonly Slider voice;
        private readonly SwitchToggle hold;
        private readonly SwitchToggle motion;
        private readonly SwitchToggle vibration;
        private readonly IVisualElementScheduledItem saveVoice;

        public SettingsPanel(UIService ui, VisualElement veil, VisualElement content)
        {
            this.ui = ui;
            this.veil = veil;
            veil.Add(content);
            veil.Q<Button>("close").clicked += Hide;
            // Tapping beside the panel closes it.
            veil.RegisterCallback<ClickEvent>(click => { if (click.target == veil) Hide(); });

            size = veil.Q<SegmentedChoice>("size");
            size.SetChoices(SizeNames, 1);
            size.OnPicked += index =>
            {
                ui.Settings.InterfaceSize = index;
                ui.SetInterfaceSize(Sizes[index]);
            };

            voice = veil.Q<Slider>("voice-volume");
            saveVoice = veil.schedule.Execute(() => ui.Settings.VoiceVolume = voice.value / 100f);
            saveVoice.Pause();
            voice.RegisterValueChangedCallback(change =>
            {
                ui.SetVoiceVolume(change.newValue / 100f);
                saveVoice.ExecuteLater(SaveDelayMs);
            });

            hold = veil.Q<SwitchToggle>("hold");
            hold.OnChanged += on =>
            {
                ui.Settings.HoldToTalk = on;
                ui.SetHoldToTalk(on);
            };
            motion = veil.Q<SwitchToggle>("motion");
            motion.OnChanged += on =>
            {
                ui.Settings.ReduceMotion = on;
                ui.SetReducedMotion(on);
            };
            vibration = veil.Q<SwitchToggle>("vibration");
            vibration.OnChanged += on => ui.Settings.Vibration = on;

            // Phones have no V key, and only phones buzz.
            veil.Q("hold-row").style.display = Application.isMobilePlatform ? DisplayStyle.None : DisplayStyle.Flex;
            veil.Q("vibration-row").style.display = Application.isMobilePlatform ? DisplayStyle.Flex : DisplayStyle.None;
            veil.Q<Button>("forget").clicked += () => ui.Dialog.Show(UiText.ForgetTitle, UiText.ForgetText, "Forget me", ui.Forget, "Cancel", danger: true);
            veil.Q<Label>("version").text = "Version " + Application.version;
        }

        public bool IsOpen { get; private set; }

        /// <summary>Shows and applies what this device remembers.</summary>
        public void Load()
        {
            DeviceSettings saved = ui.Settings;
            size.Select(saved.InterfaceSize);
            ui.SetInterfaceSize(Sizes[saved.InterfaceSize]);
            saveVoice.Pause();
            voice.SetValueWithoutNotify(saved.VoiceVolume * 100f);
            ui.SetVoiceVolume(saved.VoiceVolume);
            hold.SetWithoutNotify(saved.HoldToTalk);
            ui.SetHoldToTalk(saved.HoldToTalk);
            motion.SetWithoutNotify(saved.ReduceMotion);
            ui.SetReducedMotion(saved.ReduceMotion);
            vibration.SetWithoutNotify(saved.Vibration);
        }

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
