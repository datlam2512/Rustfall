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
    public int look;            // 0 = bò sát, 1 = chạy nhanh, 2 = to xác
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
    public Vector2 pos, knock;
    public float hp, maxHp, flash, radius, damage, xp, slowT;
    public bool alive, elite;
}

[DefaultExecutionOrder(-50)]   // chạy trước vũ khí -> lưới tìm quái luôn mới
public class Director : MonoBehaviour
{
    public static Director I;
    public static readonly List<Enemy> Alive = new List<Enemy>();

    public const int MaxAlive = 230;
    public static EnemyType Crawler, Runner, Brute;

    readonly Dictionary<EnemyType, Stack<Enemy>> pool = new Dictionary<EnemyType, Stack<Enemy>>();
    Transform container;
    float spawnAcc, swarmTimer = 55f, eliteTimer = 120f;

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

        Crawler = new EnemyType { id = "crawler", hp = 10, speed = 1.9f, damage = 5, radius = 0.42f, xp = 1, color = new Color(0.62f, 0.32f, 0.86f), look = 0 };
        Runner = new EnemyType { id = "runner", hp = 7, speed = 3.3f, damage = 4, radius = 0.36f, xp = 1, color = new Color(0.95f, 0.36f, 0.30f), look = 1 };
        Brute = new EnemyType { id = "brute", hp = 60, speed = 1.3f, damage = 12, radius = 0.75f, xp = 5, color = new Color(0.36f, 0.58f, 0.30f), look = 2 };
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
    }

    // =====================================================================
    //  Sinh quái - khó dần theo thời gian
    // =====================================================================
    void Spawn(float dt)
    {
        float min = Run.Clock / 60f;
        // ---- Cân bằng: số quái mỗi giây tăng nhanh 5 phút đầu, sau đó chậm lại ----
        float rate = Mathf.Min(0.7f + min * 0.7f + Mathf.Max(0f, min - 5f) * 0.3f, 8.5f);
        if (Alive.Count < MaxAlive)
        {
            spawnAcc += rate * dt;
            while (spawnAcc >= 1f) { spawnAcc -= 1f; SpawnOne(PickType(min), false); }
        }

        swarmTimer -= dt;                                          // đợt bầy đàn vây quanh
        if (swarmTimer <= 0f)
        {
            swarmTimer = 60f;
            int n = Mathf.Min(12 + (int)(min * 3f), 36);
            Vector2 c = Player.Instance.transform.position;
            for (int i = 0; i < n && Alive.Count < MaxAlive; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 13f;
                if (World.IsFree(p, 0.5f)) Create(Crawler, p, false);
            }
        }

        eliteTimer -= dt;                                          // quái tinh anh
        if (eliteTimer <= 0f)
        {
            eliteTimer = min >= 5f ? 75f : 105f;               // sau phút 5 tinh anh dày hơn
            SpawnOne(Brute, true);
        }
    }

    EnemyType PickType(float min)
    {
        // phút 0-1: bò sát | 1-2.5: + chạy nhanh | 2.5+: + to xác, tỉ lệ to xác tăng dần
        float wc = Mathf.Max(0.45f, 1f - min * 0.06f);
        float wr = min >= 1f ? Mathf.Min(0.35f + min * 0.05f, 0.7f) : 0f;
        float wb = min >= 2.5f ? Mathf.Min(0.12f + (min - 2.5f) * 0.04f, 0.45f) : 0f;
        float r = Random.value * (wc + wr + wb);
        if (r < wc) return Crawler;
        if (r < wc + wr) return Runner;
        return Brute;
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
        float scale = 1f + m * 0.3f + m * m * 0.015f;               // máu tăng theo thời gian (10 phút ~ x5.5)
        e.elite = elite;
        e.maxHp = e.hp = type.hp * scale * (elite ? 14f : 1f);
        e.damage = type.damage * (elite ? 1.6f : 1f) * (1f + m * 0.06f);   // đánh đau dần
        e.radius = type.radius * (elite ? 1.7f : 1f);
        e.xp = type.xp * (elite ? 8f : 1f) * (1f + m * 0.08f);              // rơi nhiều năng lượng hơn về cuối
        e.pos = pos;
        e.knock = Vector2.zero;
        e.flash = 0f;
        e.slowT = 0f;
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

        // Có bộ phận quái trong Skin -> lắp ráp quái từ ảnh
        var skin = UiKit.Skin;
        var look = skin != null ? skin.LookFor(type.id) : null;
        if (look != null && look.body != null)
        {
            BuildMonster(e, look, type);
            return e;
        }

        switch (type.look)
        {
            case 0: // bò sát tím: thân tròn, chân, 2 mắt
                for (int i = -1; i <= 1; i++)
                    Art.Put(v, "Leg", Art.Circle, dark, new Vector2(i * 0.26f, -0.3f), Vector2.one * 0.22f, 7);
                e.body = Art.Put(v, "Body", Art.Circle, c, Vector2.zero, new Vector2(0.9f, 0.78f), 8);
                Art.Put(v, "Belly", Art.Circle, dark, new Vector2(0f, -0.12f), new Vector2(0.55f, 0.35f), 8);
                Eye(v, new Vector2(-0.16f, 0.12f), 0.22f);
                Eye(v, new Vector2(0.16f, 0.12f), 0.22f);
                break;
            case 1: // chạy nhanh đỏ: thân thoi, sừng, 1 mắt vàng
                Art.Put(v, "Horn L", Art.Triangle, dark, new Vector2(-0.18f, 0.36f), new Vector2(0.2f, 0.28f), 7, 20f);
                Art.Put(v, "Horn R", Art.Triangle, dark, new Vector2(0.18f, 0.36f), new Vector2(0.2f, 0.28f), 7, -20f);
                e.body = Art.Put(v, "Body", Art.Diamond, c, Vector2.zero, new Vector2(0.75f, 0.9f), 8);
                Art.Put(v, "Eye", Art.Circle, new Color(1f, 0.9f, 0.3f), new Vector2(0f, 0.08f), Vector2.one * 0.24f, 9);
                Art.Put(v, "Pupil", Art.Circle, Color.black, new Vector2(0.03f, 0.08f), new Vector2(0.08f, 0.16f), 10);
                break;
            default: // to xác xanh: gai quanh thân, mắt đỏ, miệng
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f + 30f;
                    Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                    Art.Put(v, "Spike", Art.Triangle, dark, d * 0.68f, Vector2.one * 0.36f, 7, a - 90f);
                }
                e.body = Art.Put(v, "Body", Art.Circle, c, Vector2.zero, Vector2.one * 1.45f, 8);
                Art.Put(v, "Plate", Art.Circle, dark, new Vector2(0f, 0.2f), new Vector2(0.9f, 0.5f), 8);
                Art.Put(v, "Eye L", Art.Circle, new Color(1f, 0.25f, 0.2f), new Vector2(-0.22f, 0.22f), Vector2.one * 0.17f, 9);
                Art.Put(v, "Eye R", Art.Circle, new Color(1f, 0.25f, 0.2f), new Vector2(0.22f, 0.22f), Vector2.one * 0.17f, 9);
                Art.Put(v, "Mouth", Art.Square, new Color(0.1f, 0.05f, 0.05f), new Vector2(0f, -0.22f), new Vector2(0.5f, 0.1f), 9);
                break;
        }
        e.baseColor = c;
        return e;
    }

    // Lắp quái: thân ở giữa, chân dưới, tay hai bên, mắt + miệng trên thân, sừng trên đầu
    static void BuildMonster(Enemy e, RustfallSkin.MonsterLook look, EnemyType type)
    {
        var v = e.visual;
        float target = type.radius * 2.3f * look.size;                 // chiều cao thân (đơn vị bản đồ)
        Vector2 bs = look.body.bounds.size;
        float k = target / Mathf.Max(bs.x, bs.y);                      // hệ số chung cho mọi bộ phận
        float w = bs.x * k, h = bs.y * k;
        System.Func<Sprite, Vector2, int, bool, SpriteRenderer> part = (s, pos, order, flip) =>
        {
            var sr = Art.Put(v, s.name, s, Color.white, pos, Vector2.one * k, order);
            sr.flipX = flip;
            return sr;
        };

        if (look.leg != null)
        {
            float lh = look.leg.bounds.size.y * k;
            part(look.leg, new Vector2(-w * 0.22f, -h * 0.38f - lh * 0.3f), 6, true);
            part(look.leg, new Vector2(w * 0.22f, -h * 0.38f - lh * 0.3f), 6, false);
        }
        if (look.arm != null)
        {
            float ah = look.arm.bounds.size.y * k;
            part(look.arm, new Vector2(-w * 0.48f, -h * 0.05f - ah * 0.15f), 7, true);
            part(look.arm, new Vector2(w * 0.48f, -h * 0.05f - ah * 0.15f), 7, false);
        }
        if (look.detail != null)
        {
            part(look.detail, new Vector2(-w * 0.26f, h * 0.48f), 7, true);
            part(look.detail, new Vector2(w * 0.26f, h * 0.48f), 7, false);
        }
        e.body = part(look.body, Vector2.zero, 8, false);
        if (look.eye != null)
        {
            int n = Mathf.Clamp(look.eyes, 1, 3);
            float eyeK = k * (n == 1 ? 1.25f : 1f);
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0f : (i - (n - 1) * 0.5f) * w * 0.32f;
                var eye = Art.Put(v, "Eye", look.eye, Color.white, new Vector2(x, h * 0.12f), Vector2.one * eyeK, 9);
                eye.flipX = i == 0 && n > 1;
            }
        }
        if (look.mouth != null) part(look.mouth, new Vector2(0f, -h * 0.17f), 9, false);
        e.baseColor = Color.white;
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
            Vector2 step = dir * e.type.speed * slow * dt;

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

            // nhìn về phía robot + nhún nhảy
            float sx = dir.x < 0f ? -1f : 1f;
            float bob = 1f + Mathf.Sin((Time.time + i * 0.37f) * 10f) * 0.05f;
            e.visual.localScale = new Vector3(sx * bob, 2f - bob, 1f);

            if (e.flash > 0f) { e.flash -= dt; e.body.color = e.monster ? new Color(1f, 0.45f, 0.45f) : Color.white; }
            else e.body.color = e.baseColor;

            if (d < e.radius + pl.Radius && pl.Hurt(e.damage) && pl.S.thorns > 0f)
            {
                // Giáp Gai Điện: phản sát thương + tia điện nhỏ
                Fx.Bolt(pp, e.pos, new Color(1f, 0.85f, 0.4f));
                Hit(e, pl.S.thorns * pl.S.damage, -dir, 6f);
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
        e.knock += knockDir * (e.elite ? knock * 0.15f : knock);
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
        if (e.elite)
        {
            Loot.Drop(e.pos + Vector2.right * 0.6f, Loot.Heal, 30f);
            Loot.Drop(e.pos + Vector2.left * 0.6f, Loot.Scrap, 10f);
            Loot.Drop(e.pos + Vector2.up * 0.6f, Loot.Magnet, 0f);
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
    public const int Energy = 0, Scrap = 1, Heal = 2, Magnet = 3;
    public static float MagnetMul = 1f;    // vũ khí tiến hoá có thể tăng tầm hút

    class Item { public Transform t; public SpriteRenderer sr; public Vector2 pos; public int kind; public float value, speed; public bool flying; }

    static Loot I;
    readonly List<Item> items = new List<Item>();
    readonly Stack<Item>[] pool = { new Stack<Item>(), new Stack<Item>(), new Stack<Item>(), new Stack<Item>() };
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
        it.t = Boot.New(kind == Energy ? "Energy" : kind == Scrap ? "Scrap" : kind == Heal ? "Battery" : "Magnet", container).transform;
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
        float magnet = pl.S.magnet * MagnetMul;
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
