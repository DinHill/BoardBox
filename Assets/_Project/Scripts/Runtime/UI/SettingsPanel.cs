using System;
using BaseGame.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace BaseGame.UI
{
    /// <summary>
    /// Settings over the current screen. Every choice works at once and is remembered on this device
    /// (<see cref="DeviceSettings"/>).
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
        private readonly Button close;
        private VisualElement opener;
        private readonly SegmentedChoice size;
        private readonly VolumeSlider sound;
        private readonly VolumeSlider music;
        private readonly VolumeSlider voice;
        private readonly SwitchToggle hold;
        private readonly SwitchToggle motion;
        private readonly SwitchToggle vibration;

        public SettingsPanel(UIService ui, VisualElement veil, VisualElement content)
        {
            this.ui = ui;
            this.veil = veil;
            veil.Add(content);
            close = veil.Q<Button>("close");
            close.clicked += Hide;
            ui.BindFullscreen(veil.Q<Button>("fullscreen"));
            // Tapping beside the panel closes it.
            veil.RegisterCallback<ClickEvent>(click => { if (click.target == veil) Hide(); });

            size = veil.Q<SegmentedChoice>("size");
            size.SetChoices(SizeNames, 1);
            size.OnPicked += index =>
            {
                ui.Settings.InterfaceSize = index;
                ui.SetInterfaceSize(Sizes[index]);
            };

            sound = new VolumeSlider(veil.Q<Slider>("sound"), ui.Sounds.SetSoundVolume, volume =>
            {
                ui.Settings.SoundVolume = volume;
                // So you hear how loud it is now.
                ui.Sounds.Play(SoundId.CardPlay);
            });
            music = new VolumeSlider(veil.Q<Slider>("music"), ui.Sounds.SetMusicVolume, volume => ui.Settings.MusicVolume = volume);
            voice = new VolumeSlider(veil.Q<Slider>("voice-volume"), ui.SetVoiceVolume, volume => ui.Settings.VoiceVolume = volume);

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
            var version = veil.Q<Label>("version");
            version.text = "Version " + Application.version;
            var stats = new Label();
            stats.AddToClassList("caption");
            stats.AddToClassList("settings__stats");
            stats.style.whiteSpace = WhiteSpace.Normal;
            version.parent.parent.Add(stats);
            int frame = Time.frameCount;
            float last = Time.realtimeSinceStartup;
            stats.schedule.Execute(() =>
            {
                float now = Time.realtimeSinceStartup;
                if (IsOpen && now > last)
                {
                    float fps = (Time.frameCount - frame) / (now - last);
                    long memory = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576;
                    stats.text = $"{fps:0} FPS  /  {memory} MB allocated by Unity";
#if UNITY_WEBGL && !UNITY_EDITOR
                    stats.text += "\n" + BaseGame.Core.Online.WebTransport.BoardBoxStats();
#endif
                }
                frame = Time.frameCount;
                last = now;
            }).Every(1000);
            if (Application.platform == RuntimePlatform.WebGLPlayer && Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out Uri site))
            {
                veil.Q<Button>("privacy").clicked += () => Application.OpenURL(new Uri(site, "/privacy").AbsoluteUri);
                veil.Q<Button>("terms").clicked += () => Application.OpenURL(new Uri(site, "/terms").AbsoluteUri);
            }
            else veil.Q("policies").style.display = DisplayStyle.None;
        }

        public bool IsOpen { get; private set; }

        /// <summary>Shows and applies what this device remembers.</summary>
        public void Load()
        {
            DeviceSettings saved = ui.Settings;
            size.Select(saved.InterfaceSize);
            ui.SetInterfaceSize(Sizes[saved.InterfaceSize]);
            sound.Load(saved.SoundVolume);
            music.Load(saved.MusicVolume);
            voice.Load(saved.VoiceVolume);
            hold.SetWithoutNotify(saved.HoldToTalk);
            ui.SetHoldToTalk(saved.HoldToTalk);
            motion.SetWithoutNotify(saved.ReduceMotion);
            ui.SetReducedMotion(saved.ReduceMotion);
            vibration.SetWithoutNotify(saved.Vibration);
        }

        public void Show()
        {
            if (!IsOpen) opener = veil.panel?.focusController.focusedElement as VisualElement;
            IsOpen = true;
            veil.AddToClassList(OpenClass);
            close.schedule.Execute(() => { if (IsOpen && !ui.Dialog.IsOpen) close.Focus(); });
        }

        public void Hide()
        {
            IsOpen = false;
            veil.RemoveFromClassList(OpenClass);
            if (opener?.panel != null && opener.canGrabFocus) opener.Focus();
            opener = null;
        }

        /// <summary>A slider from 0 to 100 that works at once, and is saved when it rests.</summary>
        private sealed class VolumeSlider
        {
            private readonly Slider slider;
            private readonly Action<float> apply;
            private readonly IVisualElementScheduledItem save;

            public VolumeSlider(Slider slider, Action<float> apply, Action<float> save)
            {
                this.slider = slider;
                this.apply = apply;
                this.save = slider.schedule.Execute(() => save(slider.value / 100f));
                this.save.Pause();
                slider.RegisterValueChangedCallback(change =>
                {
                    apply(change.newValue / 100f);
                    this.save.ExecuteLater(SaveDelayMs);
                });
            }

            public void Load(float volume)
            {
                save.Pause();
                slider.SetValueWithoutNotify(volume * 100f);
                apply(volume);
            }
        }
    }
}
