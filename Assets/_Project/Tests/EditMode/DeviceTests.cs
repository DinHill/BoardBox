using System.Collections.Generic;
using BaseGame.Core;
using NUnit.Framework;

namespace BaseGame.Tests
{
    /// <summary>The name, avatar and settings stay on the device until the player asks to forget them.</summary>
    public sealed class DeviceTests
    {
        /// <summary>A device in memory. A new profile on the same one is the next visit.</summary>
        private sealed class MemoryStore : IDeviceStore
        {
            public readonly Dictionary<string, string> Saved = new Dictionary<string, string>();
            public int Writes;

            public string Read(string key) => Saved.TryGetValue(key, out string value) ? value : null;

            public void Write(string key, string value)
            {
                Writes++;
                Saved[key] = value;
            }

            public void Delete(string key) => Saved.Remove(key);
        }

        private MemoryStore store;

        [SetUp]
        public void NewDevice() => store = new MemoryStore();

        [Test]
        public void Profile_NewDevice_IsNotKnown() => Assert.IsFalse(new PlayerProfile(store).IsKnown);

        [Test]
        public void Profile_NextVisit_StillKnowsNameAndAvatar()
        {
            new PlayerProfile(store).Save("Lucky Fox", "fox");

            var next = new PlayerProfile(store);

            Assert.IsTrue(next.IsKnown);
            Assert.AreEqual("Lucky Fox", next.Name);
            Assert.AreEqual("fox", next.Avatar);
        }

        [Test]
        public void Profile_ChangedAvatarOnly_IsSaved()
        {
            var profile = new PlayerProfile(store);
            profile.Save("Lucky Fox", "fox");
            profile.Save("Lucky Fox", "bear");
            Assert.AreEqual("bear", new PlayerProfile(store).Avatar);
        }

        [Test]
        public void Profile_SameAgain_WritesNothing()
        {
            var profile = new PlayerProfile(store);
            profile.Save("Lucky Fox", "fox");
            int before = store.Writes;
            profile.Save("Lucky Fox", "fox");
            Assert.AreEqual(before, store.Writes);
        }

        [TestCase("", "fox")]
        [TestCase("   ", "fox")]
        [TestCase("Lucky Fox", "")]
        public void Profile_HalfSaved_AsksAgain(string name, string avatar)
        {
            new PlayerProfile(store).Save(name, avatar);
            Assert.IsFalse(new PlayerProfile(store).IsKnown);
        }

        [Test]
        public void Settings_NextVisit_KeepsEveryChoice()
        {
            _ = new DeviceSettings(store, false) { VoiceVolume = 0.35f, HoldToTalk = true, InterfaceSize = 2, ReduceMotion = true, Vibration = false };

            var next = new DeviceSettings(store, false);

            Assert.AreEqual(0.35f, next.VoiceVolume, 0.001f);
            Assert.IsTrue(next.HoldToTalk);
            Assert.AreEqual(2, next.InterfaceSize);
            Assert.IsTrue(next.ReduceMotion);
            Assert.IsFalse(next.Vibration);
        }

        [Test]
        public void Settings_SoundAndMusic_StayAsChosenOnTheNextVisit()
        {
            _ = new DeviceSettings(store, false) { SoundVolume = 0f, MusicVolume = 0.65f };

            var next = new DeviceSettings(store, false);

            Assert.AreEqual(0f, next.SoundVolume);
            Assert.AreEqual(0.65f, next.MusicVolume, 0.001f);
        }

        [Test]
        public void Settings_Music_IsOffOnPhonesUntilChosen()
        {
            Assert.Greater(new DeviceSettings(store, false).MusicVolume, 0f);
            var phone = new DeviceSettings(store, false, true);
            Assert.AreEqual(0f, phone.MusicVolume);
            Assert.Greater(phone.SoundVolume, 0f);
            phone.MusicVolume = 0.3f;
            Assert.AreEqual(0.3f, new DeviceSettings(store, false, true).MusicVolume, 0.001f);
        }

        [Test]
        public void Settings_ReduceMotion_FollowsTheDeviceUntilChosen()
        {
            var settings = new DeviceSettings(store, true);
            Assert.IsTrue(settings.ReduceMotion);
            settings.ReduceMotion = false;
            Assert.IsFalse(new DeviceSettings(store, true).ReduceMotion);
        }

        [Test]
        public void Settings_BrokenValues_FallBackToNormal()
        {
            store.Write("voice-volume", "loud");
            store.Write("interface-size", "9");
            store.Write("vibration", "maybe");
            var settings = new DeviceSettings(store, false);
            Assert.AreEqual(1f, settings.VoiceVolume);
            Assert.AreEqual(1, settings.InterfaceSize);
            Assert.IsTrue(settings.Vibration);
        }

        [Test]
        public void KnownGames_StayKnownOnTheNextVisit()
        {
            var settings = new DeviceSettings(store, false);
            Assert.IsFalse(settings.KnowsGame("LastCard"));
            settings.KnowGame("LastCard");
            settings.KnowGame("FullMoon");
            settings.KnowGame("LastCard");

            var next = new DeviceSettings(store, false);

            Assert.IsTrue(next.KnowsGame("LastCard"));
            Assert.IsTrue(next.KnowsGame("FullMoon"));
            Assert.IsFalse(next.KnowsGame("Full"));
            Assert.AreEqual("LastCard,FullMoon", store.Saved["known-games"]);
        }

        [Test]
        public void Forget_LeavesNothingOnTheDevice()
        {
            var profile = new PlayerProfile(store);
            profile.Save("Lucky Fox", "fox");
            var settings = new DeviceSettings(store, false) { SoundVolume = 0.1f, MusicVolume = 0.1f, VoiceVolume = 0.5f, HoldToTalk = true, InterfaceSize = 0, ReduceMotion = true, Vibration = false };

            settings.KnowGame("LastCard");

            profile.Forget();
            settings.Forget();

            Assert.IsEmpty(store.Saved);
            Assert.IsFalse(profile.IsKnown);
        }
    }
}
