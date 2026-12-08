using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// =====================================================================
//  CORE.CS - "bộ khung" của cả game.
//  - Bấm Play: Boot tự dựng lượt chơi. Nếu trong Scene đã có World / Player
//    (do menu Rustfall > Dựng map tạo ra) thì dùng lại, chưa có thì tự tạo.
//  - Ở chế độ Edit: World và Player tự vẽ ra để bạn NHÌN THẤY map trong Scene.
// =====================================================================

// ---- Boot: tự khởi động game và tạo lại game khi chơi lại ----
public static class Boot
{
    class Entry { public int order; public System.Action action; }
    static readonly List<Entry> entries = new List<Entry>();

    // true = chơi lại thẳng vào trận (bỏ qua menu chính)
    public static bool SkipMenu;

    // Gốc chứa các vật thể sinh ra trong lượt chơi (quái, đạn, năng lượng...).
    // Chơi lại = xoá gốc rồi dựng lại. World/Player đặt sẵn trong Scene KHÔNG nằm ở đây.
    public static Transform Root;

    // Các file khác gọi hàm này để "đăng ký" việc cần làm khi game bắt đầu.
    // Số order nhỏ chạy trước. (World = 0, Player = 10)
    public static void Register(int order, System.Action action)
    {
        entries.Add(new Entry { order = order, action = action });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearOld() { entries.Clear(); Root = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartGame() { Rebuild(); }

    static void Rebuild()
    {
        Run.Reset();
        Root = new GameObject("Game (runtime)").transform;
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

    // Tạo một vật thể mới. parent = null -> nằm dưới Root (nếu đang chơi).
    public static GameObject New(string name, Transform parent = null)
    {
        var go = new GameObject(name);
        Transform p = parent != null ? parent : Root;
        if (p != null) go.transform.SetParent(p, false);
        Art.MarkGenerated(go);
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
            bool toMenu = Run.WantMenu;
            Run.WantRestart = false;
            Run.WantMenu = false;
            Boot.SkipMenu = !toMenu;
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
    public static bool WantMenu;     // kèm WantRestart: quay về menu chính
    public static bool Paused;       // đang mở bảng Tạm dừng / Cài đặt
    public static bool Victory;      // sống sót tới giờ sơ tán
    public const float WinTime = 900f;   // 15 phút = thắng (sơ tán)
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
    public static event System.Action OnBonusPick;     // rương: chọn thêm 1 thẻ mà không lên cấp

    public static void GrantBonusPick() { if (OnBonusPick != null) OnBonusPick(); }

    // Game đang thật sự chạy (không menu, không thua, không đóng băng)
    public static bool Active { get { return Playing && !Frozen && !Paused; } }

    // Đang ở menu chính (chưa bắt đầu trận)
    public static bool InMenu { get { return HoldStart && !Playing && !Over; } }

    public static void Reset()
    {
        Playing = false; HoldStart = false; Over = false; Frozen = false; WantRestart = false; WantMenu = false; Paused = false; Victory = false;
        Clock = 0f; Kills = 0; Level = 1; Energy = 0f; EnergyNeeded = 5f;
        Scrap = 0; Reward = 0; StartWeapon = "blaster";
        OnBegin = null; OnEnd = null; OnLevelUp = null; OnBonusPick = null;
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

    // Năng lượng cần để lên cấp tiếp theo: tăng đều thay vì nhân 1.22 mỗi cấp
    // (cấp 5 ~ 20, cấp 10 ~ 43, cấp 20 ~ 100) -> cuối trận vẫn lên cấp đều đặn
    public static float NeededFor(int level)
    {
        float l = level - 1;
        return 6f + 3.6f * l + 0.9f * Mathf.Pow(l, 1.5f);   // quái đông hơn -> cần nhiều năng lượng hơn để không bật thẻ liên tục
    }

    public static void AddEnergy(float amount)
    {
        Energy += amount;
        while (Energy >= EnergyNeeded)
        {
            Energy -= EnergyNeeded;
            Level++;
            EnergyNeeded = NeededFor(Level);
            if (OnLevelUp != null) OnLevelUp();
        }
    }
}

// ---- Art: tự vẽ hình đơn giản bằng code (chưa cần file ảnh nào) ----
public static class Art
{
    static Sprite square, circle, diamond, triangle, ring, glow, thinRing;

    public static Sprite Square { get { if (square == null) square = Shape(0); return square; } }
    public static Sprite Circle { get { if (circle == null) circle = Shape(1); return circle; } }
    public static Sprite Diamond { get { if (diamond == null) diamond = Shape(2); return diamond; } }
    public static Sprite Triangle { get { if (triangle == null) triangle = Shape(3); return triangle; } }
    public static Sprite Ring { get { if (ring == null) ring = Shape(4); return ring; } }
    public static Sprite Glow { get { if (glow == null) glow = Shape(5); return glow; } }          // quầng sáng mờ dần ra mép
    public static Sprite ThinRing { get { if (thinRing == null) thinRing = Shape(6); return thinRing; } }  // vòng tròn mảnh

    // Vật thể sinh ra lúc Edit: hiện trong Scene nhưng KHÔNG lưu vào file scene
    // (mỗi lần mở scene sẽ tự vẽ lại từ seed -> file scene luôn gọn nhẹ).
    public static void MarkGenerated(Object o)
    {
        if (!Application.isPlaying) o.hideFlags = HideFlags.DontSave;
    }

    static Sprite Shape(int kind)
    {
        const int N = 64;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[N * N];
        float r = N / 2f;
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a;
                if (kind == 0) a = 1f;
                else if (kind == 1) a = Mathf.Clamp01(r - d);
                else if (kind == 2) a = Mathf.Clamp01((r - (Mathf.Abs(dx) + Mathf.Abs(dy))) * 0.7f);
                else if (kind == 3) a = Mathf.Clamp01((r - dy) * 0.5f - Mathf.Abs(dx));
                else if (kind == 4) a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - r * 0.72f);
                else if (kind == 5) { float t = Mathf.Clamp01(1f - d / r); a = t * t; }
                else a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - (r - 1.5f));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        s.hideFlags = HideFlags.HideAndDontSave;
        return s;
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

    // Giống Make nhưng có vị trí, kích thước 2 chiều và góc xoay
    public static SpriteRenderer Put(Transform parent, string name, Sprite sprite, Color color,
                                     Vector2 localPos, Vector2 scale, int order, float angle = 0f)
    {
        var sr = Make(name, sprite, color, 1f, order, parent);
        sr.transform.localPosition = localPos;
        sr.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        return sr;
    }

    // Co giãn ảnh sao cho cạnh dài nhất = size (đơn vị ô), dù ảnh gốc to hay nhỏ
    public static void Fit(SpriteRenderer sr, float size)
    {
        if (sr == null || sr.sprite == null) return;
        // Đo theo phần ảnh thật (bỏ viền trong suốt) nhờ lưới đỉnh "Tight" của sprite
        Vector2[] v = sr.sprite.vertices;
        Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = -lo;
        for (int i = 0; i < v.Length; i++) { lo = Vector2.Min(lo, v[i]); hi = Vector2.Max(hi, v[i]); }
        Vector2 b = v.Length > 0 ? hi - lo : (Vector2)sr.sprite.bounds.size;
        float m = Mathf.Max(b.x, b.y);
        if (m <= 0f) return;
        float k = size / m;
        sr.transform.localScale = new Vector3(k, k, 1f);
    }

    // Huỷ an toàn cả lúc Edit lẫn lúc Play
    public static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o);
        else Object.DestroyImmediate(o);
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

    public static bool Escape()    // phím ESC: tạm dừng / cài đặt / quay lại
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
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
