using System.Globalization;

namespace BaseGame.Core
{
    /// <summary>The Settings panel's choices, kept on this device. Each one is saved as soon as it changes.</summary>
    public sealed class DeviceSettings
    {
        /// <summary>The Interface size choices: small, normal and large.</summary>
        public const int SizeCount = 3;
        private const int NormalSize = 1;

        private const string VoiceKey = "voice-volume";
        private const string HoldKey = "hold-to-talk";
        private const string SizeKey = "interface-size";
        private const string MotionKey = "reduce-motion";
        private const string VibrationKey = "vibration";

        private readonly IDeviceStore store;
        private readonly bool deviceReducesMotion;

        /// <param name="deviceReducesMotion">What the device asks for. It counts until the player chooses here.</param>
        public DeviceSettings(IDeviceStore store, bool deviceReducesMotion)
        {
            this.store = store;
            this.deviceReducesMotion = deviceReducesMotion;
        }

        /// <summary>How loud everyone's voice is, from 0 to 1.</summary>
        public float VoiceVolume
        {
            get => float.TryParse(store.Read(VoiceKey), NumberStyles.Float, CultureInfo.InvariantCulture, out float volume) && volume >= 0f && volume <= 1f ? volume : 1f;
            set => store.Write(VoiceKey, value.ToString("0.##", CultureInfo.InvariantCulture));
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

        /// <summary>Back to how a new player finds them.</summary>
        public void Forget()
        {
            foreach (string key in new[] { VoiceKey, HoldKey, SizeKey, MotionKey, VibrationKey }) store.Delete(key);
        }

        private bool ReadSwitch(string key, bool usual) => store.Read(key) switch { "on" => true, "off" => false, _ => usual };

        private void WriteSwitch(string key, bool on) => store.Write(key, on ? "on" : "off");
    }
}
