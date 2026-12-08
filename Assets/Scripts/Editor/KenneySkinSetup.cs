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
            var existing = AssetDatabase.LoadAssetAtPath<RustfallSkin>(RustfallSceneSetup.SkinPath);
            if (existing == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Art/Kenney")) return;
                if (Object.FindAnyObjectByType<World>() == null) return;
                Apply();
                return;
            }
            // Skin đã có nhưng chưa gắn âm thanh / UI mà thư mục đã có -> gắn 1 lần
            bool hasNew = AssetDatabase.IsValidFolder("Assets/Audio/Kenney") || AssetDatabase.IsValidFolder("Assets/Art/KenneyUI");
            bool empty = (existing.sfxShoot == null || existing.sfxShoot.Length == 0) && existing.uiButton == null;
            if (hasNew && empty) ApplyUiAudio(existing);

            // skin tạo từ bản cũ -> bổ sung các ô mới thêm sau
            bool changed = false;
            if (existing.supplyCrate == null && AssetDatabase.IsValidFolder("Assets/Art/Kenney"))
            {
                existing.supplyCrate = S1(Tank + "crateWood");     // thùng tiếp tế
                changed = true;
            }
            if (existing.uiPanelHeaderAlt == null && AssetDatabase.IsValidFolder("Assets/Art/KenneyUI"))
            {
                existing.uiPanelHeaderAlt = U("Blue/button_square_header_notch_rectangle_screws");   // bảng tab xanh
                changed = true;
            }
            if (changed)
            {
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
            }
            // gói quái / âm thanh va chạm mới tải -> gắn 1 lần
            bool needMonsters = existing.crawlerLook == null || existing.crawlerLook.body == null
                                || existing.monsterPresetVersion < MonsterPresetVersion;
            bool needImpact = existing.sfxHit == null || existing.sfxHit.Length == 0;
            if ((needMonsters && AssetDatabase.IsValidFolder("Assets/Art/Kenney/Monsters")) ||
                (needImpact && AssetDatabase.IsValidFolder("Assets/Audio/Kenney/Impact")))
                ApplyMonstersAndImpact(existing);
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
        skin.supplyCrate = S1(Tank + "crateWood");
        skin.borderRocks = S(Env + "05", Env + "06", Env + "07");
        skin.borderTint = new Color(0.42f, 0.40f, 0.48f);

        // ---- Robot: ảnh Kenney quay mặt sang phải
        skin.robot = S1(Bot + "robot_3Dblue");
        skin.robotTint = new Color(0.55f, 0.85f, 1f);
        skin.robotFacesUp = false;
        skin.rotateRobot = true;
        skin.robotSize = 1.1f;

        ApplyUiAudio(skin);
        ApplyMonstersAndImpact(skin);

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

    // ---------------- Âm thanh (Kenney Sci-Fi Sounds) + giao diện (Kenney UI Pack Space) ----------------
    const string Ui = "Assets/Art/KenneyUI/";
    const string Au = "Assets/Audio/Kenney/SciFi/";

    [MenuItem("Rustfall/Gắn âm thanh + UI Kenney", priority = 22)]
    public static void ApplyUiAudioMenu()
    {
        var skin = AssetDatabase.LoadAssetAtPath<RustfallSkin>(RustfallSceneSetup.SkinPath);
        if (skin == null) { Apply(); return; }
        ApplyUiAudio(skin);
    }

    public static void ApplyUiAudio(RustfallSkin skin)
    {
        Undo.RecordObject(skin, "Apply Kenney UI + Audio");

        // Giao diện
        skin.uiFontLatin = AssetDatabase.LoadAssetAtPath<Font>(Ui + "Font/Kenney Future.ttf");
        skin.uiBarBack = U("Extra/bar_shadow_round_large");
        skin.uiHpFill = U("Red/bar_round_gloss_large");
        skin.uiXpFill = U("Blue/bar_round_gloss_large");
        skin.uiButton = U("Extra/button_rectangle_depth");
        skin.uiSlot = U("Extra/panel_square_screws");
        skin.uiPanelHeader = U("Red/button_square_header_blade_rectangle_screws");
        skin.uiPanelHeaderAlt = U("Blue/button_square_header_notch_rectangle_screws");
        skin.uiPanelHeaderBand = 24f;

        // Âm thanh: tiếng ngắn cho sự kiện liên tục, tiếng dài làm nền
        skin.sfxShoot = A("laserSmall_000", "laserSmall_001", "laserSmall_002", "laserSmall_003", "laserSmall_004");
        skin.sfxMissile = A("doorOpen_000", "doorOpen_001", "doorOpen_002");
        skin.sfxExplode = A("explosionCrunch_000", "explosionCrunch_001", "explosionCrunch_002", "explosionCrunch_003");
        skin.sfxZap = A("forceField_000", "forceField_001", "forceField_004");
        skin.sfxSaw = A("impactMetal_000", "impactMetal_001", "impactMetal_002", "impactMetal_003", "impactMetal_004");
        skin.sfxEnemyDie = A("slime_000");
        skin.sfxEliteDie = A("lowFrequency_explosion_000");
        skin.sfxHurt = A("lowFrequency_explosion_001");
        skin.sfxPickup = A("laserRetro_000", "laserRetro_001", "laserRetro_002", "laserRetro_003", "laserRetro_004");
        skin.sfxLevelUp = A("forceField_003");
        skin.sfxCardPick = A("doorClose_000");
        skin.sfxHeal = A("forceField_002");
        skin.sfxGameOver = A("explosionCrunch_004");
        skin.sfxClick = A("doorClose_001");
        skin.ambience = AssetDatabase.LoadAssetAtPath<AudioClip>(Au + "spaceEngineLow_002.ogg");
        // ApplyUiAudio đặt tiếng sci-fi mặc định; nếu đã có gói va chạm thì giữ tiếng va chạm
        if (AssetDatabase.IsValidFolder("Assets/Audio/Kenney/Impact")) ApplyImpactOnly(skin);
        skin.ambienceVolume = 0.1f;

        EditorUtility.SetDirty(skin);
        AssetDatabase.SaveAssets();
        Debug.Log("[Rustfall] Đã gắn âm thanh + UI Kenney vào " + RustfallSceneSetup.SkinPath);
    }

    // ---------------- Quái lắp ráp (Monster Builder) + âm thanh va chạm (Impact Sounds) ----------------
    const string Mon = "Assets/Art/Kenney/Monsters/";
    const string Imp = "Assets/Audio/Kenney/Impact/";

    [MenuItem("Rustfall/Gắn quái + âm thanh va chạm Kenney", priority = 23)]
    public static void ApplyMonstersMenu()
    {
        var skin = AssetDatabase.LoadAssetAtPath<RustfallSkin>(RustfallSceneSetup.SkinPath);
        if (skin == null) { Apply(); return; }
        ApplyMonstersAndImpact(skin);
    }

    public static void ApplyMonstersAndImpact(RustfallSkin skin)
    {
        Undo.RecordObject(skin, "Apply Kenney Monsters + Impact");
        if (AssetDatabase.IsValidFolder("Assets/Art/Kenney/Monsters"))
        {
            // Bộ phận TRẮNG + nhuộm theo bảng màu của game (khớp màu quái cũ),
            // mắt đỏ / giận dữ, miệng có nanh -> trông như quái của hành tinh gỉ sét.
            // Bò sát: tím, tròn, 2 mắt đỏ, nanh, ăng-ten
            skin.crawlerLook = Look("body_whiteD", null, "leg_whiteD", "eye_red", 2, "mouth_closed_fangs", "detail_white_antenna_small", 1f, new Color(0.46f, 0.24f, 0.66f));
            skin.crawlerLook.eyeScale = 0.8f;
            // Chạy nhanh: đỏ gỉ, thon, 1 mắt giận dữ, răng nhọn, sừng nhỏ, chân dài
            skin.runnerLook = Look("body_whiteC", null, "leg_whiteB", "eye_angry_red", 1, "mouth_closed_teeth", "detail_white_horn_small", 1.05f, new Color(0.78f, 0.28f, 0.18f));
            skin.runnerLook.eyeScale = 0.8f;
            // To xác: xanh rêu đậm, tròn lớn, có tay, mắt điên, miệng răng to, sừng lớn
            skin.bruteLook = Look("body_whiteF", "arm_whiteC", "leg_whiteE", "eye_psycho_dark", 2, "mouthH", "detail_white_horn_large", 1f, new Color(0.3f, 0.44f, 0.26f));
            skin.bruteLook.eyeScale = 0.9f;
            skin.monsterPresetVersion = MonsterPresetVersion;
        }
        if (AssetDatabase.IsValidFolder("Assets/Audio/Kenney/Impact")) ApplyImpactOnly(skin);
        EditorUtility.SetDirty(skin);
        AssetDatabase.SaveAssets();
        var world = Object.FindAnyObjectByType<World>();
        if (world != null) world.Build();
        Debug.Log("[Rustfall] Đã gắn quái Monster Builder + âm thanh va chạm vào " + RustfallSceneSetup.SkinPath);
    }

    // Tiếng va chạm (Impact Sounds) - gọi được từ cả preset UI/âm thanh để không bị ghi đè
    static void ApplyImpactOnly(RustfallSkin skin)
    {
        skin.sfxHit = I("impactPunch_medium_000", "impactPunch_medium_001", "impactPunch_medium_002", "impactPunch_medium_003", "impactPunch_medium_004",
                        "impactSoft_medium_000", "impactSoft_medium_001", "impactSoft_medium_002");
        skin.sfxEnemyDie = I("impactSoft_heavy_000", "impactSoft_heavy_001", "impactSoft_heavy_002", "impactSoft_heavy_003", "impactSoft_heavy_004");
        skin.sfxEliteDie = I("impactBell_heavy_000", "impactBell_heavy_001");
        skin.sfxSaw = I("impactMetal_medium_000", "impactMetal_medium_001", "impactMetal_medium_002", "impactMetal_medium_003", "impactMetal_medium_004");
        skin.sfxHurt = I("impactPunch_heavy_000", "impactPunch_heavy_001", "impactPunch_heavy_002");
        skin.sfxBlock = I("impactGlass_light_000", "impactGlass_light_001", "impactGlass_light_002", "impactGlass_light_003", "impactGlass_light_004");
        skin.sfxCrate = I("impactWood_medium_000", "impactWood_medium_001", "impactWood_medium_002");
    }

    const int MonsterPresetVersion = 4;

    static RustfallSkin.MonsterLook Look(string body, string arm, string leg, string eye, int eyes, string mouth, string detail, float size, Color tint)
    {
        return new RustfallSkin.MonsterLook
        {
            tint = tint,
            outline = true,
            body = S1(Mon + body),
            arm = arm != null ? S1(Mon + arm) : null,
            leg = S1(Mon + leg),
            eye = S1(Mon + eye),
            eyes = eyes,
            mouth = S1(Mon + mouth),
            detail = S1(Mon + detail),
            size = size
        };
    }

    static AudioClip[] I(params string[] names)
    {
        var list = new List<AudioClip>();
        foreach (var n in names)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Imp + n + ".ogg");
            if (c != null) list.Add(c); else Debug.LogWarning("[Rustfall] Không thấy âm thanh: " + n);
        }
        return list.ToArray();
    }

    static Sprite U(string name)
    {
        string path = Ui + name + ".png";
        KenneyUIImport.Ensure(path);
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s == null) Debug.LogWarning("[Rustfall] Không thấy ảnh UI: " + path);
        return s;
    }

    static AudioClip[] A(params string[] names)
    {
        var list = new List<AudioClip>();
        foreach (var n in names)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Au + n + ".ogg");
            if (c != null) list.Add(c); else Debug.LogWarning("[Rustfall] Không thấy âm thanh: " + n);
        }
        return list.ToArray();
    }
}
