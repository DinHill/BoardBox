using System;
using System.Collections.Generic;
using BaseGame.Core;
using UnityEngine;

namespace BaseGame.Data
{
    /// <summary>The clip and the loudness of every sound, and how the music behaves. The asset is ScriptableObjects/SoundSet.</summary>
    [CreateAssetMenu(menuName = "BaseGame/Sound Set")]
    public sealed class SoundSet : ScriptableObject
    {
        /// <summary>One sound.</summary>
        [Serializable]
        public sealed class Entry
        {
            [SerializeField] private SoundId id;
            [SerializeField] private AudioClip clip;
            [SerializeField, Range(0f, 1f)] private float volume = 1f;
            [Tooltip("Each time a little higher or lower, so a sound that comes often does not get tiring. 0.05 is 5%.")]
            [SerializeField, Range(0f, 0.2f)] private float pitchSpread;
            [Tooltip("Seconds before the same sound can play again.")]
            [SerializeField, Min(0f)] private float gap = 0.05f;

            public Entry(SoundId id, AudioClip clip, float pitchSpread, float gap)
            {
                this.id = id;
                this.clip = clip;
                this.pitchSpread = pitchSpread;
                this.gap = gap;
            }

            public SoundId Id => id;
            public AudioClip Clip => clip;
            public float Volume => volume;
            public float PitchSpread => pitchSpread;
            public float Gap => gap;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        [Header("Music")]
        [Tooltip("For the first screen, the room and the results.")]
        [SerializeField] private AudioClip roomMusic;
        [Tooltip("For the games.")]
        [SerializeField] private AudioClip gameMusic;
        [Tooltip("What is left of the music while somebody talks in voice chat.")]
        [SerializeField, Range(0f, 1f)] private float duckedMusic = 0.5f;
        [Tooltip("Seconds for the music to fade in, fade out or make room for a voice.")]
        [SerializeField, Min(0.01f)] private float musicFade = 1.2f;

        [Header("Other players")]
        [Tooltip("How loud the moves of the others are, next to your own.")]
        [SerializeField, Range(0f, 1f)] private float othersVolume = 0.6f;

        public IReadOnlyList<Entry> Entries => entries;
        public float DuckedMusic => duckedMusic;
        public float MusicFade => musicFade;
        public float OthersVolume => othersVolume;

        /// <summary>The loop for a place, or null for silence.</summary>
        public AudioClip Music(MusicId id) => id switch { MusicId.Room => roomMusic, MusicId.Game => gameMusic, _ => null };

        /// <summary>Fills the asset. For the editor tool that makes it.</summary>
        public void Set(IEnumerable<Entry> sounds, AudioClip room, AudioClip game)
        {
            entries = new List<Entry>(sounds);
            roomMusic = room;
            gameMusic = game;
        }
    }
}
