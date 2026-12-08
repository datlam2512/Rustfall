using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
#if UNITY_EDITOR
using UnityEditor;
#endif

// =====================================================================
//  WORLD.CS - bản đồ hành tinh RUSTFALL + camera bám theo robot.
//
//  Bố cục (nhìn từ trên xuống, mặc định 80 x 80 ô):
//
//            Cánh đồng pha lê (NW)  |  Đồi cát gỉ (NE)
//                       [Trạm]      |      [Trạm]
//                  ---------- [Tàu rơi] ----------      <- vùng an toàn giữa map
//                       [Trạm]      |      [Trạm]
//            Đầm lầy độc (SW)       |  Bãi phế liệu (SE)
//
//    - Viền ngoài: vực đá, có 8 "hang quái" sát mép (chỗ quái sẽ chui ra).
//    - Mỗi vùng có chướng ngại riêng (đá / pha lê / nấm / đống sắt) -> tạo lối đi
//      để người chơi kéo quái thành đàn mà không bị kẹt.
//    - Đầm lầy có ao độc (chậm + mất máu), đồi cát có hố hắc ín (chậm).
//
//  Bản đồ được sinh từ "seed": cùng seed = cùng map. Ở chế độ Edit map tự vẽ
//  trong Scene (không lưu vào file scene), đổi số trong Inspector là thấy ngay.
// =====================================================================

public enum Biome { CrashSite, RustDunes, CrystalField, ToxicMarsh, ScrapYard }

// Vật cản hình tròn (robot và quái không đi xuyên qua được)
public struct Solid
{
    public Vector2 pos;
    public float radius;
    public Solid(Vector2 p, float r) { pos = p; radius = r; }
}

// Vùng nguy hiểm: đi vào sẽ chậm lại và/hoặc mất máu
public struct Hazard
{
    public Vector2 pos;
    public float radius;
    public float slow;   // hệ số tốc độ (0.5 = chậm một nửa)
    public float dps;    // máu mất mỗi giây
}

[ExecuteAlways]
[DisallowMultipleComponent]
public class World : MonoBehaviour
{
    // ---------------- Truy cập nhanh cho các script khác ----------------
    public static World Instance;
    public static Transform Target;     // vật mà camera bám theo (robot)

    public static readonly List<Solid> Solids = new List<Solid>();
    public static readonly List<Hazard> Hazards = new List<Hazard>();
    public static readonly List<Vector2> Nests = new List<Vector2>();    // hang quái
    public static readonly List<Vector2> Relays = new List<Vector2>();   // trạm phát sóng
    public static readonly List<Vector2> Pads = new List<Vector2>();     // trạm sửa chữa (đứng vào để hồi máu)
    public static readonly List<SpriteRenderer> PadLights = new List<SpriteRenderer>();
    public const float PadRadius = 1.5f;

    public static float Half { get { return Instance != null ? Instance.size * 0.5f : 40f; } }
    public static readonly Vector2 PlayerSpawn = new Vector2(0f, -3.5f);
    public const float SafeRadius = 9f;    // vùng an toàn quanh tàu rơi (không có vật cản)

    public static readonly string[] BiomeNames =
        { "Bãi tàu rơi", "Đồi cát gỉ", "Cánh đồng pha lê", "Đầm lầy độc", "Bãi phế liệu" };
    static readonly string[] BiomeNamesEn =
        { "Crash Site", "Rust Dunes", "Crystal Field", "Toxic Marsh", "Scrap Yard" };

    public static string BiomeNameLocalized(Biome b)
    {
        return Loc.Current == Lang.VI ? BiomeNames[(int)b] : BiomeNamesEn[(int)b];
    }

    // ---------------- Chỉnh trong Inspector ----------------
    [Header("Bản đồ")]
    [Tooltip("Cùng seed = cùng bản đồ")]
    public int seed = 7;
    [Range(50, 140)] public int size = 80;
    [Tooltip("Mỗi lần chơi lại (R) sẽ sinh map mới")]
    public bool newSeedEachRun = false;

    [Header("Mật độ")]
    [Range(0, 30)] public int obstaclesPerBiome = 12;
    [Range(0, 16)] public int toxicPools = 7;
    [Range(0, 12)] public int tarPits = 4;
    [Range(0, 40)] public int craters = 22;
    [Range(4, 12)] public int nestCount = 8;

    [Header("Ảnh (Kenney...) - để trống = vẽ bằng code")]
    public RustfallSkin skin;

    [Header("Camera")]
    [Range(4f, 14f)] public float cameraSize = 7f;

    // ---------------- Nội bộ ----------------
    const string GenName = "__Generated";
    const int PPU = 4;   // số pixel mặt đất cho mỗi ô
    static Vector2 noiseOff;
    static int runCount;

    Transform gen;
    Texture2D groundTex;
    Sprite groundSprite;
    System.Random rng;
    System.Random artRng;   // riêng cho chọn ảnh -> gắn skin không làm đổi bố cục map
    readonly List<Object> owned = new List<Object>();   // tile/texture tạo ra, cần huỷ khi vẽ lại
    Camera cam;

    // Màu nền từng vùng
    static readonly Color[] GroundColors =
    {
        new Color(0.20f, 0.22f, 0.27f),  // CrashSite - sàn kim loại
        new Color(0.45f, 0.26f, 0.16f),  // RustDunes - cát gỉ cam
        new Color(0.17f, 0.20f, 0.34f),  // CrystalField - tím xanh
        new Color(0.18f, 0.26f, 0.15f),  // ToxicMarsh - rêu ô liu
        new Color(0.30f, 0.29f, 0.27f),  // ScrapYard - xám sắt
    };
    // Màu nhấn (đèn trạm, phát sáng)
    static readonly Color[] AccentColors =
    {
        new Color(0.40f, 0.90f, 1.00f),
        new Color(1.00f, 0.55f, 0.20f),
        new Color(0.45f, 0.85f, 1.00f),
        new Color(0.55f, 1.00f, 0.30f),
        new Color(1.00f, 0.85f, 0.30f),
    };

    // =====================================================================
    //  Vòng đời
    // =====================================================================
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { runCount = 0; Instance = null; Target = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg()
    {
        Boot.Register(0, () =>
        {
            if (Instance == null)
                Boot.New("World").AddComponent<World>();          // scene chưa có map -> tự tạo
            else if (Instance.newSeedEachRun && runCount > 0)
            {
                Instance.seed = Random.Range(1, 99999);
                Instance.Build();
            }
            runCount++;
            Instance.SetupCamera();
        });
    }

    void OnEnable()
    {
        Instance = this;
        Build();
    }

    void OnDisable()
    {
        if (!Application.isPlaying) Clear();
        if (Instance == this) Instance = null;
    }

#if UNITY_EDITOR
    // Đổi số trong Inspector -> vẽ lại map ngay trong Scene
    void OnValidate()
    {
        if (Application.isPlaying) return;
        EditorApplication.delayCall -= DelayedBuild;
        EditorApplication.delayCall += DelayedBuild;
    }

    void DelayedBuild()
    {
        if (this != null && isActiveAndEnabled && !Application.isPlaying) Build();
    }
#endif

    // =====================================================================
    //  Dựng bản đồ
    // =====================================================================
    [ContextMenu("Dựng lại map")]
    public void Build()
    {
        Instance = this;
        Clear();
        if (transform.position != Vector3.zero) transform.position = Vector3.zero;

        rng = new System.Random(seed);
        artRng = new System.Random(seed * 31 + 7);
        noiseOff = new Vector2(100f + Rand(0f, 500f), 100f + Rand(0f, 500f));
        Solids.Clear(); Hazards.Clear(); Nests.Clear(); Relays.Clear(); Pads.Clear(); PadLights.Clear();

        gen = Boot.New(GenName, transform).transform;
        Transform hazardsT = Boot.New("Hazards", gen).transform;
        Transform decorT = Boot.New("Decor", gen).transform;
        Transform obstaclesT = Boot.New("Obstacles", gen).transform;
        Transform landmarksT = Boot.New("Landmarks", gen).transform;
        Transform borderT = Boot.New("Border", gen).transform;

        BuildCrashSite(landmarksT);
        BuildRelays(landmarksT);
        BuildNests(landmarksT);
        BuildHazards(hazardsT);
        BuildObstacles(obstaclesT);
        var craterList = PickCraters();
        if (HasSkinGround) BuildTileGround();
        else BuildGround(craterList);
        BuildDecor(decorT);
        BuildBorder(borderT);

        // robot cũng đổi ảnh theo skin
        var pl = Player.Instance != null ? Player.Instance : Object.FindAnyObjectByType<Player>();
        if (pl != null) pl.RebuildVisual();
    }

    void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var c = transform.GetChild(i);
            if (c.name == GenName) Art.Kill(c.gameObject);
        }
        gen = null;
        if (groundSprite != null) Art.Kill(groundSprite);
        if (groundTex != null) Art.Kill(groundTex);
        groundSprite = null; groundTex = null;
        foreach (var o in owned) Art.Kill(o);
        owned.Clear();
    }

    // ---------------- Mặt đất: 1 tấm ảnh sinh bằng code ----------------
    void BuildGround(List<Vector3> craterList)
    {
        float half = Half;
        float extent = half + 7f;                       // vẽ rộng hơn map để thấy vực ở mép
        int n = Mathf.CeilToInt(extent * 2f * PPU);
        groundTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        groundTex.hideFlags = HideFlags.HideAndDontSave;
        groundTex.filterMode = FilterMode.Point;
        groundTex.wrapMode = TextureWrapMode.Clamp;

        var px = new Color32[n * n];
        Color chasm = new Color(0.035f, 0.03f, 0.05f);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(-extent + (x + 0.5f) / PPU, -extent + (y + 0.5f) / PPU);
                float edge = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half;
                Color c;
                if (edge > 0f)
                {
                    float t = Mathf.Clamp01(edge / 2f);
                    float nz = Perlin(p * 0.4f) * 0.04f;
                    c = Color.Lerp(new Color(0.12f, 0.10f, 0.11f), chasm, t) + new Color(nz, nz, nz);
                }
                else c = GroundColor(p, x, y, edge, craterList);
                c.a = 1f;
                px[y * n + x] = c;
            }
        }
        groundTex.SetPixels32(px);
        groundTex.Apply();

        groundSprite = Sprite.Create(groundTex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), PPU, 0, SpriteMeshType.FullRect);
        groundSprite.hideFlags = HideFlags.HideAndDontSave;
        var sr = Boot.New("Ground", gen).AddComponent<SpriteRenderer>();
        sr.sprite = groundSprite;
        sr.sortingOrder = -100;
    }

    // ---------------- Mặt đất bằng Tilemap (khi skin có ô gạch) ----------------
    bool HasSkinGround { get { return skin != null && skin.HasGroundTiles; } }

    void BuildTileGround()
    {
        float cs = skin.tileWorldSize;
        var gridGo = Boot.New("Ground Grid", gen);
        var grid = gridGo.AddComponent<Grid>();
        grid.cellSize = new Vector3(cs, cs, 0f);
        var tmGo = Boot.New("Ground", gridGo.transform);
        var tm = tmGo.AddComponent<Tilemap>();
        var tr = tmGo.AddComponent<TilemapRenderer>();
        tr.sortingOrder = -100;

        // Bộ ô gạch cho từng vùng (vùng chưa gắn ảnh -> ô màu tự tạo)
        var sets = new Tile[5][];
        var tints = new Color[5];
        for (int b = 0; b < 5; b++)
        {
            var art = skin.For((Biome)b);
            var list = new List<Sprite>();
            if (art.groundTiles != null) foreach (var s in art.groundTiles) if (s != null) list.Add(s);
            tints[b] = art.groundTint;
            if (list.Count == 0) { list.Add(FallbackTileSprite((Biome)b)); tints[b] = Color.white; }
            sets[b] = new Tile[list.Count];
            for (int i = 0; i < list.Count; i++) sets[b][i] = MakeTile(list[i], cs);
        }
        Color chasm = new Color(0.3f, 0.28f, 0.32f, 1f);   // ô ngoài mép map tối hẳn đi

        float half = Half;
        int n = Mathf.CeilToInt((half + 5f) / cs);
        for (int x = -n; x < n; x++)
        {
            for (int y = -n; y < n; y++)
            {
                Vector2 c = new Vector2((x + 0.5f) * cs, (y + 0.5f) * cs);
                bool outside = Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.y)) > half + cs * 0.5f;
                Vector2 bp = new Vector2(Mathf.Clamp(c.x, -half, half), Mathf.Clamp(c.y, -half, half));
                int b = (int)BiomeAt(bp);
                var cell = new Vector3Int(x, y, 0);
                var set = sets[b];
                tm.SetTile(cell, set[artRng.Next(set.Length)]);
                // tô màu từng ô (nhuộm theo vùng + chút loang lổ cho đỡ lặp)
                float k = 0.9f + 0.2f * Perlin(c * 0.25f);
                Color col = tints[b] * k;
                if (outside) col *= chasm;
                col.a = 1f;
                tm.SetColor(cell, col);
            }
        }
    }

    Tile MakeTile(Sprite s, float cellSize)
    {
        var t = ScriptableObject.CreateInstance<Tile>();
        t.hideFlags = HideFlags.HideAndDontSave;
        t.sprite = s;
        t.color = Color.white;
        Vector3 b = s.bounds.size;
        t.transform = Matrix4x4.Scale(new Vector3(cellSize / Mathf.Max(0.001f, b.x), cellSize / Mathf.Max(0.001f, b.y), 1f));
        t.flags = TileFlags.LockTransform;   // không khoá màu -> tô màu từng ô bằng SetColor
        owned.Add(t);
        return t;
    }

    // Ô gạch 16x16 màu của vùng (dùng khi vùng đó chưa gắn ảnh)
    Sprite FallbackTileSprite(Biome b)
    {
        const int N = 16;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.filterMode = FilterMode.Point;
        var px = new Color32[N * N];
        Color baseC = GroundColors[(int)b];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float k = 0.88f + 0.2f * Hash(x + (int)b * 97, y);
                if (x == 0 || y == 0) k *= 0.85f;
                Color c = baseC * k; c.a = 1f;
                px[y * N + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        s.hideFlags = HideFlags.HideAndDontSave;
        owned.Add(tex);
        owned.Add(s);
        return s;
    }

    Color GroundColor(Vector2 p, int ix, int iy, float edge, List<Vector3> craterList)
    {
        Biome b = BiomeAt(p);
        Color c = GroundColors[(int)b];
        float n1 = Perlin(p * 0.12f);
        float n2 = Perlin(p * 0.55f + new Vector2(37f, 11f));
        float shade = 0.78f + 0.30f * n1 + 0.14f * n2;

        switch (b)
        {
            case Biome.RustDunes:      // gợn cát
                shade += 0.08f * Mathf.Sin(p.x * 0.45f + p.y * 0.2f + n1 * 6f);
                break;
            case Biome.CrystalField:   // lấp lánh
                if (Hash(ix, iy) > 0.988f) c = Color.Lerp(c, AccentColors[2], 0.6f);
                break;
            case Biome.ToxicMarsh:     // loang lổ
                shade *= 0.85f + 0.25f * Perlin(p * 1.3f + new Vector2(5f, 9f));
                break;
            case Biome.ScrapYard:      // tấm thép ghép
                if (Frac(p.x / 3f) < 0.08f || Frac(p.y / 3f) < 0.08f) shade *= 0.8f;
                if (Hash(ix / 6, iy / 6) > 0.93f) c = Color.Lerp(c, new Color(0.45f, 0.25f, 0.15f), 0.45f);
                break;
            case Biome.CrashSite:      // sàn tàu + vết cháy
                if (Frac(p.x / 2f) < 0.06f || Frac(p.y / 2f) < 0.06f) shade *= 0.85f;
                shade *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((p - new Vector2(0f, 1.5f)).magnitude / 6f));
                break;
        }

        // Lưới mờ mỗi 2 ô -> giúp cảm nhận được robot đang di chuyển
        if (Frac(p.x / 2f) < 0.125f || Frac(p.y / 2f) < 0.125f) shade *= 0.95f;

        // Hố thiên thạch
        for (int i = 0; i < craterList.Count; i++)
        {
            Vector3 cr = craterList[i];
            float d = Vector2.Distance(p, cr);
            if (d < cr.z) shade *= 0.7f + 0.22f * (d / cr.z);
            else if (d < cr.z + 0.5f) shade *= 1.15f;
        }

        // Vùng đất quanh ao độc bị nhuộm xanh
        for (int i = 0; i < Hazards.Count; i++)
        {
            var h = Hazards[i];
            if (h.dps <= 0f) continue;
            float d = Vector2.Distance(p, h.pos) - h.radius;
            if (d < 1.4f) c = Color.Lerp(c, new Color(0.25f, 0.45f, 0.12f), 0.35f * (1f - Mathf.Clamp01(d / 1.4f)));
        }

        // Mép vực tối dần
        if (edge > -1f) shade *= Mathf.Lerp(1f, 0.6f, edge + 1f);

        return c * shade;
    }

    List<Vector3> PickCraters()
    {
        var list = new List<Vector3>();
        float lim = Half - 4f;
        for (int i = 0; i < craters * 4 && list.Count < craters; i++)
        {
            Vector2 p = new Vector2(Rand(-lim, lim), Rand(-lim, lim));
            if (p.magnitude < SafeRadius - 2f) continue;
            float r = Rand(0.8f, 2.4f);
            list.Add(new Vector3(p.x, p.y, r));
        }
        return list;
    }

    // ---------------- Tàu rơi ở giữa map (điểm xuất phát) ----------------
    void BuildCrashSite(Transform parent)
    {
        Vector2 at = new Vector2(0f, 1.5f);
        var pod = Boot.New("Crash Pod", parent).transform;
        pod.localPosition = at;
        if (skin != null && skin.crashPod != null)
        {
            Shadow(pod, 1.6f);
            SkinSprite(pod, "Pod", skin.crashPod, skin.structureTint, 4.2f, 5, false);
        }
        else BuildPodShape(pod);
        Solids.Add(new Solid(at, 1.6f));

        // Vòng vùng an toàn
        Art.Put(parent, "Safe Zone", Art.ThinRing, new Color(0.4f, 0.9f, 1f, 0.35f), Vector2.zero,
                Vector2.one * SafeRadius * 2f, -55);

        // Mảnh vỡ văng quanh tàu (chỉ trang trí)
        var debris = skin != null ? skin.crashSite.decor : null;
        for (int i = 0; i < 12; i++)
        {
            float a = Rand(0f, Mathf.PI * 2f);
            Vector2 p = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Rand(2.6f, 7f);
            float g = Rand(0.35f, 0.6f);
            float w = Rand(0.2f, 0.5f), h = Rand(0.15f, 0.35f), ang = Rand(0f, 360f);
            Sprite ds = RustfallSkin.Pick(debris, artRng);
            if (ds != null)
            {
                var sr = SkinSprite(parent, "Debris", ds, skin.crashSite.decorTint, 0.4f + w, -40, true);
                sr.transform.localPosition = p;
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
            }
            else
                Art.Put(parent, "Debris", Art.Square, new Color(g, g, g + 0.05f), p, new Vector2(w, h), -40, ang);
        }
    }

    void BuildPodShape(Transform pod)
    {
        Art.Put(pod, "Shadow", Art.Circle, new Color(0, 0, 0, 0.35f), new Vector2(0.3f, -0.4f), new Vector2(3.6f, 2.2f), -20);
        Art.Put(pod, "Fin L", Art.Triangle, new Color(0.75f, 0.32f, 0.22f), new Vector2(-1.6f, -0.5f), new Vector2(1.3f, 1.3f), 4, 125f);
        Art.Put(pod, "Fin R", Art.Triangle, new Color(0.75f, 0.32f, 0.22f), new Vector2(1.6f, -0.5f), new Vector2(1.3f, 1.3f), 4, -125f);
        Art.Put(pod, "Hull", Art.Circle, new Color(0.58f, 0.61f, 0.66f), Vector2.zero, new Vector2(3.4f, 2.6f), 5);
        Art.Put(pod, "Hull Dark", Art.Circle, new Color(0.40f, 0.42f, 0.48f), new Vector2(0f, -0.2f), new Vector2(2.6f, 1.8f), 6);
        Art.Put(pod, "Window", Art.Circle, AccentColors[0], new Vector2(0.45f, 0.25f), new Vector2(0.9f, 0.9f), 7);
        Art.Put(pod, "Window Shine", Art.Circle, Color.white, new Vector2(0.3f, 0.42f), new Vector2(0.25f, 0.25f), 8);
        Art.Put(pod, "Smoke 1", Art.Circle, new Color(0.15f, 0.15f, 0.18f, 0.45f), new Vector2(-0.9f, 1.4f), new Vector2(1.1f, 1.1f), 9);
        Art.Put(pod, "Smoke 2", Art.Circle, new Color(0.15f, 0.15f, 0.18f, 0.3f), new Vector2(-1.3f, 2.3f), new Vector2(1.5f, 1.5f), 9);
    }

    // ---------------- 4 trạm phát sóng (sau này: nhiệm vụ / mở khoá robot) ----------------
    void BuildRelays(Transform parent)
    {
        float r = Half * 0.62f;
        for (int i = 0; i < 4; i++)
        {
            float a = (45f + 90f * i) * Mathf.Deg2Rad;
            Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            Biome b = BiomeAt(p);
            Color acc = AccentColors[(int)b];
            var t = Boot.New("Relay Tower - " + BiomeNames[(int)b], parent).transform;
            t.localPosition = p;
            Art.Put(t, "Glow", Art.Glow, new Color(acc.r, acc.g, acc.b, 0.35f), new Vector2(0f, 1.2f), new Vector2(5f, 5f), 3);
            Art.Put(t, "Shadow", Art.Circle, new Color(0, 0, 0, 0.35f), new Vector2(0.3f, -0.4f), new Vector2(2.8f, 1.6f), -20);
            if (skin != null && skin.relayTower != null)
            {
                SkinSprite(t, "Tower", skin.relayTower, skin.structureTint, 3f, 5, false);
                Art.Put(t, "Beacon", Art.Circle, acc, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), 7);
            }
            else
            {
                Art.Put(t, "Base", Art.Diamond, new Color(0.22f, 0.22f, 0.27f), Vector2.zero, new Vector2(2.8f, 2.2f), 5);
                Art.Put(t, "Pillar", Art.Square, new Color(0.48f, 0.50f, 0.56f), new Vector2(0f, 0.9f), new Vector2(0.55f, 2f), 6);
                Art.Put(t, "Dish", Art.Triangle, new Color(0.62f, 0.64f, 0.70f), new Vector2(0f, 2.05f), new Vector2(1.2f, 0.7f), 6, 180f);
                Art.Put(t, "Beacon", Art.Circle, acc, new Vector2(0f, 2.3f), new Vector2(0.6f, 0.6f), 7);
            }
            Solids.Add(new Solid(p, 1.3f));
            Relays.Add(p);
            BuildPad(parent, p + new Vector2(0f, -3f));
        }
    }

    // ---------------- Trạm sửa chữa: đứng vào để hồi máu ----------------
    void BuildPad(Transform parent, Vector2 p)
    {
        var t = Boot.New("Repair Pad", parent).transform;
        t.localPosition = p;
        Color green = new Color(0.35f, 1f, 0.55f);
        Art.Put(t, "Glow", Art.Glow, new Color(green.r, green.g, green.b, 0.25f), Vector2.zero, Vector2.one * PadRadius * 3f, -58);
        Art.Put(t, "Base", Art.Circle, new Color(0.12f, 0.16f, 0.15f), Vector2.zero, Vector2.one * PadRadius * 2f, -57);
        Art.Put(t, "Rim", Art.ThinRing, new Color(green.r, green.g, green.b, 0.8f), Vector2.zero, Vector2.one * PadRadius * 2f, -56);
        Art.Put(t, "Inner", Art.ThinRing, new Color(green.r, green.g, green.b, 0.35f), Vector2.zero, Vector2.one * PadRadius * 1.4f, -56);
        var light = Art.Put(t, "Cross H", Art.Square, green, Vector2.zero, new Vector2(1.1f, 0.32f), -55);
        Art.Put(light.transform, "Cross V", Art.Square, green, Vector2.zero, new Vector2(0.32f / 1.1f, 1.1f / 0.32f), -55);
        // vạch nhỏ quanh viền cho giống bãi đáp
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f * Mathf.Deg2Rad;
            Art.Put(t, "Mark", Art.Square, new Color(0.85f, 0.9f, 0.88f, 0.6f), new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * PadRadius * 0.85f,
                    new Vector2(0.22f, 0.07f), -56, i * 45f);
        }
        Pads.Add(p);
        PadLights.Add(light);
    }

    // ---------------- Hang quái sát mép bản đồ ----------------
    void BuildNests(Transform parent)
    {
        float r = Half - 4.5f;
        for (int i = 0; i < nestCount; i++)
        {
            float deg = 22.5f + 360f * i / nestCount + Rand(-8f, 8f);
            float a = deg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            // đẩy ra sát mép hình vuông (không chỉ hình tròn)
            float k = r / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y));
            Vector2 p = dir * Mathf.Min(k, r * 1.25f);
            var t = Boot.New("Monster Nest", parent).transform;
            t.localPosition = p;
            Art.Put(t, "Glow", Art.Glow, new Color(0.9f, 0.1f, 0.15f, 0.45f), Vector2.zero, new Vector2(4.2f, 4.2f), -46);
            if (skin != null && skin.monsterNest != null)
                SkinSprite(t, "Nest", skin.monsterNest, Color.white, 2.8f, -45, false);
            else
            {
                Art.Put(t, "Hole", Art.Circle, new Color(0.06f, 0.02f, 0.04f), Vector2.zero, new Vector2(2.4f, 2.0f), -45);
                Art.Put(t, "Rim", Art.Ring, new Color(0.75f, 0.15f, 0.15f, 0.9f), Vector2.zero, new Vector2(2.8f, 2.4f), -44);
            }
            Art.Put(t, "Eyes L", Art.Circle, new Color(1f, 0.3f, 0.2f), new Vector2(-0.25f, 0.1f), new Vector2(0.18f, 0.12f), -43);
            Art.Put(t, "Eyes R", Art.Circle, new Color(1f, 0.3f, 0.2f), new Vector2(0.25f, 0.1f), new Vector2(0.18f, 0.12f), -43);
            Nests.Add(p);
        }
    }

    // ---------------- Ao độc (đầm lầy) + hố hắc ín (đồi cát) ----------------
    void BuildHazards(Transform parent)
    {
        PlaceHazards(parent, Biome.ToxicMarsh, toxicPools, 1.4f, 2.6f, 0.55f, 4f,
                     new Color(0.30f, 0.80f, 0.20f, 0.12f), new Color(0.16f, 0.45f, 0.12f, 0.85f), "Toxic Pool");
        PlaceHazards(parent, Biome.RustDunes, tarPits, 1.2f, 2.0f, 0.6f, 0f,
                     new Color(0.05f, 0.03f, 0.02f, 0.35f), new Color(0.10f, 0.06f, 0.05f, 0.9f), "Tar Pit");
    }

    void PlaceHazards(Transform parent, Biome biome, int count, float rMin, float rMax,
                      float slow, float dps, Color outer, Color inner, string label)
    {
        float lim = Half - 4f;
        int placed = 0;
        for (int tries = 0; tries < 600 && placed < count; tries++)
        {
            Vector2 p = new Vector2(Rand(-lim, lim), Rand(-lim, lim));
            if (BiomeAt(p) != biome) continue;
            float r = Rand(rMin, rMax);
            if (!FarFromAll(p, r + 3f)) continue;

            var t = Boot.New(label, parent).transform;
            t.localPosition = p;
            Hazards.Add(new Hazard { pos = p, radius = r, slow = slow, dps = dps });
            placed++;
            Sprite hs = skin == null ? null : (biome == Biome.ToxicMarsh ? skin.toxicPool : skin.tarPit);
            if (hs != null)
            {
                SkinSprite(t, "Pool", hs, Color.white, r * 2.1f, -60, true);
                continue;
            }
            Art.Put(t, "Edge", Art.Circle, outer, Vector2.zero, new Vector2(r * 2f + 0.8f, r * 1.7f + 0.8f), -61);
            Art.Put(t, "Pool", Art.Circle, inner, Vector2.zero, new Vector2(r * 2f, r * 1.7f), -60);
            for (int i = 0; i < 3; i++)
            {
                Vector2 o = new Vector2(ARand(-0.6f, 0.6f) * r, ARand(-0.5f, 0.5f) * r);
                Color bc = Color.Lerp(inner, Color.white, 0.35f);
                Art.Put(t, "Bubble", Art.Ring, bc, o, Vector2.one * ARand(0.2f, 0.45f), -59);
            }
        }
    }

    // ---------------- Chướng ngại theo từng vùng ----------------
    void BuildObstacles(Transform parent)
    {
        int[] count = new int[5];
        float lim = Half - 3f;
        for (int tries = 0; tries < 5000; tries++)
        {
            Vector2 p = new Vector2(Rand(-lim, lim), Rand(-lim, lim));
            if (p.magnitude < SafeRadius + 1f) continue;
            Biome b = BiomeAt(p);
            if (b == Biome.CrashSite || count[(int)b] >= obstaclesPerBiome) continue;

            float r = Rand(0.7f, 1.4f);
            // khoảng hở 2.6 ô giữa các vật -> luôn có đường chạy
            if (!FarFromAll(p, r + 2.6f)) continue;

            var t = Boot.New(b.ToString() + " Obstacle", parent).transform;
            t.localPosition = p;
            Sprite os = skin != null ? RustfallSkin.Pick(skin.For(b).obstacles, artRng) : null;
            if (os != null)
            {
                Shadow(t, r);
                SkinSprite(t, "Sprite", os, skin.For(b).obstacleTint, 2.3f * r, 5, true);
            }
            else switch (b)
            {
                case Biome.RustDunes: Boulder(t, r); break;
                case Biome.CrystalField: Crystal(t, r); break;
                case Biome.ToxicMarsh: Fungus(t, r); break;
                case Biome.ScrapYard: ScrapPile(t, r); break;
            }
            Solids.Add(new Solid(p, r));
            count[(int)b]++;
        }
    }

    void Shadow(Transform t, float r)
    {
        Art.Put(t, "Shadow", Art.Circle, new Color(0, 0, 0, 0.3f), new Vector2(0.18f, -0.3f) * r, new Vector2(2.1f * r, 1.5f * r), -20);
    }

    void Boulder(Transform t, float r)
    {
        t.name = "Boulder";
        Shadow(t, r);
        float v = ARand(-0.04f, 0.04f);
        Art.Put(t, "Rock", Art.Circle, new Color(0.36f + v, 0.22f + v, 0.15f + v), Vector2.zero, new Vector2(2f * r, 1.8f * r), 5);
        Art.Put(t, "Top", Art.Circle, new Color(0.50f + v, 0.32f + v, 0.21f + v), new Vector2(-0.22f, 0.22f) * r, new Vector2(1.3f * r, 1.1f * r), 6);
        Art.Put(t, "Pebble", Art.Circle, new Color(0.30f, 0.18f, 0.12f), new Vector2(0.9f, -0.6f) * r, Vector2.one * 0.5f * r, 5);
    }

    void Crystal(Transform t, float r)
    {
        t.name = "Crystal Cluster";
        Art.Put(t, "Glow", Art.Glow, new Color(0.4f, 0.8f, 1f, 0.3f), new Vector2(0f, 0.4f * r), Vector2.one * 4f * r, 3);
        Shadow(t, r);
        Art.Put(t, "Shard L", Art.Diamond, new Color(0.60f, 0.50f, 1.00f), new Vector2(-0.55f, 0.1f) * r, new Vector2(0.65f * r, 1.7f * r), 5, 20f);
        Art.Put(t, "Shard R", Art.Diamond, new Color(0.35f, 0.70f, 0.95f), new Vector2(0.55f, 0.05f) * r, new Vector2(0.6f * r, 1.5f * r), 5, -18f);
        Art.Put(t, "Shard", Art.Diamond, new Color(0.50f, 0.90f, 1.00f), new Vector2(0f, 0.45f) * r, new Vector2(0.9f * r, 2.5f * r), 6);
        Art.Put(t, "Shine", Art.Diamond, new Color(0.9f, 1f, 1f, 0.8f), new Vector2(-0.1f, 0.7f) * r, new Vector2(0.2f * r, 0.9f * r), 7);
    }

    void Fungus(Transform t, float r)
    {
        t.name = "Giant Fungus";
        Art.Put(t, "Glow", Art.Glow, new Color(0.6f, 1f, 0.3f, 0.2f), Vector2.zero, Vector2.one * 3.5f * r, 3);
        Shadow(t, r);
        Art.Put(t, "Stalk", Art.Square, new Color(0.78f, 0.74f, 0.62f), new Vector2(0f, -0.35f) * r, new Vector2(0.45f * r, 0.9f * r), 5);
        Art.Put(t, "Cap", Art.Circle, new Color(0.52f, 0.24f, 0.58f), new Vector2(0f, 0.2f) * r, new Vector2(2.2f * r, 1.6f * r), 6);
        for (int i = 0; i < 4; i++)
        {
            Vector2 o = new Vector2(ARand(-0.7f, 0.7f), ARand(0f, 0.6f)) * r;
            Art.Put(t, "Spot", Art.Circle, new Color(0.85f, 1f, 0.4f), o, Vector2.one * ARand(0.18f, 0.32f) * r, 7);
        }
    }

    void ScrapPile(Transform t, float r)
    {
        t.name = "Scrap Pile";
        Shadow(t, r);
        for (int i = 0; i < 4; i++)
        {
            float g = ARand(0.30f, 0.50f);
            Color c = i % 2 == 0 ? new Color(g, g, g + 0.04f) : new Color(g + 0.15f, g * 0.6f, g * 0.4f);
            Vector2 o = new Vector2(ARand(-0.45f, 0.45f), ARand(-0.4f, 0.4f)) * r;
            Art.Put(t, "Plate", Art.Square, c, o, new Vector2(ARand(0.8f, 1.3f) * r, ARand(0.5f, 0.9f) * r), 5 + i, ARand(0f, 360f));
        }
        Art.Put(t, "Wheel", Art.Ring, new Color(0.12f, 0.12f, 0.14f), new Vector2(0.4f, 0.35f) * r, Vector2.one * 0.8f * r, 9);
    }

    // ---------------- Trang trí nhỏ (không chặn đường) ----------------
    void BuildDecor(Transform parent)
    {
        float lim = Half - 1.5f;
        int total = (int)(size * size * 0.025f);
        for (int i = 0; i < total; i++)
        {
            Vector2 p = new Vector2(Rand(-lim, lim), Rand(-lim, lim));
            Biome b = BiomeAt(p);
            Sprite ds = skin != null ? RustfallSkin.Pick(skin.For(b).decor, artRng) : null;
            if (ds != null)
            {
                var sr = SkinSprite(parent, "Decor", ds, skin.For(b).decorTint, ARand(0.4f, 0.9f), -40, true);
                sr.transform.localPosition = p;
                continue;
            }
            switch (b)
            {
                case Biome.RustDunes:
                    Art.Put(parent, "Pebble", Art.Circle, new Color(0.30f, 0.17f, 0.11f), p, Vector2.one * ARand(0.15f, 0.35f), -40);
                    break;
                case Biome.CrystalField:
                    Art.Put(parent, "Shardlet", Art.Diamond, new Color(0.5f, 0.85f, 1f, 0.85f), p, new Vector2(0.15f, 0.4f), -40, ARand(-25f, 25f));
                    break;
                case Biome.ToxicMarsh:
                    Art.Put(parent, "Spore", Art.Circle, new Color(0.6f, 1f, 0.35f, 0.5f), p, Vector2.one * ARand(0.12f, 0.25f), -40);
                    break;
                case Biome.ScrapYard:
                    Art.Put(parent, "Bolt", Art.Square, new Color(0.55f, 0.55f, 0.58f), p, Vector2.one * ARand(0.12f, 0.22f), -40, ARand(0f, 90f));
                    break;
            }
        }
    }

    // ---------------- Vách đá quanh viền ----------------
    void BuildBorder(Transform parent)
    {
        float h = Half + 0.9f;
        for (float s = -h; s <= h; s += 1.8f)
        {
            BorderRock(parent, new Vector2(s, h));
            BorderRock(parent, new Vector2(s, -h));
            BorderRock(parent, new Vector2(h, s));
            BorderRock(parent, new Vector2(-h, s));
        }
    }

    void BorderRock(Transform parent, Vector2 p)
    {
        p += new Vector2(Rand(-0.4f, 0.4f), Rand(-0.4f, 0.4f));
        float r = Rand(1.1f, 1.7f);
        var t = Boot.New("Cliff", parent).transform;
        t.localPosition = p;
        Sprite bs = skin != null ? RustfallSkin.Pick(skin.borderRocks, artRng) : null;
        if (bs != null) { SkinSprite(t, "Rock", bs, skin.borderTint, 2.2f * r, 8, true); return; }
        Art.Put(t, "Rock", Art.Circle, new Color(0.14f, 0.11f, 0.13f), Vector2.zero, new Vector2(2f * r, 1.8f * r), 8);
        Art.Put(t, "Top", Art.Circle, new Color(0.22f, 0.18f, 0.19f), new Vector2(-0.2f, 0.25f) * r, new Vector2(1.2f * r, 1f * r), 9);
    }

    // =====================================================================
    //  Truy vấn bản đồ (Player, quái, đạn... dùng)
    // =====================================================================

    // Vùng nào tại điểm p
    public static Biome BiomeAt(Vector2 p)
    {
        float r = p.magnitude + (Perlin(p * 0.15f + new Vector2(5f, 9f)) - 0.5f) * 3f;
        if (r < SafeRadius - 1.5f) return Biome.CrashSite;
        float warp = (Perlin(p * 0.06f + new Vector2(11.3f, 3.7f)) - 0.5f) * 70f;
        float ang = Mathf.Repeat(Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg + warp, 360f);
        if (ang < 90f) return Biome.RustDunes;
        if (ang < 180f) return Biome.CrystalField;
        if (ang < 270f) return Biome.ToxicMarsh;
        return Biome.ScrapYard;
    }

    // Đẩy một vật tròn (bán kính r) ra khỏi chướng ngại và giữ trong bản đồ
    public static Vector2 Resolve(Vector2 p, float r)
    {
        float lim = Half - 0.5f - r;
        for (int i = 0; i < Solids.Count; i++)
        {
            Solid s = Solids[i];
            Vector2 d = p - s.pos;
            float min = s.radius + r;
            float sq = d.sqrMagnitude;
            if (sq < min * min)
            {
                if (sq < 0.000001f) d = Vector2.up;
                p = s.pos + d.normalized * min;
            }
        }
        p.x = Mathf.Clamp(p.x, -lim, lim);
        p.y = Mathf.Clamp(p.y, -lim, lim);
        return p;
    }

    // Điểm này trống (không đè vật cản, nằm trong map)?
    public static bool IsFree(Vector2 p, float r)
    {
        float lim = Half - 0.5f - r;
        if (Mathf.Abs(p.x) > lim || Mathf.Abs(p.y) > lim) return false;
        for (int i = 0; i < Solids.Count; i++)
        {
            float min = Solids[i].radius + r;
            if ((p - Solids[i].pos).sqrMagnitude < min * min) return false;
        }
        return true;
    }

    // Trả về hệ số tốc độ tại p (1 = bình thường), dps = máu mất mỗi giây
    public static float HazardAt(Vector2 p, out float dps)
    {
        float slow = 1f;
        dps = 0f;
        for (int i = 0; i < Hazards.Count; i++)
        {
            var h = Hazards[i];
            if ((p - h.pos).sqrMagnitude < h.radius * h.radius)
            {
                slow = Mathf.Min(slow, h.slow);
                dps = Mathf.Max(dps, h.dps);
            }
        }
        return slow;
    }

    // Điểm sinh quái: cách 'center' từ minDist đến maxDist, không đè vật cản
    public static Vector2 SpawnPointAround(Vector2 center, float minDist, float maxDist)
    {
        for (int i = 0; i < 25; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(minDist, maxDist);
            if (IsFree(p, 0.6f)) return p;
        }
        return RandomNest();
    }

    public static Vector2 RandomNest()
    {
        if (Nests.Count == 0) return new Vector2(Half - 3f, Half - 3f);
        return Nests[Random.Range(0, Nests.Count)];
    }

    // =====================================================================
    //  Camera
    // =====================================================================
    public void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var c = new GameObject("Main Camera");
            c.tag = "MainCamera";
            cam = c.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.orthographicSize = cameraSize;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.03f, 0.05f);
        Vector3 at = Target != null ? Target.position : (Vector3)PlayerSpawn;
        cam.transform.position = new Vector3(at.x, at.y, -10f);
    }

    // ---- Rung màn hình (vụ nổ lớn, tiến hoá...) ----
    static float shake;
    Vector3 camBase;
    bool camBaseSet;

    public static void Shake(float amount)
    {
        if (!Settings.Shake) return;
        shake = Mathf.Min(Mathf.Max(shake, amount), 0.8f);
    }

    void LateUpdate()
    {
        if (!Application.isPlaying) return;
        if (cam == null) SetupCamera();
        if (!camBaseSet) { camBase = cam.transform.position; camBaseSet = true; }
        float dt = Time.unscaledDeltaTime;

        Vector3 goal;
        float size = cameraSize;
        if (Run.InMenu)
        {
            // menu chính: camera lượn chậm quanh hành tinh, nhìn rộng hơn
            float t = Time.unscaledTime * 0.045f;
            goal = new Vector3(Mathf.Sin(t) * Half * 0.45f, Mathf.Sin(t * 1.37f + 1f) * Half * 0.35f, -10f);
            size = cameraSize * 1.35f;
            camBase = Vector3.Lerp(camBase, goal, 0.6f * dt);
        }
        else
        {
            if (Target == null) return;
            goal = new Vector3(Target.position.x, Target.position.y, -10f);
            camBase = Vector3.Lerp(camBase, goal, 8f * dt);
        }
        cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, size, 3f * dt);

        // không cho camera nhìn quá xa ra ngoài vực
        float hh = cam.orthographicSize, hw = hh * cam.aspect;
        float limX = Mathf.Max(0f, Half + 2f - hw), limY = Mathf.Max(0f, Half + 2f - hh);
        camBase.x = Mathf.Clamp(camBase.x, -limX, limX);
        camBase.y = Mathf.Clamp(camBase.y, -limY, limY);

        Vector3 offset = Vector3.zero;
        if (shake > 0.001f && !Run.Paused)
        {
            offset = (Vector3)(Random.insideUnitCircle * shake);
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.2f);
        }
        cam.transform.position = camBase + offset;
    }

    // =====================================================================
    //  Tiện ích
    // =====================================================================
    float Rand(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
    float ARand(float a, float b) { return a + (float)artRng.NextDouble() * (b - a); }

    // Đặt 1 ảnh từ skin, co giãn để cạnh dài nhất = size
    SpriteRenderer SkinSprite(Transform parent, string name, Sprite s, Color tint, float size, int order, bool randomFlip)
    {
        var sr = Art.Put(parent, name, s, tint, Vector2.zero, Vector2.one, order);
        Art.Fit(sr, size);
        if (randomFlip && artRng.NextDouble() < 0.5) sr.flipX = true;
        return sr;
    }

    static float Perlin(Vector2 p) { return Mathf.PerlinNoise(p.x + noiseOff.x, p.y + noiseOff.y); }

    static float Frac(float v) { return v - Mathf.Floor(v); }

    static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h & 0xffffff) / 16777216f;
        }
    }

    // Cách xa mọi vật cản / vùng độc / hang quái / điểm xuất phát ít nhất 'gap'
    static bool FarFromAll(Vector2 p, float gap)
    {
        if ((p - PlayerSpawn).magnitude < gap + 2f) return false;
        for (int i = 0; i < Solids.Count; i++)
            if ((p - Solids[i].pos).magnitude < gap + Solids[i].radius) return false;
        for (int i = 0; i < Hazards.Count; i++)
            if ((p - Hazards[i].pos).magnitude < gap + Hazards[i].radius) return false;
        for (int i = 0; i < Nests.Count; i++)
            if ((p - Nests[i]).magnitude < gap + 1.5f) return false;
        for (int i = 0; i < Pads.Count; i++)
            if ((p - Pads[i]).magnitude < gap + PadRadius) return false;
        return true;
    }

#if UNITY_EDITOR
    // Nhãn tên vùng + khung map trong cửa sổ Scene
    void OnDrawGizmos()
    {
        float h = Half;
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(h * 2f, h * 2f, 0f));
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
        foreach (var n in Nests) Gizmos.DrawWireSphere(n, 1.6f);

        var style = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = Color.white;
        for (int i = 0; i < 4; i++)
        {
            float a = (45f + 90f * i) * Mathf.Deg2Rad;
            Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * h * 0.4f;
            Handles.Label(p, BiomeNames[i + 1], style);
        }
        Handles.Label(new Vector3(0f, -6.5f, 0f), BiomeNames[0] + " (xuất phát)", style);
    }
#endif
}
