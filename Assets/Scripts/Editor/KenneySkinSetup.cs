using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// =====================================================================
//  Gắn sẵn bộ ảnh Kenney (CC0) vào RustfallSkin.
//  Menu: Rustfall > Gắn bộ ảnh Kenney
//  Ảnh nằm ở Assets/Art/Kenney/ (SciFiRTS, Tanks, Robots).
//  Muốn đổi ảnh nào thì sửa danh sách bên dưới hoặc kéo thả trực tiếp trong Skin.
// =====================================================================
[InitializeOnLoad]
public static class KenneySkinSetup
{
    // Có thư mục ảnh Kenney nhưng chưa có Skin -> tự gắn 1 lần (không ghi đè skin bạn đã sửa)
    static KenneySkinSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!AssetDatabase.IsValidFolder("Assets/Art/Kenney")) return;
            if (AssetDatabase.LoadAssetAtPath<RustfallSkin>(RustfallSceneSetup.SkinPath) != null) return;
            if (Object.FindAnyObjectByType<World>() == null) return;
            Apply();
        };
    }

    const string K = "Assets/Art/Kenney/";
    const string Tile = K + "SciFiRTS/Tile/scifiTile_";
    const string Env = K + "SciFiRTS/Environment/scifiEnvironment_";
    const string Str = K + "SciFiRTS/Structure/scifiStructure_";
    const string Tank = K + "Tanks/";
    const string Bot = K + "Robots/";

    [MenuItem("Rustfall/Gắn bộ ảnh Kenney", priority = 21)]
    public static void Apply()
    {
        RustfallSceneSetup.CreateSkin();   // tạo skin + gắn vào World nếu chưa có
        var skin = AssetDatabase.LoadAssetAtPath<RustfallSkin>(RustfallSceneSetup.SkinPath);
        if (skin == null) { Debug.LogError("[Rustfall] Không tạo được RustfallSkin"); return; }

        Undo.RecordObject(skin, "Apply Kenney Skin");
        skin.useTileGround = false;   // mặt đất vẽ bằng code đẹp hơn; bật lại trong Skin nếu muốn ô gạch
        skin.tileWorldSize = 1f;

        // ---- Bãi tàu rơi: nền sáng xám xanh, mảnh vỡ + vết dầu
        skin.crashSite.groundTiles = S(Tank + "tileSand1", Tank + "tileSand2");
        skin.crashSite.groundTint = new Color(0.42f, 0.46f, 0.56f);
        skin.crashSite.decor = S(Tank + "oilSpill_small", Tank + "wireCrooked", Tank + "crateMetal_side");
        skin.crashSite.decorTint = Color.white;

        // ---- Đồi cát gỉ: đất cam + đá cam / quặng
        skin.rustDunes.groundTiles = S(Tile + "41", Tile + "42");
        skin.rustDunes.groundTint = new Color(0.78f, 0.62f, 0.58f);
        skin.rustDunes.obstacles = S(Env + "18", Env + "19", Env + "20", Env + "01", Env + "02");
        skin.rustDunes.obstacleTint = Color.white;
        skin.rustDunes.decor = S(Env + "17", Env + "15", Tank + "tracksSmall");
        skin.rustDunes.decorTint = new Color(1f, 1f, 1f, 0.85f);

        // ---- Cánh đồng pha lê: nền băng xanh + khối đá băng
        skin.crystalField.groundTiles = S(Tile + "13", Tile + "14");
        skin.crystalField.groundTint = new Color(0.38f, 0.46f, 0.82f);
        skin.crystalField.obstacles = S(Env + "04", Env + "05", Env + "06", Env + "07", Env + "08");
        skin.crystalField.obstacleTint = new Color(0.85f, 0.92f, 1f);
        skin.crystalField.decor = S(Env + "03");
        skin.crystalField.decorTint = new Color(0.8f, 0.9f, 1f);

        // ---- Đầm lầy độc: cỏ nhuộm tối + cây tím / nấm
        skin.toxicMarsh.groundTiles = S(Tank + "tileGrass1", Tank + "tileGrass2");
        skin.toxicMarsh.groundTint = new Color(0.32f, 0.45f, 0.30f);
        skin.toxicMarsh.obstacles = S(Env + "12", Env + "14", Env + "10");
        skin.toxicMarsh.obstacleTint = Color.white;
        skin.toxicMarsh.decor = S(Env + "11", Env + "13", Env + "16", Tank + "treeGreen_twigs");
        skin.toxicMarsh.decorTint = Color.white;

        // ---- Bãi phế liệu: nền cát nhuộm xám + thùng, rào, phuy sắt
        skin.scrapYard.groundTiles = S(Tank + "tileSand1", Tank + "tileSand2");
        skin.scrapYard.groundTint = new Color(0.46f, 0.42f, 0.40f);
        skin.scrapYard.obstacles = S(Tank + "crateMetal", Tank + "barricadeMetal", Tank + "barrelRust_top",
                                     Tank + "barrelBlack_top", Tank + "sandbagBrown_open");
        skin.scrapYard.obstacleTint = Color.white;
        skin.scrapYard.decor = S(Tank + "oilSpill_small", Tank + "tracksDouble", Tank + "wireStraight", Tank + "treeBrown_twigs");
        skin.scrapYard.decorTint = new Color(1f, 1f, 1f, 0.9f);

        // ---- Công trình
        skin.structureTint = new Color(0.72f, 0.76f, 0.84f);
        skin.crashPod = S1(Str + "07");
        skin.relayTower = S1(Str + "13");
        skin.monsterNest = null;                       // Kenney không có -> giữ hang vẽ bằng code
        skin.toxicPool = null;                         // giữ ao độc phát sáng vẽ bằng code
        skin.tarPit = S1(Tank + "oilSpill_large");
        skin.borderRocks = S(Env + "05", Env + "06", Env + "07");
        skin.borderTint = new Color(0.42f, 0.40f, 0.48f);

        // ---- Robot: ảnh Kenney quay mặt sang phải
        skin.robot = S1(Bot + "robot_3Dblue");
        skin.robotTint = new Color(0.55f, 0.85f, 1f);
        skin.robotFacesUp = false;
        skin.rotateRobot = true;
        skin.robotSize = 1.1f;

        EditorUtility.SetDirty(skin);
        AssetDatabase.SaveAssets();

        var world = Object.FindAnyObjectByType<World>();
        if (world != null) world.Build();
        Debug.Log("[Rustfall] Đã gắn bộ ảnh Kenney vào " + RustfallSceneSetup.SkinPath);
    }

    static Sprite[] S(params string[] paths)
    {
        var list = new List<Sprite>();
        foreach (var p in paths)
        {
            var s = S1(p);
            if (s != null) list.Add(s);
        }
        return list.ToArray();
    }

    // Nạp 1 ảnh; nếu chưa import dạng Sprite thì sửa import rồi nạp lại
    static Sprite S1(string pathNoExt)
    {
        string path = pathNoExt + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { Debug.LogWarning("[Rustfall] Không thấy ảnh: " + path); return null; }
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
