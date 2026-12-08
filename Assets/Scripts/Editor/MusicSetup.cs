using UnityEditor;
using UnityEngine;

// =====================================================================
//  Nhạc nền trong Assets/Audio/Music:
//   - Import dạng Streaming (bài dài, không giải nén hết vào bộ nhớ).
//   - Tự gắn vào RustfallSkin 1 lần nếu ô nhạc còn trống:
//       airy.mp3               -> nhạc menu
//       space_battle_bpm130.mp3 -> nhạc chiến đấu
//   Muốn đổi bài: kéo thả file khác vào ô Music Menu / Music Battle của Skin.
// =====================================================================
[InitializeOnLoad]
public class MusicSetup : AssetPostprocessor
{
    const string Folder = "Assets/Audio/Music/";
    const string MenuTrack = Folder + "airy.mp3";
    const string BattleTrack = Folder + "space_battle_bpm130.mp3";

    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var ai = (AudioImporter)assetImporter;
        var s = ai.defaultSampleSettings;
        s.loadType = AudioClipLoadType.Streaming;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.7f;
        ai.defaultSampleSettings = s;
        ai.loadInBackground = true;
    }

    static MusicSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var skin = AssetDatabase.LoadAssetAtPath<RustfallSkin>(RustfallSceneSetup.SkinPath);
            if (skin == null) return;
            bool changed = false;
            if (skin.musicMenu == null)
            {
                skin.musicMenu = AssetDatabase.LoadAssetAtPath<AudioClip>(MenuTrack);
                changed |= skin.musicMenu != null;
            }
            if (skin.musicBattle == null)
            {
                skin.musicBattle = AssetDatabase.LoadAssetAtPath<AudioClip>(BattleTrack);
                changed |= skin.musicBattle != null;
            }
            if (changed)
            {
                EditorUtility.SetDirty(skin);
                AssetDatabase.SaveAssets();
                Debug.Log("[Rustfall] Đã gắn nhạc nền: menu = airy, chiến đấu = space battle");
            }
        };
    }
}
