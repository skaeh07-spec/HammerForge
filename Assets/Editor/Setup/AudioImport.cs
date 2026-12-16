using UnityEditor;
using UnityEngine;

namespace HammerForge.EditorTools
{
    /// Resources/Audio: 배경음은 스트리밍(Vorbis), 효과음은 메모리에 바로(ADPCM)
    public class AudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("Resources/Audio/")) return;
            var imp = (AudioImporter)assetImporter;
            bool bgm = System.IO.Path.GetFileName(assetPath).StartsWith("bgm_");
            imp.forceToMono = true;
            var s = imp.defaultSampleSettings;
            if (bgm) { s.loadType = AudioClipLoadType.Streaming; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.5f; }
            else { s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.ADPCM; }
            imp.defaultSampleSettings = s;
            imp.loadInBackground = bgm;
        }
    }
}
