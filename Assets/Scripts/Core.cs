using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// =====================================================================
//  CORE.CS - "bộ khung" của cả game. Chép 1 lần rồi KHÔNG cần sửa nữa.
//  Ý tưởng: bạn không cần kéo thả gì trong Unity. Khi bấm Play,
//  đoạn code này tự dựng mọi thứ (robot, quái, giao diện...).
// =====================================================================

// ---- Boot: tự khởi động game và tạo lại game khi chơi lại ----
public static class Boot
{
    class Entry { public int order; public System.Action action; }
    static readonly List<Entry> entries = new List<Entry>();

    // Gốc chứa MỌI vật thể của lượt chơi. Chơi lại = xoá gốc rồi dựng lại.
    public static Transform Root;

    // Các file khác gọi hàm này để "đăng ký" việc cần làm khi game bắt đầu.
    // Số order nhỏ chạy trước.
    public static void Register(int order, System.Action action)
    {
        entries.Add(new Entry { order = order, action = action });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearOld() { entries.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartGame() { Rebuild(); }

    static void Rebuild()
    {
        Run.Reset();
        Root = new GameObject("Game").transform;
        Root.gameObject.AddComponent<Ticker>();
        entries.Sort((a, b) => a.order.CompareTo(b.order));
        foreach (var e in entries) e.action();
        if (!Run.HoldStart) Run.Begin();
    }

    public static void Restart()
    {
        if (Root != null) Object.Destroy(Root.gameObject);
        Rebuild();
    }

    // Tạo một vật thể mới nằm dưới Root.
    public static GameObject New(string name, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : Root, false);
        return go;
    }
}

// ---- Ticker: đồng hồ của lượt chơi + xử lý "chơi lại" ----
public class Ticker : MonoBehaviour
{
    void Update()
    {
        if (Run.WantRestart)
        {
            Run.WantRestart = false;
            Boot.Restart();
            return;
        }
        if (Run.Active) Run.Clock += Time.deltaTime;
    }
}

// ---- Run: trạng thái của lượt chơi hiện tại ----
public static class Run
{
    public static bool Playing;      // đang trong trận
    public static bool HoldStart;    // true = đang chờ ở màn hình menu
    public static bool Over;         // đã thua
    public static bool Frozen;       // đóng băng (đang chọn nâng cấp)
    public static bool WantRestart;
    public static float Clock;       // số giây đã sống sót
    public static int Kills;
    public static int Level = 1;
    public static float Energy;
    public static float EnergyNeeded = 5f;
    public static int Scrap;         // phế liệu nhặt trong lượt này
    public static int Reward;        // phế liệu thưởng cuối lượt
    public static string StartWeapon = "blaster";

    public static event System.Action OnBegin;
    public static event System.Action OnEnd;
    public static event System.Action OnLevelUp;

    // Game đang thật sự chạy (không menu, không thua, không đóng băng)
    public static bool Active { get { return Playing && !Frozen; } }

    public static void Reset()
    {
        Playing = false; HoldStart = false; Over = false; Frozen = false; WantRestart = false;
        Clock = 0f; Kills = 0; Level = 1; Energy = 0f; EnergyNeeded = 5f;
        Scrap = 0; Reward = 0; StartWeapon = "blaster";
        OnBegin = null; OnEnd = null; OnLevelUp = null;
    }

    public static void Begin()
    {
        Playing = true;
        if (OnBegin != null) OnBegin();
        if (Player.Instance != null) Player.Instance.Hp = Player.Instance.S.maxHp;
    }

    public static void End()
    {
        if (Over) return;
        Playing = false;
        Over = true;
        Reward = Scrap + (int)(Clock / 6f);
        if (OnEnd != null) OnEnd();
    }

    public static void AddEnergy(float amount)
    {
        Energy += amount;
        while (Energy >= EnergyNeeded)
        {
            Energy -= EnergyNeeded;
            Level++;
            EnergyNeeded = EnergyNeeded * 1.22f + 2f;
            if (OnLevelUp != null) OnLevelUp();
        }
    }
}

// ---- Art: tự vẽ hình đơn giản bằng code (chưa cần file ảnh nào) ----
public static class Art
{
    static Sprite square, circle, diamond, triangle, floor;

    public static Sprite Square { get { if (square == null) square = Shape(0); return square; } }
    public static Sprite Circle { get { if (circle == null) circle = Shape(1); return circle; } }
    public static Sprite Diamond { get { if (diamond == null) diamond = Shape(2); return diamond; } }
    public static Sprite Triangle { get { if (triangle == null) triangle = Shape(3); return triangle; } }

    static Sprite Shape(int kind)
    {
        const int N = 64;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        var px = new Color32[N * N];
        float r = N / 2f;
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float a;
                if (kind == 0) a = 1f;
                else if (kind == 1) a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy));
                else if (kind == 2) a = Mathf.Clamp01((r - (Mathf.Abs(dx) + Mathf.Abs(dy))) * 0.7f);
                else a = Mathf.Clamp01((r - dy) * 0.5f - Mathf.Abs(dx));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
    }

    public static Sprite Floor
    {
        get
        {
            if (floor == null)
            {
                const int N = 64;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                        px[y * N + x] = (x == 0 || y == 0) ? new Color32(48, 56, 72, 255) : new Color32(30, 36, 48, 255);
                tex.SetPixels32(px);
                tex.Apply();
                tex.filterMode = FilterMode.Point;
                floor = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N, 0, SpriteMeshType.FullRect);
            }
            return floor;
        }
    }

    // Tạo một vật thể có hình + màu + kích thước (đơn vị: "ô" của bản đồ)
    public static SpriteRenderer Make(string name, Sprite sprite, Color color, float size, int order, Transform parent = null)
    {
        var go = Boot.New(name, parent);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        go.transform.localScale = new Vector3(size, size, 1f);
        return sr;
    }
}

// ---- Inp: đọc phím bấm (chạy được với cả 2 hệ thống input của Unity) ----
public static class Inp
{
    public static Vector2 Move()
    {
        Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
        }
        var ptr = Pointer.current;   // chuột hoặc ngón tay: giữ để đi về phía chạm
        if (ptr != null && ptr.press.isPressed)
        {
            Vector2 d = ptr.position.ReadValue() - new Vector2(Screen.width / 2f, Screen.height / 2f);
            if (d.magnitude > 30f) v += d.normalized;
        }
#else
        v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (Input.GetMouseButton(0))
        {
            Vector2 d = (Vector2)Input.mousePosition - new Vector2(Screen.width / 2f, Screen.height / 2f);
            if (d.magnitude > 30f) v += d.normalized;
        }
#endif
        return Vector2.ClampMagnitude(v, 1f);
    }


    // Vị trí con trỏ (chuột / ngón tay) tính bằng pixel, gốc ở góc dưới-trái màn hình
    public static Vector2 PointerPos()
    {
#if ENABLE_INPUT_SYSTEM
        var ptr = Pointer.current;
        return ptr != null ? ptr.position.ReadValue() : Vector2.zero;
#else
        return (Vector2)Input.mousePosition;
#endif
    }

    // Vừa bấm chuột / chạm ngón tay trong khung hình này?
    public static bool ClickDown()
    {
#if ENABLE_INPUT_SYSTEM
        var ptr = Pointer.current;
        return ptr != null && ptr.press.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    // Phím 1/2/3 -> trả về 0/1/2, không bấm -> -1
    public static int PickKey()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return -1;
        if (k.digit1Key.wasPressedThisFrame) return 0;
        if (k.digit2Key.wasPressedThisFrame) return 1;
        if (k.digit3Key.wasPressedThisFrame) return 2;
        return -1;
#else
        if (Input.GetKeyDown(KeyCode.Alpha1)) return 0;
        if (Input.GetKeyDown(KeyCode.Alpha2)) return 1;
        if (Input.GetKeyDown(KeyCode.Alpha3)) return 2;
        return -1;
#endif
    }

    public static bool Confirm()   // Space hoặc Enter
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
#endif
    }

    public static bool Restart()   // phím R
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }
}
