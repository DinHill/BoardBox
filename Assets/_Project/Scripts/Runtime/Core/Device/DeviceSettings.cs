using System;
using System.Globalization;

namespace BaseGame.Core
{
    /// <summary>The Settings panel's choices, kept on this device. Each one is saved as soon as it changes.</summary>
    public sealed class DeviceSettings
    {
        /// <summary>The Interface size choices: small, normal and large.</summary>
        public const int SizeCount = 3;
        private const int NormalSize = 1;

        private const float UsualSound = 0.8f;
        private const float UsualMusic = 0.4f;

        private const char Comma = ',';

        private const string SoundKey = "sound-volume";
        private const string MusicKey = "music-volume";
        private const string VoiceKey = "voice-volume";
        private const string HoldKey = "hold-to-talk";
        private const string SizeKey = "interface-size";
        private const string MotionKey = "reduce-motion";
        private const string VibrationKey = "vibration";
        private const string GamesKey = "known-games";

        private readonly IDeviceStore store;
        private readonly bool deviceReducesMotion;
        private readonly bool isPhone;

        /// <param name="deviceReducesMotion">What the device asks for. It counts until the player chooses here.</param>
        /// <param name="isPhone">Phones start without music.</param>
        public DeviceSettings(IDeviceStore store, bool deviceReducesMotion, bool isPhone = false)
        {
            this.store = store;
            this.deviceReducesMotion = deviceReducesMotion;
            this.isPhone = isPhone;
        }

        /// <summary>How loud the game's sounds are, from 0 to 1.</summary>
        public float SoundVolume
        {
            get => ReadVolume(SoundKey, UsualSound);
            set => WriteVolume(SoundKey, value);
        }

        /// <summary>How loud the music is, from 0 to 1. Off on phones until the player wants it.</summary>
        public float MusicVolume
        {
            get => ReadVolume(MusicKey, isPhone ? 0f : UsualMusic);
            set => WriteVolume(MusicKey, value);
        }

        /// <summary>How loud everyone's voice is, from 0 to 1.</summary>
        public float VoiceVolume
        {
            get => ReadVolume(VoiceKey, 1f);
            set => WriteVolume(VoiceKey, value);
        }

        public bool HoldToTalk
        {
            get => ReadSwitch(HoldKey, false);
            set => WriteSwitch(HoldKey, value);
        }

        /// <summary>0 for small, 1 for normal, 2 for large.</summary>
        public int InterfaceSize
        {
            get => int.TryParse(store.Read(SizeKey), out int size) && size >= 0 && size < SizeCount ? size : NormalSize;
            set => store.Write(SizeKey, value.ToString(CultureInfo.InvariantCulture));
        }

        public bool ReduceMotion
        {
            get => ReadSwitch(MotionKey, deviceReducesMotion);
            set => WriteSwitch(MotionKey, value);
        }

        public bool Vibration
        {
            get => ReadSwitch(VibrationKey, true);
            set => WriteSwitch(VibrationKey, value);
        }

        /// <summary>True when this device has seen how a game works, or has sat at its table before.</summary>
        public bool KnowsGame(string game) => Array.IndexOf((store.Read(GamesKey) ?? string.Empty).Split(Comma), game) >= 0;

        /// <summary>From now on the game is no news on this device.</summary>
        public void KnowGame(string game)
        {
            if (KnowsGame(game)) return;
            string known = store.Read(GamesKey);
            store.Write(GamesKey, string.IsNullOrEmpty(known) ? game : known + Comma + game);
        }

        /// <summary>Back to how a new player finds them.</summary>
        public void Forget()
        {
            foreach (string key in new[] { SoundKey, MusicKey, VoiceKey, HoldKey, SizeKey, MotionKey, VibrationKey, GamesKey }) store.Delete(key);
        }

        private float ReadVolume(string key, float usual) =>
            float.TryParse(store.Read(key), NumberStyles.Float, CultureInfo.InvariantCulture, out float volume) && volume >= 0f && volume <= 1f ? volume : usual;

        private void WriteVolume(string key, float volume) => store.Write(key, volume.ToString("0.##", CultureInfo.InvariantCulture));

        private bool ReadSwitch(string key, bool usual) => store.Read(key) switch { "on" => true, "off" => false, _ => usual };

        private void WriteSwitch(string key, bool on) => store.Write(key, on ? "on" : "off");
    }
}
