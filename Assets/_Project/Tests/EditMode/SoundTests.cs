using System;
using System.Collections.Generic;
using System.Linq;
using BaseGame.Core;
using BaseGame.Data;
using BaseGame.Gameplay;
using NUnit.Framework;
using UnityEditor;

namespace BaseGame.Tests
{
    /// <summary>Every sound exists, does not pile up, and the last seconds of a turn tick once each.</summary>
    public sealed class SoundTests
    {
        private const string SetPath = "Assets/_Project/ScriptableObjects/SoundSet.asset";
        private const float Frame = 0.1f;

        [Test]
        public void SoundSet_HasEverySoundOnceAndBothLoops()
        {
            var set = AssetDatabase.LoadAssetAtPath<SoundSet>(SetPath);
            Assert.IsNotNull(set);
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(SoundId)).Cast<SoundId>(), set.Entries.Select(entry => entry.Id));
            foreach (SoundSet.Entry entry in set.Entries)
            {
                Assert.IsNotNull(entry.Clip, $"{entry.Id} has no clip");
                Assert.Greater(entry.Volume, 0f, $"{entry.Id} is silent");
                Assert.IsTrue(entry.Clip.preloadAudioData, $"{entry.Id} would be missing the first time");
            }
            Assert.IsNotNull(set.Music(MusicId.Room));
            Assert.IsNotNull(set.Music(MusicId.Game));
            Assert.IsNull(set.Music(MusicId.None));
        }

        [Test]
        public void SoundSet_MusicIsNotLoadedBeforeItPlays()
        {
            var set = AssetDatabase.LoadAssetAtPath<SoundSet>(SetPath);
            Assert.IsFalse(set.Music(MusicId.Room).preloadAudioData);
            Assert.IsFalse(set.Music(MusicId.Game).preloadAudioData);
        }

        [Test]
        public void Loudness_GoesFromSilentToFull()
        {
            Assert.AreEqual(0f, SoundRules.Loudness(-1f));
            Assert.AreEqual(0f, SoundRules.Loudness(0f));
            Assert.AreEqual(1f, SoundRules.Loudness(1f));
            Assert.AreEqual(1f, SoundRules.Loudness(2f));
            Assert.Less(SoundRules.Loudness(0.5f), 0.5f);
        }

        [Test]
        public void MayPlay_SameSoundAtOnce_PlaysOnce()
        {
            var rules = new SoundRules();
            Assert.IsTrue(rules.MayPlay(SoundId.CoinPay, 10.0, 0.25f));
            Assert.IsFalse(rules.MayPlay(SoundId.CoinPay, 10.1, 0.25f));
            Assert.IsTrue(rules.MayPlay(SoundId.CoinPay, 10.3, 0.25f));
        }

        [Test]
        public void MayPlay_AnotherSound_IsNotHeldBack()
        {
            var rules = new SoundRules();
            Assert.IsTrue(rules.MayPlay(SoundId.CoinPay, 10.0, 0.25f));
            Assert.IsTrue(rules.MayPlay(SoundId.Step, 10.0, 0.25f));
        }

        [Test]
        public void LastSeconds_TicksOnceForEachOfTheLastFive() => CollectionAssert.AreEqual(new[] { 5, 4, 3, 2, 1 }, Heard(new LastSeconds(), 8f));

        [Test]
        public void LastSeconds_ShortDecision_StaysQuiet() => CollectionAssert.IsEmpty(Heard(new LastSeconds(), 4f));

        [Test]
        public void LastSeconds_NoTimer_StaysQuiet() => Assert.IsFalse(new LastSeconds().Tick(-1f));

        [Test]
        public void LastSeconds_NextTurn_TicksAgain()
        {
            var clock = new LastSeconds();
            Heard(clock, 8f);
            Assert.AreEqual(5, Heard(clock, 8f).Count);
        }

        // The whole seconds that were heard while the time ran out.
        private static List<int> Heard(LastSeconds clock, float seconds)
        {
            var heard = new List<int>();
            int frames = (int)Math.Round(seconds / Frame);
            for (int i = frames; i >= 0; i--)
            {
                float left = i * Frame;
                if (clock.Tick(left)) heard.Add((int)Math.Ceiling(left - 0.001f));
            }
            return heard;
        }
    }
}
