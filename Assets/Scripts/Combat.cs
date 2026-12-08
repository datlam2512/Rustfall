using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  COMBAT.CS - quái vật, bộ sinh quái theo thời gian, vật phẩm rơi, hiệu ứng.
//  Director: sinh quái (từ hang + vòng ngoài màn hình), di chuyển, va chạm.
//  Loot:     năng lượng (lên cấp), phế liệu, pin hồi máu, nam châm.
//  Fx:       vòng nổ, tia sét... (hiệu ứng ngắn, tự biến mất)
// =====================================================================

public class EnemyType
{
    public string id;
    public float hp, speed, damage, radius, xp;
    public Color color;
    public int look;            // 0 bò sát, 1 chạy nhanh, 2 to xác, 3 phun axit, 4 tự nổ, 5 trùm Mẹ Bầy
    public int ai;              // 0 lao vào, 1 giữ khoảng cách + bắn, 2 lao tới rồi tự nổ, 3 trùm
}

public class Enemy
{
    public EnemyType type;
    public Transform t;
    public Transform visual;
    public SpriteRenderer body;
    public Color baseColor;
    public Color fxColor;          // màu tia lửa / vòng nổ khi trúng, chết
    public bool monster;           // dùng ảnh quái lắp ráp (Kenney Monster Builder)
    public bool topDown;           // quái nhìn từ trên xuống: xoay theo hướng đi, chân cử động
    public readonly System.Collections.Generic.List<Transform> legs = new System.Collections.Generic.List<Transform>();
    public readonly System.Collections.Generic.List<float> legBase = new System.Collections.Generic.List<float>();
    public Vector2 pos, knock;
    public float hp, maxHp, flash, radius, damage, xp, slowT;
    public bool alive, elite, boss;
    public float aiT, aiT2;        // bộ đếm cho hành vi riêng (bắn, nổ, triệu hồi, lao húc)
    public int aiState;
    public Vector2 aiDir;
    public SpriteRenderer warn;    // vòng / vạch cảnh báo (tự nổ, lao húc)
}

[DefaultExecutionOrder(-50)]   // chạy trước vũ khí -> lưới tìm quái luôn mới
public class Director : MonoBehaviour
{
    public static Director I;
    public static readonly List<Enemy> Alive = new List<Enemy>();

    public const int MaxAlive = 320;
    public static EnemyType Crawler, Runner, Brute, Spitter, Bomber, Queen;
    public static Enemy Boss;                 // trùm đang sống (HUD hiện thanh máu)
    public static string BossName { get { return Loc.T("MẸ BẦY", "HIVE QUEEN"); } }

    // Báo sự kiện lên HUD (biểu ngữ giữa màn hình)
    public static event System.Action<string, Color> Announced;
    static void Announce(string vi, string en, Color c) { if (Announced != null) Announced(Loc.T(vi, en), c); Sfx.Play(Snd.LevelUp, 0.6f); }

    readonly Dictionary<EnemyType, Stack<Enemy>> pool = new Dictionary<EnemyType, Stack<Enemy>>();
    Transform container;
    float spawnAcc, eliteTimer = 75f, breather;
    int bossLevel;

    // ---- Dòng thời gian sự kiện (phút) - tạo nhịp căng / nghỉ, không nhàm chán ----
    class Ev { public float at; public System.Action run; public bool done; }
    readonly List<Ev> timeline = new List<Ev>();
    int tideLeft; float tideAcc; Vector2 tideFrom;
    bool warned14;

    // ---- Đạn của quái (phun axit) ----
    class Shot { public Transform t; public Vector2 pos, vel; public float dmg, life; }
    readonly List<Shot> shots = new List<Shot>();
    readonly Stack<Shot> shotPool = new Stack<Shot>();

    // ---- Lưới chia ô để tìm quái gần một điểm thật nhanh ----
    const float Cell = 2f;
    static readonly Dictionary<long, List<Enemy>> grid = new Dictionary<long, List<Enemy>>();
    static readonly List<List<Enemy>> usedCells = new List<List<Enemy>>();
    static readonly List<Enemy> tmp = new List<Enemy>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg()
    {
        Boot.Register(20, () => Boot.New("Director").AddComponent<Director>());
    }

    void Awake()
    {
        I = this;
        Alive.Clear();
        grid.Clear();
        usedCells.Clear();
        container = Boot.New("Enemies").transform;

        Crawler = new EnemyType { id = "crawler", hp = 10, speed = 2.15f, damage = 6, radius = 0.34f, xp = 1, color = new Color(0.62f, 0.32f, 0.86f), look = 0 };   // quái nhỏ: nhỏ hơn robot rõ rệt
        Runner = new EnemyType { id = "runner", hp = 7, speed = 3.3f, damage = 4, radius = 0.30f, xp = 1, color = new Color(0.95f, 0.36f, 0.30f), look = 1 };
        Brute = new EnemyType { id = "brute", hp = 70, speed = 1.3f, damage = 12, radius = 0.62f, xp = 5, color = new Color(0.27f, 0.42f, 0.24f), look = 2 };   // xanh rêu đậm (đầm lầy)
        Spitter = new EnemyType { id = "spitter", hp = 18, speed = 1.7f, damage = 6, radius = 0.38f, xp = 3, color = new Color(0.62f, 0.72f, 0.2f), look = 3, ai = 1 };
        Bomber = new EnemyType { id = "bomber", hp = 12, speed = 3.1f, damage = 24, radius = 0.36f, xp = 2, color = new Color(0.95f, 0.5f, 0.15f), look = 4, ai = 2 };
        Queen = new EnemyType { id = "queen", hp = 1400, speed = 1.05f, damage = 20, radius = 1.35f, xp = 120, color = new Color(0.55f, 0.18f, 0.45f), look = 5, ai = 3 };
        Boss = null;
        BuildTimeline();
    }

    // Kịch bản 15 phút: mỗi 30-60 giây có 1 sự kiện, phút 5 và 10 có trùm, phút 15 sơ tán
    void BuildTimeline()
    {
        Color warnC = new Color(1f, 0.55f, 0.3f), purple = new Color(0.8f, 0.55f, 1f), gold = new Color(1f, 0.82f, 0.35f);
        System.Action<float, System.Action> at = (m, a) => timeline.Add(new Ev { at = m * 60f, run = a });
        at(0.5f, () => { Announce("BẦY QUÁI ĐANG VÂY!", "THE SWARM SURROUNDS YOU!", warnC); Ring(Crawler, 14); });
        at(1.0f, () => { Announce("ĐÀN SĂN MỒI LAO TỚI!", "HUNTER PACK INCOMING!", warnC); Pack(Runner, 9); });
        at(1.5f, () => { Ring(Crawler, 18); Pack(Runner, 5); });
        at(2.0f, () => { Announce("QUÁI TINH ANH XUẤT HIỆN", "AN ELITE APPEARS", gold); SpawnOne(Brute, true); Pack(Crawler, 8); });
        at(2.5f, () => { Announce("QUÁI PHUN AXIT! ĐỪNG ĐỨNG YÊN", "ACID SPITTERS! KEEP MOVING", new Color(0.7f, 1f, 0.3f)); Pack(Spitter, 4); });
        at(3.0f, () => { Announce("THUỶ TRIỀU QUÁI TỪ HANG!", "A TIDE POURS FROM THE NEST!", warnC); Tide(40); });
        at(3.5f, () => { Ring(Crawler, 24); Pack(Spitter, 3); });
        at(4.0f, () => { Announce("QUÁI TỰ NỔ! GIỮ KHOẢNG CÁCH", "BOMBERS! KEEP YOUR DISTANCE", new Color(1f, 0.6f, 0.2f)); Pack(Bomber, 6); });
        at(4.5f, () => { SpawnOne(Brute, true); Pack(Runner, 10); });
        at(5.0f, () => SpawnBoss());
        at(6.0f, () => { Announce("THUỶ TRIỀU QUÁI TỪ HANG!", "A TIDE POURS FROM THE NEST!", warnC); Tide(55); });
        at(6.5f, () => { Ring(Crawler, 26); Pack(Bomber, 6); });
        at(7.0f, () => { Announce("HAI QUÁI TINH ANH!", "TWIN ELITES!", gold); SpawnOne(Brute, true); SpawnOne(Brute, true); });
        at(7.5f, () => { Pack(Spitter, 6); Pack(Runner, 12); });
        at(8.0f, () => { Announce("BÃO BẦY ĐÀN!", "SWARM STORM!", warnC); Tide(70); Ring(Crawler, 20); });
        at(8.5f, () => { Pack(Bomber, 10); });
        at(9.0f, () => { Announce("ĐÀN SĂN MỒI KHỔNG LỒ!", "MASSIVE HUNTER PACK!", warnC); Pack(Runner, 20); SpawnOne(Brute, true); });
        at(10.0f, () => SpawnBoss());
        at(11.0f, () => { Tide(80); Pack(Spitter, 8); });
        at(11.5f, () => { Announce("BA QUÁI TINH ANH!", "TRIPLE ELITES!", gold); SpawnOne(Brute, true); SpawnOne(Brute, true); SpawnOne(Brute, true); });
        at(12.0f, () => { Ring(Crawler, 32); Pack(Bomber, 12); });
        at(13.0f, () => { Announce("CƠN THỊNH NỘ CỦA HÀNH TINH!", "THE PLANET IS ENRAGED!", purple); Tide(100); Pack(Runner, 20); });
        at(14.0f, () => { Pack(Spitter, 10); Pack(Bomber, 12); SpawnOne(Brute, true); SpawnOne(Brute, true); });
    }

    void OnDestroy()
    {
        if (I == this) { I = null; Alive.Clear(); grid.Clear(); usedCells.Clear(); }
    }

    void Update()
    {
        if (!Run.Active || Player.Instance == null) return;
        float dt = Time.deltaTime;
        RebuildGrid();
        Spawn(dt);
        Move(dt);
        UpdateShots(dt);
        CheckVictory();
    }

    // =====================================================================
    //  Sinh quái - khó dần theo thời gian
    // =====================================================================
    void Spawn(float dt)
    {
        float min = Run.Clock / 60f;

        // ---- sự kiện theo dòng thời gian ----
        foreach (var ev in timeline)
            if (!ev.done && Run.Clock >= ev.at)
            {
                ev.done = true;
                if (Run.Clock - ev.at > 5f) continue;      // bị tua qua (phím F7) -> bỏ, không dồn mọi đợt vào 1 lúc
                ev.run(); breather = Mathf.Max(breather, 6f);
            }

        // ---- thuỷ triều: quái tuôn ra liên tục từ 1 hướng ----
        if (tideLeft > 0)
        {
            tideAcc += 9f * dt;
            while (tideAcc >= 1f && tideLeft > 0 && Alive.Count < MaxAlive)
            {
                tideAcc -= 1f; tideLeft--;
                Create(tideLeft % 7 == 0 ? Runner : Crawler, tideFrom + Random.insideUnitCircle * 2f, false);
            }
        }

        // ---- sinh quái liên tục: tăng nhanh 5 phút đầu, sau sự kiện lớn thì nghỉ một chút ----
        breather -= dt;
        float rate = Mathf.Min(2.2f + min * 1.6f + Mathf.Max(0f, min - 5f) * 0.6f, 16f);   // đông hơn ngay từ đầu để luôn có áp lực
        if (breather > 0f) rate *= 0.5f;          // nhịp nghỉ sau đợt lớn
        if (Boss != null) rate *= 0.55f;           // đánh trùm: bớt quái thường
        if (Alive.Count < MaxAlive)
        {
            spawnAcc += rate * dt;
            while (spawnAcc >= 1f) { spawnAcc -= 1f; SpawnOne(PickType(min), false); }
        }

        // ---- sau phút 5: quái tinh anh định kỳ ----
        if (min >= 5f)
        {
            eliteTimer -= dt;
            if (eliteTimer <= 0f) { eliteTimer = 75f; SpawnOne(Brute, true); }
        }

        if (!warned14 && Run.Clock >= Run.WinTime - 30f)
        {
            warned14 = true;
            Announce("TÀU SƠ TÁN SẮP ĐẾN - CẦM CỰ 30 GIÂY!", "EVAC SHIP INBOUND - HOLD ON 30 SECONDS!", new Color(0.5f, 1f, 0.8f));
        }
    }

    void CheckVictory()
    {
        if (Run.Clock < Run.WinTime || Run.Over) return;
        Run.Victory = true;
        Run.Scrap += 50;                            // thưởng sơ tán thành công
        Run.End();
    }

    EnemyType PickType(float min)
    {
        // phút 0-1: bò sát | 1+: chạy nhanh | 2.5+: to xác, phun axit | 4+: tự nổ
        float wc = Mathf.Max(0.4f, 1f - min * 0.06f);
        float wr = min >= 1f ? Mathf.Min(0.35f + min * 0.05f, 0.7f) : 0f;
        float wb = min >= 2.5f ? Mathf.Min(0.05f + (min - 2.5f) * 0.015f, 0.18f) : 0f;   // to xác: ít nhưng đáng gờm
        float ws = min >= 2.5f ? Mathf.Min(0.08f + (min - 2.5f) * 0.02f, 0.25f) : 0f;
        float wx = min >= 4f ? Mathf.Min(0.08f + (min - 4f) * 0.02f, 0.25f) : 0f;
        float r = Random.value * (wc + wr + wb + ws + wx);
        if ((r -= wc) < 0f) return Crawler;
        if ((r -= wr) < 0f) return Runner;
        if ((r -= wb) < 0f) return Brute;
        if ((r -= ws) < 0f) return Spitter;
        return Bomber;
    }

    // Vòng vây quanh robot
    void Ring(EnemyType type, int n)
    {
        Vector2 c = Player.Instance.transform.position;
        for (int i = 0; i < n && Alive.Count < MaxAlive; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 13f;
            if (World.IsFree(p, 0.5f)) Create(type, p, false);
        }
    }

    // Một đàn túm tụm lao tới từ 1 hướng
    void Pack(EnemyType type, int n)
    {
        Vector2 c = Player.Instance.transform.position;
        float a = Random.Range(0f, Mathf.PI * 2f);
        Vector2 center = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 15f;
        for (int i = 0; i < n && Alive.Count < MaxAlive; i++)
        {
            Vector2 p = center + Random.insideUnitCircle * 2.2f;
            if (!World.IsFree(p, 0.4f)) p = World.SpawnPointAround(c, 13f, 17f);
            Create(type, p, false);
        }
    }

    // Thuỷ triều: quái tuôn ra từ hang gần nhất trong vài giây
    void Tide(int n)
    {
        Vector2 c = Player.Instance.transform.position;
        Vector2 nest = NearestNest(c);
        tideFrom = (nest - c).magnitude < 26f && (nest - c).magnitude > 8f ? nest : World.SpawnPointAround(c, 14f, 16f);
        tideLeft += n;
    }

    public void DevSpawnBoss() { SpawnBoss(); }

    void SpawnBoss()
    {
        if (Boss != null) return;
        bossLevel++;
        Vector2 c = Player.Instance.transform.position;
        Vector2 p = World.SpawnPointAround(c, 11f, 13f);
        Announce("MẸ BẦY ĐÃ THỨC GIẤC!", "THE HIVE QUEEN AWAKENS!", new Color(1f, 0.35f, 0.5f));
        World.Shake(0.6f);
        var e = Create(Queen, p, false);
        e.boss = true;
        // máu trùm không nhân theo thời gian như quái thường (sẽ quá trâu) - phút 5 ~2400, phút 10 ~6200
        e.maxHp = e.hp = Queen.hp * (1f + Run.Clock / 60f * 0.14f) * (bossLevel == 1 ? 1f : 2.2f);
        e.damage *= bossLevel == 1 ? 1f : 1.4f;
        e.aiT = 4f; e.aiT2 = 6f; e.aiState = 0;
        Boss = e;
        breather = 0f;
    }
    void SpawnOne(EnemyType type, bool elite)
    {
        Vector2 pp = Player.Instance.transform.position;
        Vector2 pos;
        // 35% chui ra từ hang quái gần nhất (nếu hang ở gần nhưng ngoài màn hình)
        Vector2 nest = NearestNest(pp);
        float dn = Vector2.Distance(nest, pp);
        if (!elite && World.Nests.Count > 0 && Random.value < 0.35f && dn > 9f && dn < 24f)
            pos = nest + Random.insideUnitCircle * 1.2f;
        else
            pos = World.SpawnPointAround(pp, 14f, 18f);
        Create(type, pos, elite);
    }

    static Vector2 NearestNest(Vector2 p)
    {
        Vector2 best = p; float bd = float.MaxValue;
        foreach (var n in World.Nests)
        {
            float d = (n - p).sqrMagnitude;
            if (d < bd) { bd = d; best = n; }
        }
        return best;
    }

    public Enemy Create(EnemyType type, Vector2 pos, bool elite)
    {
        Stack<Enemy> st;
        if (!pool.TryGetValue(type, out st)) { st = new Stack<Enemy>(); pool[type] = st; }
        Enemy e = st.Count > 0 ? st.Pop() : Build(type);
        float m = Run.Clock / 60f;
        float scale = 1f + m * 0.36f + m * m * 0.016f;               // máu tăng theo thời gian (10 phút ~ x5.5)
        e.elite = elite;
        e.maxHp = e.hp = type.hp * scale * (elite ? 14f : 1f);
        e.damage = type.damage * (elite ? 1.6f : 1f) * (1f + m * 0.045f);   // đánh đau dần
        e.radius = type.radius * (elite ? 1.35f : 1f);   // tinh anh to vừa phải, không che màn hình
        e.xp = type.xp * (elite ? 8f : 1f) * (1f + m * 0.08f);              // rơi nhiều năng lượng hơn về cuối
        e.pos = pos;
        e.knock = Vector2.zero;
        e.flash = 0f;
        e.slowT = 0f;
        e.boss = false;
        e.aiT = Random.Range(0.8f, 2.2f); e.aiT2 = 0f; e.aiState = 0;
        if (e.warn != null) e.warn.gameObject.SetActive(false);
        e.alive = true;
        e.t.position = pos;
        e.t.localScale = Vector3.one * (elite ? 1.7f : 1f);
        e.t.Find("Elite").gameObject.SetActive(elite);
        e.body.color = e.baseColor;
        e.t.gameObject.SetActive(true);
        Alive.Add(e);
        return e;
    }

    Enemy Build(EnemyType type)
    {
        var e = new Enemy { type = type };
        e.t = Boot.New(type.id, container).transform;
        e.visual = Boot.New("Visual", e.t).transform;
        Color c = type.color;
        Color dark = c * 0.6f; dark.a = 1f;
        Art.Put(e.t, "Shadow", Art.Circle, new Color(0, 0, 0, 0.3f), new Vector2(0f, -0.38f) * (type.radius / 0.42f),
                new Vector2(0.95f, 0.4f) * (type.radius / 0.42f), 6);
        var elite = Art.Put(e.t, "Elite", Art.Ring, new Color(1f, 0.8f, 0.25f, 0.9f), Vector2.zero, Vector2.one * type.radius * 2.6f, 7);
        elite.gameObject.SetActive(false);
        var v = e.visual;
        e.fxColor = c;

        // Bật "Use Monster Builder" trong Skin -> dùng quái lắp ráp (kiểu hoạt hình nhìn thẳng)
        var skin = UiKit.Skin;
        var look = skin != null ? skin.LookFor(type.id) : null;
        if (skin != null && skin.useMonsterBuilder && look != null && look.body != null)
        {
            BuildMonster(e, look, type);
            return e;
        }

        // Mặc định: sinh vật ngoài hành tinh NHÌN TỪ TRÊN XUỐNG, cùng phong cách với bản đồ
        BuildAlien(e, type, c);
        return e;
    }

    // =====================================================================
    //  Quái nhìn từ trên xuống (phong cách phẳng, viền tối, điểm sáng - giống ảnh Kenney trên bản đồ).
    //  Đầu quay theo trục +X; Move() xoay cả con theo hướng di chuyển và cho chân cử động.
    // =====================================================================
    static void BuildAlien(Enemy e, EnemyType type, Color c)
    {
        var v = e.visual;
        e.topDown = true;
        e.legs.Clear();
        Color outline = c * 0.42f; outline.a = 1f;
        Color dark = c * 0.62f; dark.a = 1f;
        Color light = Color.Lerp(c, Color.white, 0.38f);
        Color shine = new Color(1f, 1f, 1f, 0.28f);
        Color eyeCol = new Color(1f, 0.28f, 0.2f);
        float s = type.radius / 0.34f;                 // tỉ lệ theo bán kính (bò sát = 1)

        System.Func<string, Sprite, Color, Vector2, Vector2, int, float, SpriteRenderer> P =
            (n, sp, col, pos, sc, order, rot) => Art.Put(v, n, sp, col, pos * s, sc * s, order, rot);

        System.Action<Vector2, Vector2, float> Leg = (pos, size, rot) =>
        {
            var l = P("Leg", Art.Square, outline, pos, size, 6, rot);
            e.legs.Add(l.transform);
            e.legBase.Add(rot);
        };

        switch (type.look)
        {
            case 0: // BÒ SÁT: bọ giáp tím, mai tách đôi, 6 chân, càng hàm
                for (int i = 0; i < 3; i++)
                {
                    float x = -0.14f + i * 0.14f;
                    float splay = (i - 1) * 25f;          // chân trước xoè về trước, chân sau xoè về sau
                    Leg(new Vector2(x, 0.21f), new Vector2(0.05f, 0.3f), -splay);
                    Leg(new Vector2(x, -0.21f), new Vector2(0.05f, 0.3f), splay);
                }
                P("Outline", Art.Circle, outline, Vector2.zero, new Vector2(0.64f, 0.5f), 7, 0f);
                e.body = P("Shell", Art.Circle, c, new Vector2(-0.02f, 0f), new Vector2(0.56f, 0.43f), 8, 0f);
                P("Split", Art.Square, outline, new Vector2(-0.06f, 0f), new Vector2(0.42f, 0.025f), 9, 0f);
                P("Shine L", Art.Circle, shine, new Vector2(-0.1f, 0.09f), new Vector2(0.22f, 0.08f), 9, 0f);
                P("Head", Art.Circle, dark, new Vector2(0.27f, 0f), new Vector2(0.2f, 0.22f), 9, 0f);
                P("Jaw L", Art.Triangle, light, new Vector2(0.38f, 0.06f), new Vector2(0.07f, 0.12f), 9, -110f);
                P("Jaw R", Art.Triangle, light, new Vector2(0.38f, -0.06f), new Vector2(0.07f, 0.12f), 9, -70f);
                P("Eye Glow", Art.Glow, new Color(1f, 0.3f, 0.2f, 0.55f), new Vector2(0.31f, 0f), new Vector2(0.22f, 0.22f), 10, 0f);
                P("Eye L", Art.Circle, eyeCol, new Vector2(0.31f, 0.05f), Vector2.one * 0.05f, 10, 0f);
                P("Eye R", Art.Circle, eyeCol, new Vector2(0.31f, -0.05f), Vector2.one * 0.05f, 10, 0f);
                break;

            case 1: // CHẠY NHANH: sinh vật hình mũi tên, 4 chân dài, gai đầu, đuôi nhọn, 1 mắt
                Leg(new Vector2(0.08f, 0.16f), new Vector2(0.04f, 0.42f), 35f);
                Leg(new Vector2(0.08f, -0.16f), new Vector2(0.04f, 0.42f), -35f);
                Leg(new Vector2(-0.1f, 0.16f), new Vector2(0.04f, 0.4f), -30f);
                Leg(new Vector2(-0.1f, -0.16f), new Vector2(0.04f, 0.4f), 30f);
                P("Tail", Art.Triangle, dark, new Vector2(-0.34f, 0f), new Vector2(0.12f, 0.24f), 7, 90f);
                P("Outline", Art.Diamond, outline, Vector2.zero, new Vector2(0.7f, 0.36f), 7, 0f);
                e.body = P("Body", Art.Diamond, c, Vector2.zero, new Vector2(0.62f, 0.29f), 8, 0f);
                P("Ridge", Art.Diamond, dark, new Vector2(-0.04f, 0f), new Vector2(0.4f, 0.08f), 9, 0f);
                P("Shine", Art.Diamond, shine, new Vector2(0.02f, 0.05f), new Vector2(0.3f, 0.06f), 9, 0f);
                P("Spike", Art.Triangle, light, new Vector2(0.36f, 0f), new Vector2(0.13f, 0.2f), 9, -90f);
                P("Eye Glow", Art.Glow, new Color(1f, 0.75f, 0.2f, 0.6f), new Vector2(0.18f, 0f), new Vector2(0.24f, 0.24f), 10, 0f);
                P("Eye", Art.Circle, new Color(1f, 0.8f, 0.25f), new Vector2(0.18f, 0f), Vector2.one * 0.08f, 10, 0f);
                P("Pupil", Art.Square, Color.black, new Vector2(0.18f, 0f), new Vector2(0.016f, 0.06f), 10, 0f);
                break;

            case 2: // TO XÁC: giáp xác lớn, mai nhiều lớp, sừng ngà, gai lưng, đốm phát quang
                Leg(new Vector2(0.32f, 0.62f), new Vector2(0.14f, 0.36f), 20f);
                Leg(new Vector2(0.32f, -0.62f), new Vector2(0.14f, 0.36f), -20f);
                Leg(new Vector2(-0.3f, 0.62f), new Vector2(0.14f, 0.36f), -20f);
                Leg(new Vector2(-0.3f, -0.62f), new Vector2(0.14f, 0.36f), 20f);
                for (int i = 0; i < 5; i++)
                {
                    float a = 140f + i * 20f;
                    Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                    P("Back Spike", Art.Triangle, outline, d * 0.72f, new Vector2(0.18f, 0.24f), 7, a - 90f);
                }
                P("Outline", Art.Circle, outline, Vector2.zero, new Vector2(1.5f, 1.4f), 7, 0f);
                e.body = P("Shell", Art.Circle, c, Vector2.zero, new Vector2(1.38f, 1.28f), 8, 0f);
                P("Plate 1", Art.Circle, dark, new Vector2(-0.12f, 0f), new Vector2(0.95f, 0.9f), 9, 0f);
                P("Plate 2", Art.Circle, c, new Vector2(-0.16f, 0f), new Vector2(0.72f, 0.66f), 9, 0f);
                P("Seam", Art.Square, outline, new Vector2(-0.14f, 0f), new Vector2(0.9f, 0.04f), 9, 0f);
                P("Shine", Art.Circle, shine, new Vector2(-0.2f, 0.3f), new Vector2(0.55f, 0.18f), 9, 0f);
                for (int i = 0; i < 3; i++)
                    P("Glow Spot", Art.Glow, new Color(0.7f, 1f, 0.45f, 0.7f), new Vector2(-0.42f + i * 0.14f, (i - 1) * 0.28f), Vector2.one * 0.18f, 10, 0f);
                P("Head", Art.Circle, dark, new Vector2(0.56f, 0f), new Vector2(0.42f, 0.5f), 9, 0f);
                P("Horn L", Art.Triangle, new Color(0.88f, 0.82f, 0.68f), new Vector2(0.74f, 0.2f), new Vector2(0.16f, 0.36f), 10, -110f);
                P("Horn R", Art.Triangle, new Color(0.88f, 0.82f, 0.68f), new Vector2(0.74f, -0.2f), new Vector2(0.16f, 0.36f), 10, -70f);
                P("Eye Glow", Art.Glow, new Color(1f, 0.3f, 0.2f, 0.55f), new Vector2(0.62f, 0f), new Vector2(0.42f, 0.42f), 10, 0f);
                P("Eye L", Art.Circle, eyeCol, new Vector2(0.62f, 0.1f), Vector2.one * 0.09f, 11, 0f);
                P("Eye R", Art.Circle, eyeCol, new Vector2(0.62f, -0.1f), Vector2.one * 0.09f, 11, 0f);
                break;

            case 3: // PHUN AXIT: túi khí phồng màu vàng xanh, vòi phun phía trước, 4 chân ngắn
                Leg(new Vector2(0.1f, 0.22f), new Vector2(0.05f, 0.22f), -20f);
                Leg(new Vector2(0.1f, -0.22f), new Vector2(0.05f, 0.22f), 20f);
                Leg(new Vector2(-0.12f, 0.22f), new Vector2(0.05f, 0.22f), 20f);
                Leg(new Vector2(-0.12f, -0.22f), new Vector2(0.05f, 0.22f), -20f);
                P("Outline", Art.Circle, outline, new Vector2(-0.04f, 0f), new Vector2(0.62f, 0.56f), 7, 0f);
                e.body = P("Sac", Art.Circle, c, new Vector2(-0.04f, 0f), new Vector2(0.55f, 0.49f), 8, 0f);
                P("Sac Glow", Art.Glow, new Color(0.8f, 1f, 0.3f, 0.5f), new Vector2(-0.08f, 0f), new Vector2(0.42f, 0.38f), 9, 0f);
                P("Spot 1", Art.Circle, dark, new Vector2(-0.16f, 0.1f), Vector2.one * 0.08f, 9, 0f);
                P("Spot 2", Art.Circle, dark, new Vector2(-0.2f, -0.08f), Vector2.one * 0.06f, 9, 0f);
                P("Shine", Art.Circle, shine, new Vector2(-0.1f, 0.12f), new Vector2(0.2f, 0.08f), 9, 0f);
                P("Nozzle", Art.Square, outline, new Vector2(0.27f, 0f), new Vector2(0.16f, 0.1f), 9, 0f);
                P("Nozzle Tip", Art.Circle, new Color(0.8f, 1f, 0.4f), new Vector2(0.35f, 0f), Vector2.one * 0.07f, 10, 0f);
                P("Eye", Art.Circle, eyeCol, new Vector2(0.16f, 0f), Vector2.one * 0.06f, 10, 0f);
                break;

            case 4: // TỰ NỔ: bọ cam có lõi phát sáng, vỏ nứt, 4 chân nhỏ
                Leg(new Vector2(0.08f, 0.2f), new Vector2(0.045f, 0.22f), -25f);
                Leg(new Vector2(0.08f, -0.2f), new Vector2(0.045f, 0.22f), 25f);
                Leg(new Vector2(-0.1f, 0.2f), new Vector2(0.045f, 0.22f), 25f);
                Leg(new Vector2(-0.1f, -0.2f), new Vector2(0.045f, 0.22f), -25f);
                P("Outline", Art.Circle, outline, Vector2.zero, new Vector2(0.58f, 0.54f), 7, 0f);
                e.body = P("Shell", Art.Circle, c, Vector2.zero, new Vector2(0.51f, 0.47f), 8, 0f);
                P("Core Glow", Art.Glow, new Color(1f, 0.85f, 0.3f, 0.9f), Vector2.zero, new Vector2(0.5f, 0.5f), 9, 0f);
                P("Core", Art.Circle, new Color(1f, 0.95f, 0.6f), Vector2.zero, Vector2.one * 0.14f, 9, 0f);
                P("Crack 1", Art.Square, outline, new Vector2(-0.08f, 0.08f), new Vector2(0.2f, 0.025f), 9, 40f);
                P("Crack 2", Art.Square, outline, new Vector2(-0.06f, -0.1f), new Vector2(0.18f, 0.025f), 9, -35f);
                P("Eye L", Art.Circle, Color.black, new Vector2(0.2f, 0.06f), Vector2.one * 0.05f, 10, 0f);
                P("Eye R", Art.Circle, Color.black, new Vector2(0.2f, -0.06f), Vector2.one * 0.05f, 10, 0f);
                break;

            default: // TRÙM MẸ BẦY: bụng trứng phát sáng, ngực giáp, vương miện gai, 6 chân dài
                for (int i = 0; i < 3; i++)
                {
                    float x = 0.02f + i * 0.1f;
                    float splay = (i - 1) * 28f;
                    Leg(new Vector2(x, 0.2f), new Vector2(0.035f, 0.3f), -splay);
                    Leg(new Vector2(x, -0.2f), new Vector2(0.035f, 0.3f), splay);
                }
                P("Abdomen Outline", Art.Circle, outline, new Vector2(-0.18f, 0f), new Vector2(0.5f, 0.4f), 7, 0f);
                P("Abdomen", Art.Circle, dark, new Vector2(-0.18f, 0f), new Vector2(0.45f, 0.35f), 8, 0f);
                for (int i = 0; i < 4; i++)
                    P("Egg Glow", Art.Glow, new Color(1f, 0.45f, 0.8f, 0.8f), new Vector2(-0.28f + (i % 2) * 0.1f, (i / 2 - 0.5f) * 0.14f), Vector2.one * 0.1f, 9, 0f);
                P("Thorax Outline", Art.Circle, outline, new Vector2(0.08f, 0f), new Vector2(0.3f, 0.3f), 8, 0f);
                e.body = P("Thorax", Art.Circle, c, new Vector2(0.08f, 0f), new Vector2(0.26f, 0.26f), 9, 0f);
                P("Shine", Art.Circle, shine, new Vector2(0.05f, 0.05f), new Vector2(0.12f, 0.05f), 10, 0f);
                P("Head", Art.Circle, dark, new Vector2(0.24f, 0f), new Vector2(0.15f, 0.17f), 10, 0f);
                for (int i = -2; i <= 2; i++)
                    P("Crown", Art.Triangle, new Color(1f, 0.75f, 0.9f), new Vector2(0.27f, i * 0.035f), new Vector2(0.04f, 0.09f), 11, -90f + i * 18f);
                for (int i = 0; i < 4; i++)
                    P("Eye", Art.Circle, eyeCol, new Vector2(0.28f, (i - 1.5f) * 0.03f), Vector2.one * 0.025f, 11, 0f);
                break;
        }
        e.baseColor = c;
        e.fxColor = c;
    }

    // Lắp quái: thân ở giữa, chân dưới, tay hai bên, mắt + miệng trên thân, sừng trên đầu.
    // Bộ phận trắng được nhuộm theo bảng màu của game (tay chân tối hơn thân),
    // có viền tối bao quanh + quầng sáng dưới chân để hoà vào bản đồ.
    static void BuildMonster(Enemy e, RustfallSkin.MonsterLook look, EnemyType type)
    {
        var v = e.visual;
        float target = type.radius * 2.3f * look.size;                 // chiều cao thân (đơn vị bản đồ)
        Vector2 bs = look.body.bounds.size;
        float k = target / Mathf.Max(bs.x, bs.y);                      // hệ số chung cho mọi bộ phận
        float w = bs.x * k, h = bs.y * k;
        Color tint = look.tint;
        Color limb = tint * 0.6f; limb.a = 1f;
        Color outline = new Color(0.05f, 0.03f, 0.07f, 0.9f);

        // quầng sáng màu dưới chân
        Art.Put(v, "Aura", Art.Glow, new Color(tint.r, tint.g, tint.b, 0.32f), new Vector2(0f, -h * 0.25f), new Vector2(w * 2.2f, h * 1.3f), 4);

        System.Func<Sprite, Vector2, int, bool, Color, SpriteRenderer> part = (s, pos, order, flip, col) =>
        {
            if (look.outline)
            {
                var o = Art.Put(v, s.name + " Outline", s, outline, pos, Vector2.one * k * 1.14f, 5);
                o.flipX = flip;
            }
            var sr = Art.Put(v, s.name, s, col, pos, Vector2.one * k, order);
            sr.flipX = flip;
            return sr;
        };

        if (look.leg != null)
        {
            float lh = look.leg.bounds.size.y * k;
            part(look.leg, new Vector2(-w * 0.22f, -h * 0.38f - lh * 0.3f), 6, true, limb);
            part(look.leg, new Vector2(w * 0.22f, -h * 0.38f - lh * 0.3f), 6, false, limb);
        }
        if (look.arm != null)
        {
            float ah = look.arm.bounds.size.y * k;
            part(look.arm, new Vector2(-w * 0.48f, -h * 0.05f - ah * 0.15f), 7, true, limb);
            part(look.arm, new Vector2(w * 0.48f, -h * 0.05f - ah * 0.15f), 7, false, limb);
        }
        if (look.detail != null)
        {
            part(look.detail, new Vector2(-w * 0.26f, h * 0.48f), 7, true, limb);
            part(look.detail, new Vector2(w * 0.26f, h * 0.48f), 7, false, limb);
        }
        e.body = part(look.body, Vector2.zero, 8, false, tint);
        if (look.eye != null)
        {
            int n = Mathf.Clamp(look.eyes, 1, 3);
            float eyeK = k * (n == 1 ? 1.25f : 1f) * look.eyeScale;
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0f : (i - (n - 1) * 0.5f) * w * 0.32f;
                Vector2 at = new Vector2(x, h * 0.12f);
                // mắt phát sáng nhẹ cho cảm giác thù địch
                Art.Put(v, "Eye Glow", Art.Glow, new Color(1f, 0.35f, 0.25f, 0.5f), at, Vector2.one * eyeK * 1.5f, 9);
                var eye = Art.Put(v, "Eye", look.eye, Color.white, at, Vector2.one * eyeK, 10);
                eye.flipX = i == 0 && n > 1;
            }
        }
        if (look.mouth != null) Art.Put(v, look.mouth.name, look.mouth, Color.white, new Vector2(0f, -h * 0.17f), Vector2.one * k, 10);
        e.baseColor = tint;
        e.fxColor = tint;
        e.monster = true;
    }
    static void Eye(Transform v, Vector2 at, float size)
    {
        Art.Put(v, "Eye", Art.Circle, Color.white, at, Vector2.one * size, 9);
        Art.Put(v, "Pupil", Art.Circle, new Color(0.1f, 0.05f, 0.15f), at + new Vector2(0f, -0.02f), Vector2.one * size * 0.5f, 10);
    }

    // =====================================================================
    //  Di chuyển + đẩy nhau + chạm robot
    // =====================================================================
    void Move(float dt)
    {
        var pl = Player.Instance;
        Vector2 pp = pl.transform.position;
        float decay = Mathf.Exp(-9f * dt);
        for (int i = 0; i < Alive.Count; i++)
        {
            var e = Alive[i];
            Vector2 to = pp - e.pos;
            float d = to.magnitude;
            Vector2 dir = d > 0.001f ? to / d : Vector2.zero;

            float dps;
            float slow = World.HazardAt(e.pos, out dps);
            if (e.slowT > 0f) { slow *= 0.65f; e.slowT -= dt; }
            // ---- hành vi riêng từng loại ----
            Vector2 moveDir = dir;
            float spd = e.type.speed;
            switch (e.type.ai)
            {
                case 1: // PHUN AXIT: giữ khoảng cách 5-7.5 ô, đi vòng, bắn cầu axit
                    if (d < 5f) moveDir = -dir * 0.6f;
                    else if (d < 7.5f) moveDir = new Vector2(-dir.y, dir.x) * 0.5f;
                    e.aiT -= dt;
                    if (e.aiT <= 0f && d < 10f) { e.aiT = 2.3f; Shoot(e.pos + dir * e.radius, dir, 5.5f, e.damage); }
                    break;
                case 2: // TỰ NỔ: lao tới, sát robot thì đứng lại nhấp nháy rồi nổ
                    if (e.aiState == 0)
                    {
                        if (d < 1.9f) { e.aiState = 1; e.aiT = 0.75f; Warn(e, true); }
                    }
                    else
                    {
                        moveDir = Vector2.zero;
                        e.aiT -= dt;
                        float k = 1f - Mathf.Clamp01(e.aiT / 0.75f);
                        e.warn.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, BomberRadius * 2f, k) / e.t.localScale.x;
                        e.warn.color = new Color(1f, 0.25f, 0.15f, 0.35f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 30f)));
                        e.flash = Mathf.Repeat(Time.time * 8f, 1f) < 0.5f ? 0.05f : 0f;
                        if (e.aiT <= 0f) { boomQueue.Add(e); }
                    }
                    break;
                case 3: // TRÙM: triệu hồi đàn con + lao húc có cảnh báo
                    e.aiT -= dt;
                    if (e.aiT <= 0f)
                    {
                        e.aiT = 7f;
                        Fx.Ring(e.pos, 0.5f, 3.5f, new Color(0.9f, 0.4f, 0.8f, 0.9f), 0.5f);
                        for (int s2 = 0; s2 < 5 && Alive.Count < MaxAlive; s2++)
                            Create(Crawler, e.pos + Random.insideUnitCircle * 2.2f, false);
                    }
                    if (e.aiState == 0)
                    {
                        e.aiT2 -= dt;
                        if (e.aiT2 <= 0f && d < 13f) { e.aiState = 1; e.aiT2 = 0.9f; e.aiDir = dir; Warn(e, false); }
                    }
                    else if (e.aiState == 1)
                    {
                        moveDir = Vector2.zero;
                        e.aiT2 -= dt;
                        e.warn.color = new Color(1f, 0.2f, 0.2f, 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 20f)));
                        if (e.aiT2 <= 0f) { e.aiState = 2; e.aiT2 = 0.6f; e.warn.gameObject.SetActive(false); Sfx.Play(Snd.Missile); World.Shake(0.15f); }
                    }
                    else
                    {
                        moveDir = e.aiDir;
                        spd = 11f;
                        e.aiT2 -= dt;
                        if (e.aiT2 <= 0f) { e.aiState = 0; e.aiT2 = Random.Range(5f, 7f); }
                    }
                    break;
            }
            Vector2 step = moveDir * spd * slow * dt;

            // đẩy nhau ra để bầy quái không chồng lên một chỗ
            Vector2 sep = Vector2.zero;
            Query(e.pos, e.radius * 2f, tmp);
            for (int k = 0; k < tmp.Count; k++)
            {
                var o = tmp[k];
                if (o == e) continue;
                Vector2 diff = e.pos - o.pos;
                float dd = diff.magnitude, min = e.radius + o.radius;
                if (dd < min && dd > 0.0001f) sep += diff / dd * (min - dd);
            }

            e.pos += step + sep * 0.45f + e.knock * dt;
            e.knock *= decay;
            e.pos = World.Resolve(e.pos, e.radius);
            e.t.position = e.pos;

            if (e.topDown)
            {
                // quay đầu theo hướng đi + chân bước luân phiên
                Vector2 face = (e.type.ai == 3 && e.aiState > 0) ? e.aiDir : dir;
                float want = Mathf.Atan2(face.y, face.x) * Mathf.Rad2Deg;
                float curA = e.visual.localEulerAngles.z;
                e.visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.MoveTowardsAngle(curA, want, 360f * dt));
                float phase = (Time.time + i * 0.37f) * (8f + e.type.speed * 3f);
                for (int l = 0; l < e.legs.Count; l++)
                    e.legs[l].localRotation = Quaternion.Euler(0f, 0f, e.legBase[l] + Mathf.Sin(phase + l * Mathf.PI) * 14f);
                float breathe = 1f + Mathf.Sin(phase * 0.5f) * 0.03f;
                e.visual.localScale = new Vector3(breathe, breathe, 1f);
            }
            else
            {
                // nhìn về phía robot + nhún nhảy
                float sx = dir.x < 0f ? -1f : 1f;
                float bob = 1f + Mathf.Sin((Time.time + i * 0.37f) * 10f) * 0.05f;
                e.visual.localScale = new Vector3(sx * bob, 2f - bob, 1f);
            }

            if (e.flash > 0f) { e.flash -= dt; e.body.color = e.monster ? new Color(1f, 0.45f, 0.45f) : Color.white; }
            else e.body.color = e.baseColor;

            if (e.type.ai != 2 && d < e.radius + pl.Radius && pl.Hurt(e.damage) && pl.S.thorns > 0f)
            {
                // Giáp Gai Điện: phản sát thương + tia điện nhỏ
                Fx.Bolt(pp, e.pos, new Color(1f, 0.85f, 0.4f));
                Hit(e, pl.S.thorns * pl.S.damage, -dir, 6f);
            }
        }

        // quái tự nổ: xử lý sau vòng lặp để không làm hỏng danh sách đang duyệt
        for (int b = 0; b < boomQueue.Count; b++) Detonate(boomQueue[b]);
        boomQueue.Clear();
    }

    const float BomberRadius = 1.9f;
    readonly List<Enemy> boomQueue = new List<Enemy>();

    // Vòng cảnh báo (tự nổ) hoặc vạch cảnh báo hướng lao (trùm)
    static void Warn(Enemy e, bool ring)
    {
        if (e.warn == null)
            e.warn = Art.Put(e.t, "Warn", ring ? Art.Ring : Art.Square, new Color(1f, 0.25f, 0.2f, 0.5f), Vector2.zero, Vector2.one, 5);
        e.warn.gameObject.SetActive(true);
        if (ring)
        {
            e.warn.transform.localPosition = Vector3.zero;
            e.warn.transform.localRotation = Quaternion.identity;
        }
        else
        {
            float len = 9f;
            e.warn.transform.localPosition = (Vector3)(e.aiDir * len * 0.5f) / e.t.localScale.x;
            e.warn.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(e.aiDir.y, e.aiDir.x) * Mathf.Rad2Deg);
            e.warn.transform.localScale = new Vector3(len, e.radius * 1.6f, 1f) / e.t.localScale.x;
        }
    }

    void Detonate(Enemy e)
    {
        if (!e.alive) return;
        var pl = Player.Instance;
        Fx.Boom(e.pos, BomberRadius);
        Fx.Sparks(e.pos, new Color(1f, 0.6f, 0.2f), 10);
        World.Shake(0.25f);
        Sfx.Play(Snd.Explode);
        if (pl != null && (e.pos - (Vector2)pl.transform.position).magnitude < BomberRadius + pl.Radius) pl.Hurt(e.damage);
        // nổ trúng cả quái xung quanh
        Query(e.pos, BomberRadius, tmp);
        foreach (var o in tmp.ToArray())
            if (o != e && (o.pos - e.pos).sqrMagnitude < BomberRadius * BomberRadius) Hit(o, 25f, (o.pos - e.pos).normalized, 6f);
        if (e.warn != null) e.warn.gameObject.SetActive(false);
        Kill(e);
    }

    // =====================================================================
    //  Đạn axit của quái
    // =====================================================================
    void Shoot(Vector2 from, Vector2 dir, float speed, float dmg)
    {
        Shot s = shotPool.Count > 0 ? shotPool.Pop() : null;
        if (s == null)
        {
            s = new Shot { t = Boot.New("Acid", container).transform };
            Art.Put(s.t, "Glow", Art.Glow, new Color(0.6f, 1f, 0.25f, 0.6f), Vector2.zero, Vector2.one * 0.75f, 26);
            Art.Put(s.t, "Core", Art.Circle, new Color(0.8f, 1f, 0.4f), Vector2.zero, Vector2.one * 0.24f, 27);
        }
        s.pos = from; s.vel = dir * speed; s.dmg = dmg; s.life = 3f;
        s.t.position = from;
        s.t.gameObject.SetActive(true);
        shots.Add(s);
        Sfx.Play(Snd.Zap, 0.4f);
    }

    void UpdateShots(float dt)
    {
        var pl = Player.Instance;
        Vector2 pp = pl.transform.position;
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var s = shots[i];
            s.pos += s.vel * dt;
            s.life -= dt;
            s.t.position = s.pos;
            bool dead = s.life <= 0f || !World.IsFree(s.pos, 0.05f);
            if (!dead && (s.pos - pp).sqrMagnitude < (pl.Radius + 0.18f) * (pl.Radius + 0.18f))
            {
                pl.Hurt(s.dmg);
                dead = true;
            }
            if (dead)
            {
                Fx.Burst(s.pos, new Color(0.7f, 1f, 0.3f), 0.8f);
                s.t.gameObject.SetActive(false);
                shotPool.Push(s);
                shots.RemoveAt(i);
            }
        }
    }

    // =====================================================================
    //  Gây sát thương / tiêu diệt
    // =====================================================================
    public static void Hit(Enemy e, float dmg, Vector2 knockDir, float knock = 4f)
    {
        if (e == null || !e.alive) return;
        // Ma Trận Chí Mạng: x2 sát thương
        bool crit = Player.Instance != null && Player.Instance.S.crit > 0f && Random.value < Player.Instance.S.crit;
        if (crit) dmg *= 2f;
        e.hp -= dmg;
        e.flash = 0.08f;
        e.knock += knockDir * (e.boss ? knock * 0.03f : e.elite ? knock * 0.15f : knock);
        Fx.Number(e.pos + new Vector2(0f, e.radius + 0.2f), dmg, crit);
        if (Random.value < 0.35f) Fx.Sparks(e.pos, e.fxColor, 2);
        Sfx.Play(Snd.Hit);
        if (e.hp <= 0f) Kill(e);
    }

    public static void Slow(Enemy e, float seconds) { if (e != null && e.alive) e.slowT = Mathf.Max(e.slowT, seconds); }

    // Quái có nhiều quái xung quanh nhất trong số vài quái ngẫu nhiên (để nhắm vào đám đông)
    public static Enemy BestCluster(Vector2 around, float range, int samples = 6)
    {
        Enemy best = null; int bestN = -1;
        for (int i = 0; i < samples; i++)
        {
            var e = RandomInRange(around, range);
            if (e == null) break;
            Query(e.pos, 2f, tmp);
            if (tmp.Count > bestN) { bestN = tmp.Count; best = e; }
        }
        return best;
    }

    static void Kill(Enemy e)
    {
        e.alive = false;
        Alive.Remove(e);
        Run.Kills++;
        // Bộ Thu Hồi Sinh Học: có cơ hội hồi máu khi hạ quái
        var pl = Player.Instance;
        if (pl != null && pl.S.killHeal > 0f && Random.value < pl.S.killHeal) pl.Heal(2f);
        Fx.Burst(e.pos, e.fxColor, e.radius * 2.6f);
        Fx.Sparks(e.pos, e.fxColor, e.elite ? 16 : 5);
        if (e.elite) { World.Shake(0.45f); Fx.Ring(e.pos, 0.5f, 4f, new Color(1f, 0.8f, 0.3f, 0.9f), 0.45f); }
        Sfx.Play(e.elite ? Snd.EliteDie : Snd.EnemyDie);

        // rơi đồ
        Loot.Drop(e.pos, Loot.Energy, e.xp);
        float r = Random.value;
        if (e.boss)
        {
            // hạ trùm: rương (thẻ thưởng), hồi máu, nam châm, phế liệu + vài giây yên bình
            if (I != null)
            {
                for (int c = 0; c < I.bossLevel; c++) Loot.Drop(e.pos + Random.insideUnitCircle * 0.8f, Loot.Chest, 0f);
                I.breather = 12f;
            }
            Loot.Drop(e.pos + Vector2.right * 1f, Loot.Heal, 50f);
            Loot.Drop(e.pos + Vector2.left * 1f, Loot.Magnet, 0f);
            Loot.Drop(e.pos + Vector2.down * 1f, Loot.Scrap, 25f);
            Fx.Ring(e.pos, 0.5f, 7f, new Color(1f, 0.5f, 0.8f, 0.9f), 0.7f);
            Fx.ScreenFlash(new Color(1f, 0.6f, 0.8f), 0.6f);
            World.Shake(0.7f);
            Announce("MẸ BẦY ĐÃ BỊ TIÊU DIỆT!", "THE HIVE QUEEN IS DOWN!", new Color(1f, 0.82f, 0.35f));
            if (Boss == e) Boss = null;
        }
        else if (e.elite)
        {
            // tinh anh: rương thẻ thưởng + pin + phế liệu
            Loot.Drop(e.pos + Vector2.up * 0.6f, Loot.Chest, 0f);
            Loot.Drop(e.pos + Vector2.right * 0.6f, Loot.Heal, 30f);
            Loot.Drop(e.pos + Vector2.left * 0.6f, Loot.Scrap, 10f);
        }
        else if (r < 0.06f) Loot.Drop(e.pos, Loot.Scrap, 1f);
        else if (r < 0.075f) Loot.Drop(e.pos, Loot.Heal, 15f);
        else if (r < 0.079f) Loot.Drop(e.pos, Loot.Magnet, 0f);

        e.t.gameObject.SetActive(false);
        if (I != null) I.pool[e.type].Push(e);
    }

    // =====================================================================
    //  Lưới tìm quái
    // =====================================================================
    static long Key(int x, int y) { return ((long)x << 32) ^ (uint)y; }

    static void RebuildGrid()
    {
        for (int i = 0; i < usedCells.Count; i++) usedCells[i].Clear();
        usedCells.Clear();
        for (int i = 0; i < Alive.Count; i++)
        {
            var e = Alive[i];
            long k = Key(Mathf.FloorToInt(e.pos.x / Cell), Mathf.FloorToInt(e.pos.y / Cell));
            List<Enemy> list;
            if (!grid.TryGetValue(k, out list)) { list = new List<Enemy>(8); grid[k] = list; }
            if (list.Count == 0) usedCells.Add(list);
            list.Add(e);
        }
    }

    // Các quái có thể nằm trong vòng tròn (p, r) - tự lọc khoảng cách nếu cần chính xác
    public static void Query(Vector2 p, float r, List<Enemy> results)
    {
        results.Clear();
        int x0 = Mathf.FloorToInt((p.x - r - 1f) / Cell), x1 = Mathf.FloorToInt((p.x + r + 1f) / Cell);
        int y0 = Mathf.FloorToInt((p.y - r - 1f) / Cell), y1 = Mathf.FloorToInt((p.y + r + 1f) / Cell);
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                List<Enemy> list;
                if (!grid.TryGetValue(Key(x, y), out list)) continue;
                for (int i = 0; i < list.Count; i++) if (list[i].alive) results.Add(list[i]);
            }
    }

    public static Enemy Nearest(Vector2 p, float range)
    {
        Enemy best = null; float bd = range * range;
        for (int i = 0; i < Alive.Count; i++)
        {
            float d = (Alive[i].pos - p).sqrMagnitude;
            if (d < bd) { bd = d; best = Alive[i]; }
        }
        return best;
    }

    public static Enemy RandomInRange(Vector2 p, float range)
    {
        int n = Alive.Count;
        if (n == 0) return null;
        int start = Random.Range(0, n);
        for (int i = 0; i < n; i++)
        {
            var e = Alive[(start + i) % n];
            if ((e.pos - p).sqrMagnitude < range * range) return e;
        }
        return null;
    }
}

// =====================================================================
//  LOOT - năng lượng, phế liệu, pin, nam châm
// =====================================================================
public class Loot : MonoBehaviour
{
    public const int Energy = 0, Scrap = 1, Heal = 2, Magnet = 3, Chest = 4;
    public static float MagnetMul = 1f;    // vũ khí tiến hoá có thể tăng tầm hút

    class Item { public Transform t; public SpriteRenderer sr; public Vector2 pos; public int kind; public float value, speed; public bool flying; }

    static Loot I;
    readonly List<Item> items = new List<Item>();
    readonly Stack<Item>[] pool = { new Stack<Item>(), new Stack<Item>(), new Stack<Item>(), new Stack<Item>(), new Stack<Item>() };
    Transform container;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg() { Boot.Register(21, () => Boot.New("Loot").AddComponent<Loot>()); }

    void Awake() { I = this; MagnetMul = 1f; container = Boot.New("Pickups").transform; }
    void OnDestroy() { if (I == this) I = null; }

    // Hút toàn bộ vật phẩm trên bản đồ về robot (nam châm)
    public static void CollectAll()
    {
        if (I == null) return;
        foreach (var it in I.items) it.flying = true;
    }

    public static void Drop(Vector2 pos, int kind, float value)
    {
        if (I == null) return;
        // quá nhiều viên năng lượng -> dồn vào viên gần đó cho đỡ nặng máy
        if (kind == Energy && I.items.Count > 350)
        {
            foreach (var it in I.items)
                if (it.kind == Energy && !it.flying && (it.pos - pos).sqrMagnitude < 9f) { it.value += value; return; }
        }
        var item = I.pool[kind].Count > 0 ? I.pool[kind].Pop() : I.Build(kind);
        item.pos = pos + Random.insideUnitCircle * 0.25f;
        item.value = value;
        item.flying = false;
        item.speed = 0f;
        item.t.position = item.pos;
        if (kind == Energy)
        {
            // viên to = màu khác
            Color c = value >= 20 ? new Color(1f, 0.8f, 0.3f) : value >= 4 ? new Color(0.45f, 1f, 0.55f) : new Color(0.4f, 0.9f, 1f);
            item.sr.color = c;
            item.t.localScale = Vector3.one * (value >= 20 ? 1.6f : value >= 4 ? 1.25f : 1f);
        }
        item.t.gameObject.SetActive(true);
        I.items.Add(item);
    }

    Item Build(int kind)
    {
        var it = new Item { kind = kind };
        it.t = Boot.New(kind == Energy ? "Energy" : kind == Scrap ? "Scrap" : kind == Heal ? "Battery" : kind == Chest ? "Chest" : "Magnet", container).transform;
        switch (kind)
        {
            case Energy:
                Art.Put(it.t, "Glow", Art.Glow, new Color(0.4f, 0.9f, 1f, 0.35f), Vector2.zero, Vector2.one * 0.9f, 4);
                it.sr = Art.Put(it.t, "Gem", Art.Diamond, Color.white, Vector2.zero, new Vector2(0.28f, 0.4f), 5);
                break;
            case Scrap:
                it.sr = Art.Put(it.t, "Bolt", Art.Square, new Color(0.95f, 0.75f, 0.3f), Vector2.zero, Vector2.one * 0.3f, 5, 45f);
                Art.Put(it.t, "Hole", Art.Circle, new Color(0.3f, 0.2f, 0.1f), Vector2.zero, Vector2.one * 0.12f, 6);
                break;
            case Heal:
                Art.Put(it.t, "Glow", Art.Glow, new Color(0.4f, 1f, 0.5f, 0.35f), Vector2.zero, Vector2.one * 1.1f, 4);
                it.sr = Art.Put(it.t, "Cell", Art.Square, new Color(0.3f, 0.85f, 0.45f), Vector2.zero, new Vector2(0.32f, 0.5f), 5);
                Art.Put(it.t, "Cap", Art.Square, new Color(0.85f, 0.9f, 0.9f), new Vector2(0f, 0.29f), new Vector2(0.16f, 0.08f), 5);
                Art.Put(it.t, "Plus H", Art.Square, Color.white, Vector2.zero, new Vector2(0.2f, 0.06f), 6);
                Art.Put(it.t, "Plus V", Art.Square, Color.white, Vector2.zero, new Vector2(0.06f, 0.2f), 6);
                break;
            case Chest:
                // rương vàng: mở ra được chọn thêm 1 thẻ nâng cấp
                Art.Put(it.t, "Glow", Art.Glow, new Color(1f, 0.82f, 0.35f, 0.6f), Vector2.zero, Vector2.one * 2.2f, 4);
                Art.Put(it.t, "Ring", Art.ThinRing, new Color(1f, 0.85f, 0.4f, 0.8f), Vector2.zero, Vector2.one * 1.2f, 4);
                it.sr = Art.Put(it.t, "Box", Art.Square, new Color(0.55f, 0.3f, 0.6f), new Vector2(0f, -0.05f), new Vector2(0.62f, 0.44f), 5);
                Art.Put(it.t, "Lid", Art.Square, new Color(0.7f, 0.42f, 0.78f), new Vector2(0f, 0.2f), new Vector2(0.66f, 0.16f), 6);
                Art.Put(it.t, "Band", Art.Square, new Color(1f, 0.82f, 0.35f), new Vector2(0f, 0.05f), new Vector2(0.12f, 0.6f), 7);
                Art.Put(it.t, "Lock", Art.Diamond, new Color(1f, 0.92f, 0.6f), new Vector2(0f, 0.05f), Vector2.one * 0.16f, 8);
                break;
            default:
                Art.Put(it.t, "Glow", Art.Glow, new Color(1f, 0.4f, 0.4f, 0.35f), Vector2.zero, Vector2.one * 1.1f, 4);
                it.sr = Art.Put(it.t, "U", Art.Ring, new Color(0.95f, 0.3f, 0.3f), Vector2.zero, Vector2.one * 0.5f, 5);
                Art.Put(it.t, "Cut", Art.Square, new Color(0.1f, 0.1f, 0.12f), new Vector2(0f, -0.14f), new Vector2(0.24f, 0.24f), 6);
                break;
        }
        return it;
    }

    void Update()
    {
        if (!Run.Active || Player.Instance == null) return;
        float dt = Time.deltaTime;
        var pl = Player.Instance;
        Vector2 pp = pl.transform.position;
        float magnet = pl.S.magnet * MagnetMul + 0.8f;   // +0.8: đỡ phải chạy lòng vòng nhặt năng lượng
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var it = items[i];
            float d = Vector2.Distance(it.pos, pp);
            if (!it.flying && d < magnet) it.flying = true;
            if (it.flying)
            {
                it.speed += 32f * dt;
                it.pos = Vector2.MoveTowards(it.pos, pp, (4f + it.speed) * dt);
                it.t.position = it.pos;
                if (d < 0.45f) { Collect(it); items.RemoveAt(i); }
            }
        }
    }

    void Collect(Item it)
    {
        var pl = Player.Instance;
        switch (it.kind)
        {
            case Energy: Run.AddEnergy(it.value * pl.S.energyGain); Sfx.Play(Snd.Pickup); break;
            case Scrap: Run.Scrap += Mathf.RoundToInt(it.value); Sfx.Play(Snd.Pickup, 1.4f); break;
            case Heal: pl.Heal(it.value); Sfx.Play(Snd.Heal); Fx.Burst(pl.transform.position, new Color(0.4f, 1f, 0.5f), 1.6f); break;
            case Magnet: foreach (var o in items) o.flying = true; Sfx.Play(Snd.Heal); break;
            case Chest:
                Fx.Label((Vector2)pl.transform.position + new Vector2(0f, 1.2f), Loc.T("RƯƠNG TIẾP TẾ!", "SUPPLY CHEST!"), new Color(1f, 0.85f, 0.4f), 1.2f);
                Fx.Ring(pl.transform.position, 0.3f, 2.5f, new Color(1f, 0.85f, 0.4f, 0.9f), 0.4f);
                Sfx.Play(Snd.Evolve);
                Run.GrantBonusPick();
                break;
        }
        it.t.gameObject.SetActive(false);
        pool[it.kind].Push(it);
    }
}

// =====================================================================
//  FX - hiệu ứng ngắn: vòng nổ, vụ nổ, tia sét, số sát thương
// =====================================================================
public class Fx : MonoBehaviour
{
    class Item
    {
        public SpriteRenderer sr; public TextMesh text;
        public float life, max; public Vector3 s0, s1; public Color c; public Vector2 vel; public float drag;
    }

    static Fx I;
    readonly List<Item> live = new List<Item>();
    readonly Stack<Item> pool = new Stack<Item>();
    readonly Stack<Item> textPool = new Stack<Item>();
    Transform container;
    Font font;

    // UI nghe sự kiện này để chớp màn hình (tiến hoá, pháo kích...)
    public static event System.Action<Color, float> Flash;
    public static void ScreenFlash(Color c, float strength) { if (Flash != null) Flash(c, strength); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg() { Boot.Register(22, () => Boot.New("Fx").AddComponent<Fx>()); }

    void Awake()
    {
        I = this;
        container = Boot.New("Effects").transform;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
    void OnDestroy() { if (I == this) I = null; }

    Item Get(Sprite s, int order)
    {
        Item it = pool.Count > 0 ? pool.Pop() : new Item { sr = Art.Make("Fx", Art.Ring, Color.white, 1f, 30, container) };
        it.sr.sprite = s;
        it.sr.sortingOrder = order;
        it.sr.transform.rotation = Quaternion.identity;
        it.sr.gameObject.SetActive(true);
        it.vel = Vector2.zero;
        it.drag = 0f;
        live.Add(it);
        return it;
    }

    // Vòng tròn loé ra (quái chết, nhặt pin...)
    public static void Burst(Vector2 p, Color c, float size)
    {
        if (I == null) return;
        var it = I.Get(Art.Ring, 30);
        it.sr.transform.position = p;
        it.s0 = Vector3.one * size * 0.3f; it.s1 = Vector3.one * size;
        it.c = c; it.life = it.max = 0.28f;
    }

    // Tia lửa văng ra (trúng đòn, quái chết)
    public static void Sparks(Vector2 p, Color c, int n)
    {
        if (I == null) return;
        for (int i = 0; i < n; i++)
        {
            var it = I.Get(Art.Square, 34);
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            it.sr.transform.position = p;
            it.sr.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            it.vel = dir * Random.Range(3f, 7.5f);
            it.drag = 7f;
            it.s0 = new Vector3(0.22f, 0.07f, 1f); it.s1 = new Vector3(0.05f, 0.03f, 1f);
            it.c = Color.Lerp(c, Color.white, 0.4f);
            it.life = it.max = Random.Range(0.18f, 0.35f);
        }
    }

    // Vòng sóng lan ra (sóng xung kích)
    public static void Ring(Vector2 p, float r0, float r1, Color c, float life)
    {
        if (I == null) return;
        var it = I.Get(Art.Ring, 29);
        it.sr.transform.position = p;
        it.s0 = Vector3.one * r0 * 2f; it.s1 = Vector3.one * r1 * 2f;
        it.c = c; it.life = it.max = life;
        var g = I.Get(Art.Glow, 28);
        g.sr.transform.position = p;
        g.s0 = Vector3.one * r0 * 2.2f; g.s1 = Vector3.one * r1 * 2.4f;
        g.c = new Color(c.r, c.g, c.b, c.a * 0.35f); g.life = g.max = life;
    }

    // Cột sáng từ trên trời giáng xuống (pháo kích quỹ đạo)
    public static void Column(Vector2 p, float width, Color c, float life)
    {
        if (I == null) return;
        Vector2 mid = p + new Vector2(0f, 7f);
        var glow = I.Get(Art.Glow, 35);
        glow.sr.transform.position = mid;
        glow.s0 = new Vector3(width * 3.2f, 16f, 1f); glow.s1 = new Vector3(width * 1.2f, 16f, 1f);
        glow.c = new Color(c.r, c.g, c.b, 0.8f); glow.life = glow.max = life;
        var core = I.Get(Art.Square, 36);
        core.sr.transform.position = mid;
        core.s0 = new Vector3(width, 14f, 1f); core.s1 = new Vector3(width * 0.1f, 14f, 1f);
        core.c = Color.Lerp(c, Color.white, 0.7f); core.life = core.max = life;
    }

    // Vụ nổ (tên lửa)
    public static void Boom(Vector2 p, float radius)
    {
        if (I == null) return;
        var a = I.Get(Art.Glow, 31);
        a.sr.transform.position = p;
        a.s0 = Vector3.one * radius * 1.2f; a.s1 = Vector3.one * radius * 2.6f;
        a.c = new Color(1f, 0.6f, 0.2f, 0.9f); a.life = a.max = 0.3f;
        var b = I.Get(Art.Ring, 32);
        b.sr.transform.position = p;
        b.s0 = Vector3.one * radius * 0.5f; b.s1 = Vector3.one * radius * 2.1f;
        b.c = new Color(1f, 0.85f, 0.5f); b.life = b.max = 0.25f;
    }

    // Một đoạn tia sét giữa 2 điểm (gấp khúc nhẹ)
    public static void Bolt(Vector2 a, Vector2 b, Color c)
    {
        if (I == null) return;
        Vector2 mid = (a + b) * 0.5f + Random.insideUnitCircle * 0.35f;
        Segment(a, mid, c);
        Segment(mid, b, c);
    }

    static void Segment(Vector2 a, Vector2 b, Color c)
    {
        var it = I.Get(Art.Square, 33);
        Vector2 d = b - a;
        it.sr.transform.position = (a + b) * 0.5f;
        it.sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        it.s0 = new Vector3(d.magnitude, 0.14f, 1f); it.s1 = new Vector3(d.magnitude, 0.02f, 1f);
        it.c = c; it.life = it.max = 0.16f;
    }

    // Chữ thông báo bay lên trên đầu (nhặt thùng tiếp tế...)
    public static void Label(Vector2 p, string text, Color c, float size = 1f)
    {
        if (I == null) return;
        Item it = I.textPool.Count > 0 ? I.textPool.Pop() : I.NewText();
        it.text.gameObject.SetActive(true);
        it.text.text = text;
        it.text.transform.position = p;
        it.vel = new Vector2(0f, 1.1f);
        it.s0 = it.s1 = Vector3.one * 0.075f * size;
        it.c = c;
        it.life = it.max = 1.4f;
        I.live.Add(it);
    }

    // Số sát thương bay lên
    public static void Number(Vector2 p, float dmg, bool crit = false)
    {
        if (I == null || !Settings.DamageNumbers) return;
        Item it = I.textPool.Count > 0 ? I.textPool.Pop() : I.NewText();
        it.text.gameObject.SetActive(true);
        it.text.text = Mathf.RoundToInt(dmg).ToString();
        it.text.transform.position = p + Random.insideUnitCircle * 0.2f;
        it.vel = new Vector2(0f, 1.6f);
        it.s0 = it.s1 = Vector3.one * 0.06f;
        it.c = crit ? new Color(1f, 0.35f, 0.3f) : dmg >= 30f ? new Color(1f, 0.75f, 0.3f) : Color.white;
        if (crit) { it.text.text += "!"; it.s0 = it.s1 = Vector3.one * 0.085f; }
        it.life = it.max = 0.5f;
        I.live.Add(it);
    }

    Item NewText()
    {
        var go = Boot.New("Dmg", container);
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontSize = 48;
        tm.characterSize = 1f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = 40;
        return new Item { text = tm };
    }

    void Update()
    {
        float dt = (Run.Frozen || Run.Paused) ? 0f : Time.deltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var it = live[i];
            it.life -= dt;
            float k = 1f - Mathf.Clamp01(it.life / it.max);
            if (it.text != null)
            {
                it.text.transform.position += (Vector3)(it.vel * dt);
                it.text.transform.localScale = it.s0 * (1f + 0.3f * Mathf.Sin(k * Mathf.PI));
                Color c = it.c; c.a = 1f - k * k;
                it.text.color = c;
                if (it.life <= 0f) { it.text.gameObject.SetActive(false); textPool.Push(it); live.RemoveAt(i); }
                continue;
            }
            if (it.vel != Vector2.zero)
            {
                it.sr.transform.position += (Vector3)(it.vel * dt);
                it.vel *= Mathf.Exp(-it.drag * dt);
            }
            it.sr.transform.localScale = Vector3.Lerp(it.s0, it.s1, 1f - (1f - k) * (1f - k));
            Color sc = it.c; sc.a *= 1f - k;
            it.sr.color = sc;
            if (it.life <= 0f) { it.sr.gameObject.SetActive(false); pool.Push(it); live.RemoveAt(i); }
        }
    }
}
