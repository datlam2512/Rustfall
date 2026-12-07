using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// =====================================================================
//  Công cụ Editor cho map Rustfall (chỉ chạy trong Unity Editor).
//  - Menu "Rustfall" trên thanh menu: dựng map vào Scene, đổi seed, xem toàn map.
//  - Lần đầu mở project sau khi thêm script này: tự dựng map vào scene đang mở.
// =====================================================================
[InitializeOnLoad]
public static class RustfallSceneSetup
{
    static RustfallSceneSetup()
    {
        EditorApplication.delayCall += AutoSetupOnce;
    }

    static string AutoKey { get { return "Rustfall.AutoSetupDone." + Application.dataPath; } }

    static void AutoSetupOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorPrefs.GetBool(AutoKey, false)) return;
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path)) return;
        EditorPrefs.SetBool(AutoKey, true);
        if (Object.FindAnyObjectByType<World>() == null) SetupScene();
    }

    [MenuItem("Rustfall/Dựng map trong Scene", priority = 0)]
    public static void SetupScene()
    {
        var world = Object.FindAnyObjectByType<World>();
        if (world == null)
        {
            var go = new GameObject("World");
            Undo.RegisterCreatedObjectUndo(go, "Create Rustfall World");
            world = go.AddComponent<World>();
        }

        var player = Object.FindAnyObjectByType<Player>();
        if (player == null)
        {
            var go = new GameObject("Player");
            Undo.RegisterCreatedObjectUndo(go, "Create Rustfall Player");
            go.transform.position = World.PlayerSpawn;
            go.AddComponent<Player>();
        }

        var cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera");
            Undo.RegisterCreatedObjectUndo(go, "Create Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
        }
        Undo.RecordObject(cam, "Setup Camera");
        Undo.RecordObject(cam.transform, "Setup Camera");
        cam.orthographic = true;
        cam.orthographicSize = world.cameraSize;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.03f, 0.05f);
        cam.transform.position = new Vector3(World.PlayerSpawn.x, World.PlayerSpawn.y, -10f);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = world.gameObject;
        FrameMap();
        Debug.Log("[Rustfall] Đã dựng map vào Scene. Nhớ Ctrl+S để lưu scene.");
    }

    [MenuItem("Rustfall/Tạo map mới (seed ngẫu nhiên)", priority = 1)]
    public static void RandomSeed()
    {
        var world = Object.FindAnyObjectByType<World>();
        if (world == null) { SetupScene(); world = Object.FindAnyObjectByType<World>(); }
        Undo.RecordObject(world, "Random Seed");
        world.seed = Random.Range(1, 99999);
        EditorUtility.SetDirty(world);
        world.Build();
    }

    public const string SkinPath = "Assets/Art/RustfallSkin.asset";

    [MenuItem("Rustfall/Tạo file Skin (gắn ảnh)", priority = 20)]
    public static void CreateSkin()
    {
        var skin = AssetDatabase.LoadAssetAtPath<RustfallSkin>(SkinPath);
        if (skin == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art")) AssetDatabase.CreateFolder("Assets", "Art");
            skin = ScriptableObject.CreateInstance<RustfallSkin>();
            AssetDatabase.CreateAsset(skin, SkinPath);
            AssetDatabase.SaveAssets();
        }
        var world = Object.FindAnyObjectByType<World>();
        if (world != null && world.skin != skin)
        {
            Undo.RecordObject(world, "Assign Skin");
            world.skin = skin;
            EditorUtility.SetDirty(world);
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            world.Build();
        }
        Selection.activeObject = skin;
        EditorGUIUtility.PingObject(skin);
    }

    [MenuItem("Rustfall/Xem toàn bộ map", priority = 2)]
    public static void FrameMap()
    {
        var sv = SceneView.lastActiveSceneView;
        if (sv == null) return;
        sv.in2DMode = true;
        float s = World.Half * 2f + 8f;
        sv.Frame(new Bounds(Vector3.zero, new Vector3(s, s, 1f)), false);
    }
}

// Nút bấm trong Inspector của World
[CustomEditor(typeof(World))]
public class WorldEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var w = (World)target;

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Vật cản: " + World.Solids.Count +
            "   Vùng nguy hiểm: " + World.Hazards.Count +
            "   Hang quái: " + World.Nests.Count +
            "\nMap tự vẽ lại khi đổi số. Phần vẽ ra KHÔNG lưu vào file scene (chỉ lưu seed + thông số).",
            MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Dựng lại map")) w.Build();
        if (GUILayout.Button("Seed ngẫu nhiên"))
        {
            Undo.RecordObject(w, "Random Seed");
            w.seed = Random.Range(1, 99999);
            EditorUtility.SetDirty(w);
            w.Build();
        }
        if (GUILayout.Button("Xem toàn map")) RustfallSceneSetup.FrameMap();
        EditorGUILayout.EndHorizontal();
    }
}
