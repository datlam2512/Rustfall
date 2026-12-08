using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  DIRECTOR.CS - 'đạo diễn' trận đấu: sinh quái theo thời gian, gây sát thương, tiêu diệt.
//  Class Director được chia làm 3 file (partial class) cho dễ đọc:
//    Director.cs         - danh sách loại quái, dòng thời gian sự kiện, sinh quái, Hit/Kill, lưới tìm quái
//    Director.AI.cs      - quái di chuyển, chiêu đặc biệt (tinh anh / trùm), đạn của quái
//    Director.Visuals.cs - vẽ hình con quái bằng code
//  Muốn thêm loại quái mới: khai báo EnemyType trong Awake(), cho vào PickType() hoặc dòng thời gian,
//  vẽ hình trong BuildAlien() (Director.Visuals.cs), hành vi riêng trong Move() (Director.AI.cs).
// =====================================================================
[DefaultExecutionOrder(-50)]   // chạy trước vũ khí -> lưới tìm quái luôn mới
public partial class Director : MonoBehaviour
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
    class Shot { public Transform t; public SpriteRenderer glow, core; public Vector2 pos, vel; public float dmg, life, size; }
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
        e.xp = type.xp * (elite ? 8f : 1f) * (1f + m * 0.04f);              // rơi nhiều năng lượng hơn về cuối (nhẹ thôi)
        e.pos = pos;
        e.knock = Vector2.zero;
        e.flash = 0f;
        e.slowT = 0f;
        e.boss = false;
        e.aiT = Random.Range(0.8f, 2.2f); e.aiT2 = 0f; e.aiState = 0;
        e.skState = 0; e.skT = Random.Range(2f, 4f); e.skWave = 0;
        if (e.warn != null) e.warn.gameObject.SetActive(false);
        e.alive = true;
        e.t.position = pos;
        e.t.localScale = Vector3.one * (elite ? 1.7f : 1f);
        e.eliteMark.SetActive(elite);
        e.body.color = e.baseColor;
        e.t.gameObject.SetActive(true);
        Alive.Add(e);
        return e;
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
        Legendary.OnKill(e);                     // Lõi Huyền Thoại: phản ứng dây chuyền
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
                Upgrades.GuaranteedLegends++;           // phần thưởng hạ trùm: lần chọn thẻ sau chắc chắn có Lõi Huyền Thoại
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
