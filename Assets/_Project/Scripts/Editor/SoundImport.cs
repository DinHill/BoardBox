using UnityEditor;
using UnityEngine;

namespace BaseGame.EditorTools
{
    /// <summary>
    /// Import settings for Audio/. The short sounds are ready from the start and play without a delay. The two music loops
    /// are only loaded while they play, so a phone without music never spends memory on them.
    /// </summary>
    internal sealed class SoundImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/_Project/Audio/") || !assetImporter.importSettingsMissing) return;
            var importer = (AudioImporter)assetImporter;
            bool isMusic = assetPath.Contains("/music-");
            importer.forceToMono = true;
            importer.loadInBackground = isMusic;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            // Web builds always use AAC.
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = isMusic ? 0.5f : 0.7f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = !isMusic;
            importer.defaultSampleSettings = settings;
        }
    }
}
