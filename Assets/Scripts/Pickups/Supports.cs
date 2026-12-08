using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// =====================================================================
//  SUPPORTS.CS - vật phẩm hỗ trợ robot trên bản đồ:
//   - TRẠM SỬA CHỮA (cạnh 4 trạm phát sóng): đứng vào -> hồi 35% máu trong 2.5s,
//     sau đó trạm khoá 60 giây (có đồng hồ đếm ngược phía trên).
//   - THÙNG TIẾP TẾ: rơi xuống quanh robot mỗi 20-30 giây (tối đa 3 thùng).
//     Chạm vào để nhận ngẫu nhiên: Sửa chữa, Khiên, Quá tải, Bom EMP,
//     Nam châm, Gói năng lượng. HUD có mũi tên chỉ đường tới thùng gần nhất.
//   - (Chỉ trong Editor) phím thử nghiệm: F1 lên cấp, F2 thả thùng, F3 tự huỷ,
//     F4 tiến hoá nhanh (đưa vũ khí lên cấp 5 + nhận nâng cấp phụ cần thiết),
//     F5 sinh mỗi loại quái 1 con quanh robot, F6 gọi trùm Mẹ Bầy, F7 tua nhanh 30 giây,
//     F8 nhận mọi Lõi Huyền Thoại (+1 cấp), F9 gọi 1 quái tinh anh.
// =====================================================================
public class Supports : MonoBehaviour
{
    public enum Kind { Repair, Shield, Overdrive, Emp, Magnet, Energy }

    static readonly int[] Weights = { 30, 18, 18, 14, 12, 8 };
    static readonly Color[] Colors =
    {
        new Color(0.4f, 1f, 0.55f),   // sửa chữa
        new Color(0.5f, 0.85f, 1f),   // khiên
        new Color(1f, 0.6f, 0.25f),   // quá tải
        new Color(0.8f, 0.55f, 1f),   // EMP
        new Color(1f, 0.4f, 0.4f),    // nam châm
        new Color(1f, 0.85f, 0.35f),  // năng lượng
    };

    class Crate { public Transform t; public Vector2 pos; public SpriteRenderer beacon; public float age; }

    public static Supports I;
    readonly List<Crate> crates = new List<Crate>();
    float crateTimer = 18f;
    float[] padCooldown, padLeft, padRate;
    bool[] padInside, padActive;
    readonly List<TextMesh> padTimers = new List<TextMesh>();
    Transform container;
    static readonly List<Enemy> found = new List<Enemy>();

    const int MaxCrates = 3;
    const float PadHealPercent = 0.35f;   // mỗi lượt hồi 35% máu tối đa
    const float PadHealTime = 2.5f;       // ... trong 2.5 giây
    const float PadCooldown = 60f;        // sau đó trạm khoá 60 giây

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg() { Boot.Register(24, () => Boot.New("Supports").AddComponent<Supports>()); }

    void Awake()
    {
        I = this;
        container = Boot.New("Supply Crates").transform;
        InitPads();
    }

    void InitPads()
    {
        int n = World.Pads.Count;
        padCooldown = new float[n]; padLeft = new float[n]; padRate = new float[n];
        padInside = new bool[n]; padActive = new bool[n];
    }

    void OnDestroy() { if (I == this) I = null; }

    public static string Name(Kind k)
    {
        switch (k)
        {
            case Kind.Repair: return Loc.T("SỬA CHỮA +40%", "REPAIR +40%");
            case Kind.Shield: return Loc.T("KHIÊN NĂNG LƯỢNG", "ENERGY SHIELD");
            case Kind.Overdrive: return Loc.T("QUÁ TẢI!", "OVERDRIVE!");
            case Kind.Emp: return Loc.T("BOM EMP!", "EMP BLAST!");
            case Kind.Magnet: return Loc.T("NAM CHÂM", "MAGNET");
            default: return Loc.T("+ NĂNG LƯỢNG", "+ ENERGY");
        }
    }

    // Thùng gần robot nhất (HUD dùng để vẽ mũi tên chỉ đường)
    public static bool NearestCrate(Vector2 from, out Vector2 pos)
    {
        pos = Vector2.zero;
        if (I == null || I.crates.Count == 0) return false;
        float best = float.MaxValue;
        foreach (var c in I.crates)
        {
            float d = (c.pos - from).sqrMagnitude;
            if (d < best) { best = d; pos = c.pos; }
        }
        return true;
    }

    void Update()
    {
        DevKeys();
        if (!Run.Active || Player.Instance == null) return;
        float dt = Time.deltaTime;
        var pl = Player.Instance;
        Vector2 pp = pl.transform.position;

        UpdatePads(dt, pl, pp);

        // ---- thả thùng tiếp tế ----
        crateTimer -= dt;
        if (crateTimer <= 0f)
        {
            crateTimer = Random.Range(25f, 35f);
            if (crates.Count < MaxCrates) DropCrate(World.SpawnPointAround(pp, 6f, 11f));
        }

        // ---- thùng: nhấp nháy đèn, chạm để mở ----
        for (int i = crates.Count - 1; i >= 0; i--)
        {
            var c = crates[i];
            c.age += dt;
            float land = Mathf.Clamp01(c.age / 0.5f);                     // rơi từ trên xuống
            c.t.position = c.pos + new Vector2(0f, (1f - land * land) * 6f);
            c.beacon.color = new Color(1f, 0.85f, 0.3f, 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(c.age * 4f)));
            if (land >= 1f && c.age - Time.deltaTime < 0.5f)
            {
                Fx.Ring(c.pos, 0.3f, 1.6f, new Color(1f, 0.85f, 0.4f, 0.8f), 0.3f);
                World.Shake(0.08f);
            }
            if (land >= 1f && (c.pos - pp).sqrMagnitude < 1.1f * 1.1f)
            {
                Open(c);
                crates.RemoveAt(i);
            }
        }
    }

    // =====================================================================
    //  Trạm sửa chữa
    // =====================================================================
    void UpdatePads(float dt, Player pl, Vector2 pp)
    {
        if (padCooldown == null || padCooldown.Length != World.Pads.Count) InitPads();
        for (int i = 0; i < World.Pads.Count; i++)
        {
            Vector2 pad = World.Pads[i];
            bool inside = (pad - pp).sqrMagnitude < World.PadRadius * World.PadRadius;

            if (padCooldown[i] > 0f) padCooldown[i] -= dt;

            // bắt đầu 1 lượt sửa chữa: trạm sẵn sàng + robot bị thương + đứng vào
            if (!padActive[i] && padCooldown[i] <= 0f && inside && pl.Hp < pl.S.maxHp - 0.5f)
            {
                padActive[i] = true;
                padLeft[i] = pl.S.maxHp * PadHealPercent;
                padRate[i] = padLeft[i] / PadHealTime;
                Fx.Label(pp + new Vector2(0f, 1f), Loc.T("ĐANG SỬA CHỮA...", "REPAIRING..."), new Color(0.5f, 1f, 0.6f));
                Fx.Ring(pad, 0.3f, World.PadRadius * 1.3f, new Color(0.4f, 1f, 0.55f, 0.9f), 0.4f);
                Sfx.Play(Snd.Heal);
            }
            else if (!padActive[i] && padCooldown[i] > 0f && inside && !padInside[i])
            {
                Fx.Label(pp + new Vector2(0f, 1f), Loc.T("TRẠM ĐANG NẠP LẠI", "STATION RECHARGING"), new Color(0.7f, 0.75f, 0.8f));
            }

            if (padActive[i])
            {
                float amount = Mathf.Min(padRate[i] * dt, padLeft[i], pl.S.maxHp - pl.Hp);
                if (inside && amount > 0f)
                {
                    pl.Heal(amount);
                    padLeft[i] -= amount;
                    if (Random.value < dt * 8f) Fx.Sparks(pp + Random.insideUnitCircle * 0.5f, new Color(0.4f, 1f, 0.55f), 1);
                }
                // hết lượng hồi / rời trạm / đầy máu -> khoá trạm
                if (!inside || padLeft[i] <= 0.01f || pl.Hp >= pl.S.maxHp - 0.01f)
                {
                    padActive[i] = false;
                    padCooldown[i] = PadCooldown;
                }
            }
            padInside[i] = inside;

            // đèn chữ thập + đồng hồ đếm ngược
            bool ready = padCooldown[i] <= 0f && !padActive[i];
            if (i < World.PadLights.Count && World.PadLights[i] != null)
            {
                Color c;
                if (padActive[i]) c = new Color(0.55f, 1f, 0.65f, 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 10f)));
                else if (ready) c = new Color(0.35f, 1f, 0.55f, 0.75f + 0.25f * Mathf.Sin(Time.time * 2.5f));
                else c = new Color(0.4f, 0.45f, 0.45f, 0.45f);
                foreach (var sr in World.PadLights[i].GetComponentsInChildren<SpriteRenderer>()) sr.color = c;
            }
            var timer = PadTimer(i);
            bool showTimer = padCooldown[i] > 0f && !padActive[i];
            timer.gameObject.SetActive(showTimer);
            if (showTimer) timer.text = Mathf.CeilToInt(padCooldown[i]) + "s";
        }
    }

    // Chữ đếm ngược phía trên trạm
    TextMesh PadTimer(int i)
    {
        while (padTimers.Count <= i)
        {
            var go = Boot.New("Pad Timer", container);
            go.transform.position = World.Pads[padTimers.Count] + new Vector2(0f, World.PadRadius + 0.35f);
            go.transform.localScale = Vector3.one * 0.07f;
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.fontSize = 48;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.75f, 0.8f, 0.85f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = 40;
            padTimers.Add(tm);
        }
        return padTimers[i];
    }
    // =====================================================================
    //  Thùng tiếp tế
    // =====================================================================
    public void DropCrate(Vector2 pos)
    {
        var t = Boot.New("Supply Crate", container).transform;
        var skin = UiKit.Skin;
        Art.Put(t, "Shadow", Art.Circle, new Color(0, 0, 0, 0.35f), new Vector2(0.1f, -0.45f), new Vector2(1f, 0.45f), 6);
        Art.Put(t, "Glow", Art.Glow, new Color(1f, 0.8f, 0.35f, 0.35f), Vector2.zero, Vector2.one * 2.2f, 6);
        if (skin != null && skin.supplyCrate != null)
        {
            var sr = Art.Put(t, "Crate", skin.supplyCrate, Color.white, Vector2.zero, Vector2.one, 7);
            Art.Fit(sr, 0.95f);
        }
        else
        {
            Art.Put(t, "Box", Art.Square, new Color(0.62f, 0.42f, 0.22f), Vector2.zero, new Vector2(0.85f, 0.75f), 7);
            Art.Put(t, "Band", Art.Square, new Color(0.35f, 0.37f, 0.42f), Vector2.zero, new Vector2(0.85f, 0.16f), 8);
            Art.Put(t, "Band V", Art.Square, new Color(0.35f, 0.37f, 0.42f), Vector2.zero, new Vector2(0.16f, 0.75f), 8);
        }
        var beacon = Art.Put(t, "Beacon", Art.Circle, new Color(1f, 0.85f, 0.3f), new Vector2(0f, 0.55f), Vector2.one * 0.2f, 9);
        Art.Put(t, "Beacon Glow", Art.Glow, new Color(1f, 0.85f, 0.3f, 0.5f), new Vector2(0f, 0.55f), Vector2.one * 0.8f, 9);
        crates.Add(new Crate { t = t, pos = pos, beacon = beacon, age = 0f });
        t.position = pos + Vector2.up * 6f;
        Fx.Column(pos, 0.25f, new Color(1f, 0.85f, 0.4f), 0.5f);   // vệt sáng báo thùng đang rơi
    }

    void Open(Crate c)
    {
        int sum = 0; foreach (var w in Weights) sum += w;
        int r = Random.Range(0, sum), k = 0;
        while (r >= Weights[k]) { r -= Weights[k]; k++; }
        Sfx.Play(Snd.Crate);
        Apply((Kind)k, c.pos);
        Fx.Burst(c.pos, new Color(1f, 0.85f, 0.4f), 2f);
        Fx.Sparks(c.pos, new Color(1f, 0.8f, 0.3f), 10);
        Destroy(c.t.gameObject);
    }

    public static void Apply(Kind k, Vector2 at)
    {
        var pl = Player.Instance;
        if (pl == null) return;
        Color col = Colors[(int)k];
        Fx.Label((Vector2)pl.transform.position + new Vector2(0f, 1.2f), Name(k), col, 1.2f);
        switch (k)
        {
            case Kind.Repair:
                pl.Heal(pl.S.maxHp * 0.4f);
                Fx.Ring(pl.transform.position, 0.3f, 2.2f, col, 0.4f);
                Sfx.Play(Snd.Heal);
                break;
            case Kind.Shield:
                pl.GiveShield(7f);
                Sfx.Play(Snd.Heal);
                break;
            case Kind.Overdrive:
                pl.GiveOverdrive(8f);
                Fx.Ring(pl.transform.position, 0.3f, 2.5f, col, 0.35f);
                Sfx.Play(Snd.LevelUp, 0.7f);
                break;
            case Kind.Emp:
                Emp(pl.transform.position);
                break;
            case Kind.Magnet:
                Loot.CollectAll();
                Sfx.Play(Snd.Heal);
                break;
            default:
                Run.AddEnergy(Run.EnergyNeeded * 0.6f);
                Sfx.Play(Snd.Pickup, 1.5f);
                break;
        }
    }

    // Bom EMP: sóng tím quét sạch quái quanh màn hình
    static void Emp(Vector2 p)
    {
        const float R = 13f;
        Fx.Ring(p, 0.5f, R, new Color(0.8f, 0.55f, 1f, 0.95f), 0.55f);
        Fx.Ring(p, 0.3f, R * 0.6f, new Color(1f, 1f, 1f, 0.7f), 0.35f);
        Fx.ScreenFlash(new Color(0.8f, 0.6f, 1f), 0.6f);
        World.Shake(0.55f);
        Sfx.Play(Snd.EliteDie);
        float dmg = 60f + Run.Clock / 60f * 25f;     // mạnh dần theo thời gian để vẫn hữu ích cuối trận
        Director.Query(p, R, found);
        foreach (var e in found)
        {
            if ((e.pos - p).sqrMagnitude > R * R) continue;
            Director.Hit(e, dmg, (e.pos - p).normalized, 9f);
            Director.Slow(e, 2f);
        }
    }

    // =====================================================================
    //  Phím thử nghiệm (chỉ trong Unity Editor, không có trong bản build)
    // =====================================================================
    float telemetryT;

    // (Chỉ Editor) ghi số liệu trận mỗi 20 giây vào Console/Editor.log để cân bằng game
    void Telemetry()
    {
#if UNITY_EDITOR
        if (!Run.Active || Player.Instance == null) return;
        telemetryT += Time.deltaTime;
        if (telemetryT < 20f) return;
        telemetryT = 0f;
        var pl = Player.Instance;
        var sb = new System.Text.StringBuilder();
        foreach (var id in Upgrades.Owned) sb.Append(id).Append(':').Append(Upgrades.Level(id)).Append(' ');
        Debug.Log(string.Format("[Balance] t={0} lv={1} hp={2:0}/{3:0} alive={4} kills={5} energy={6:0.0}/{7:0.0} | {8}",
            Settings.FormatTime(Run.Clock), Run.Level, pl.Hp, pl.S.maxHp, Director.Alive.Count, Run.Kills,
            Run.Energy, Run.EnergyNeeded, sb));
#endif
    }

    void DevKeys()
    {
        Telemetry();
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null || !Run.Playing || Run.Paused) return;
        var pl = Player.Instance;
        if (k.f1Key.wasPressedThisFrame) Run.AddEnergy(Run.EnergyNeeded - Run.Energy + 0.01f);
        if (k.f2Key.wasPressedThisFrame && pl != null) DropCrate(World.SpawnPointAround(pl.transform.position, 2.5f, 4f));
        if (k.f3Key.wasPressedThisFrame && pl != null) pl.Drain(99999f);
        if (k.f4Key.wasPressedThisFrame) QuickEvolve();
        if (k.f5Key.wasPressedThisFrame && pl != null && Director.I != null)
        {
            // sinh mỗi loại quái 1 con quanh robot để xem hình
            Vector2 p = pl.transform.position;
            Director.I.Create(Director.Crawler, p + new Vector2(3.5f, 1.5f), false);
            Director.I.Create(Director.Runner, p + new Vector2(-3.5f, 1.5f), false);
            Director.I.Create(Director.Brute, p + new Vector2(0f, -4f), false);
            Director.I.Create(Director.Spitter, p + new Vector2(4f, -2f), false);
            Director.I.Create(Director.Bomber, p + new Vector2(-4f, -2f), false);
        }
        if (k.f6Key.wasPressedThisFrame && Director.I != null) Director.I.DevSpawnBoss();
        if (k.f7Key.wasPressedThisFrame) Run.Clock += 30f;      // tua nhanh dòng thời gian sự kiện
        if (k.f8Key.wasPressedThisFrame)                         // nhận 1 cấp mọi Lõi Huyền Thoại (thử nghiệm)
            foreach (var d in Upgrades.All)
                if (d.kind == UpKind.Legendary && Upgrades.Level(d.id) < d.maxLevel) Upgrades.Take(d);
        if (k.f9Key.wasPressedThisFrame && Director.I != null)  // gọi 1 quái tinh anh cạnh robot
            Director.I.Create(Director.Brute, (Vector2)Player.Instance.transform.position + new Vector2(5f, 0f), true);
#endif
    }

#if UNITY_EDITOR
    // Đưa vũ khí đầu tiên lên cấp 5 + nhận nâng cấp phụ cần để tiến hoá, rồi mở thẻ lên cấp
    static void QuickEvolve()
    {
        foreach (var id in new List<string>(Upgrades.Owned))
        {
            var d = Upgrades.Get(id);
            if (d == null || d.kind != UpKind.Weapon || Upgrades.IsEvolved(id)) continue;
            while (Upgrades.Level(id) < d.maxLevel) Upgrades.Take(d);
            if (d.evoPassive != null && Upgrades.Level(d.evoPassive) == 0) Upgrades.Grant(d.evoPassive);
            Run.AddEnergy(Run.EnergyNeeded - Run.Energy + 0.01f);
            Debug.Log("[Rustfall] F4: " + id + " sẵn sàng tiến hoá");
            return;
        }
    }
#endif
}
