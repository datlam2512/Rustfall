using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  WEAPONS.CS - vũ khí tự động của robot.
//  Mỗi vũ khí có 5 cấp, chỉ số từng cấp nằm trong các mảng bên dưới
//  (khớp với mô tả trên thẻ nâng cấp trong Upgrades.cs).
//  Chỉ số robot (Stats) nhân thêm: damage, cooldown, area, extraProjectiles.
// =====================================================================

public abstract class Weapon
{
    public string id;
    public int level = 1;                    // 1..5
    protected float timer;
    protected int L { get { return Mathf.Clamp(level, 1, 5) - 1; } }
    protected static Stats S { get { return Player.Instance.S; } }
    protected static Vector2 PP { get { return Player.Instance.transform.position; } }
    protected static readonly List<Enemy> found = new List<Enemy>();

    public abstract void Tick(float dt, Arsenal a);
    public virtual void OnLevelChanged(Arsenal a) { }
    public virtual void Dispose() { }
}

// ---------------- Súng plasma: bắn quái gần nhất ----------------
public class Blaster : Weapon
{
    static readonly float[] Dmg = { 10f, 12f, 12f, 14.5f, 14.5f };
    static readonly float[] Cd = { 0.85f, 0.85f, 0.85f, 0.7f, 0.7f };
    static readonly int[] Count = { 1, 1, 2, 2, 3 };
    static readonly int[] Pierce = { 0, 1, 1, 1, 2 };

    public override void Tick(float dt, Arsenal a)
    {
        timer -= dt;
        if (timer > 0f) return;
        var target = Director.Nearest(PP, 10f);
        if (target == null) { timer = 0.1f; return; }
        timer = Cd[L] * S.cooldown;
        int n = Count[L] + S.extraProjectiles;
        Vector2 dir = (target.pos - PP).normalized;
        float baseAng = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        for (int i = 0; i < n; i++)
        {
            float ang = (baseAng + (i - (n - 1) * 0.5f) * 9f) * Mathf.Deg2Rad;
            a.Fire(PP, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), 15f, Dmg[L] * S.damage, Pierce[L], 0.9f, Arsenal.ShotPlasma);
        }
    }
}

// ---------------- Lưỡi cưa quỹ đạo ----------------
public class Saws : Weapon
{
    static readonly int[] Count = { 2, 3, 3, 4, 4 };
    static readonly float[] Dmg = { 8f, 8f, 10f, 10f, 13f };
    static readonly float[] Spin = { 180f, 180f, 240f, 240f, 260f };
    static readonly float[] Radius = { 1.7f, 1.7f, 1.7f, 2.1f, 2.1f };

    readonly List<Transform> blades = new List<Transform>();
    readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
    float angle;

    public override void Tick(float dt, Arsenal a)
    {
        int n = Count[L] + S.extraProjectiles;
        if (blades.Count != n) Rebuild(a, n);
        angle += Spin[L] * dt;
        float r = Radius[L] * S.area;
        float bladeR = 0.42f * Mathf.Sqrt(S.area);
        float now = Time.time;
        for (int i = 0; i < n; i++)
        {
            float ang = (angle + i * 360f / n) * Mathf.Deg2Rad;
            Vector2 p = PP + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
            var b = blades[i];
            b.position = p;
            b.localRotation = Quaternion.Euler(0f, 0f, -angle * 3f);
            b.localScale = Vector3.one * Mathf.Sqrt(S.area);
            Director.Query(p, bladeR, found);
            foreach (var e in found)
            {
                if ((e.pos - p).sqrMagnitude > (bladeR + e.radius) * (bladeR + e.radius)) continue;
                float t;
                if (lastHit.TryGetValue(e, out t) && now - t < 0.45f) continue;
                lastHit[e] = now;
                Director.Hit(e, Dmg[L] * S.damage, (e.pos - PP).normalized, 5f);
            }
        }
        if (lastHit.Count > 400) lastHit.Clear();
    }

    void Rebuild(Arsenal a, int n)
    {
        Dispose();
        for (int i = 0; i < n; i++)
        {
            var t = Boot.New("Saw", a.transform).transform;
            Art.Put(t, "Glow", Art.Glow, new Color(1f, 0.75f, 0.3f, 0.35f), Vector2.zero, Vector2.one * 1.2f, 18);
            for (int k = 0; k < 4; k++)
                Art.Put(t, "Tooth", Art.Triangle, new Color(0.85f, 0.88f, 0.92f), new Vector2(Mathf.Cos(k * Mathf.PI / 2f), Mathf.Sin(k * Mathf.PI / 2f)) * 0.3f,
                        Vector2.one * 0.3f, 19, k * 90f - 90f);
            Art.Put(t, "Disc", Art.Circle, new Color(0.7f, 0.74f, 0.8f), Vector2.zero, Vector2.one * 0.5f, 20);
            Art.Put(t, "Hub", Art.Circle, new Color(1f, 0.6f, 0.2f), Vector2.zero, Vector2.one * 0.16f, 21);
            blades.Add(t);
        }
    }

    public override void Dispose()
    {
        foreach (var b in blades) if (b != null) Object.Destroy(b.gameObject);
        blades.Clear();
    }
}

// ---------------- Trường điện từ quanh robot ----------------
public class Field : Weapon
{
    static readonly float[] Radius = { 1.8f, 2.25f, 2.25f, 2.8f, 2.8f };
    static readonly float[] Dmg = { 4f, 4f, 5.6f, 5.6f, 8.4f };      // mỗi nhịp 0.5 giây

    Transform vis;
    SpriteRenderer glow, ring;

    public override void Tick(float dt, Arsenal a)
    {
        float r = Radius[L] * S.area;
        if (vis == null)
        {
            vis = Boot.New("Shock Field", a.transform).transform;
            glow = Art.Put(vis, "Glow", Art.Glow, new Color(0.45f, 0.75f, 1f, 0.25f), Vector2.zero, Vector2.one * 2f, 2);
            ring = Art.Put(vis, "Ring", Art.ThinRing, new Color(0.5f, 0.85f, 1f, 0.6f), Vector2.zero, Vector2.one * 2f, 3);
        }
        vis.position = PP;
        float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.03f;
        vis.localScale = Vector3.one * r * pulse;
        ring.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 40f);

        timer -= dt;
        if (timer > 0f) return;
        timer = 0.5f;
        Director.Query(PP, r, found);
        foreach (var e in found)
        {
            if ((e.pos - PP).sqrMagnitude > (r + e.radius) * (r + e.radius)) continue;
            Director.Hit(e, Dmg[L] * S.damage, (e.pos - PP).normalized, 1.5f);
            if (level >= 5) Director.Slow(e, 0.6f);
        }
        glow.color = new Color(0.55f, 0.85f, 1f, 0.4f);
    }

    public override void Dispose() { if (vis != null) Object.Destroy(vis.gameObject); }
}

// ---------------- Tên lửa truy đuổi ----------------
public class Missiles : Weapon
{
    static readonly float[] Dmg = { 24f, 30f, 30f, 30f, 30f };
    static readonly int[] Count = { 1, 1, 2, 2, 3 };
    static readonly float[] Blast = { 1.5f, 1.5f, 1.5f, 1.95f, 1.95f };
    static readonly float[] Cd = { 2.4f, 2.4f, 2.4f, 2.4f, 1.8f };

    public override void Tick(float dt, Arsenal a)
    {
        timer -= dt;
        if (timer > 0f) return;
        if (Director.Nearest(PP, 13f) == null) { timer = 0.2f; return; }
        timer = Cd[L] * S.cooldown;
        int n = Count[L] + S.extraProjectiles;
        for (int i = 0; i < n; i++)
        {
            var target = Director.RandomInRange(PP, 13f);
            float ang = Random.Range(0f, Mathf.PI * 2f);
            var b = a.Fire(PP, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), 7f, Dmg[L] * S.damage, 0, 3f, Arsenal.ShotMissile);
            b.target = target;
            b.blast = Blast[L] * S.area;
        }
    }
}

// ---------------- Sét chuỗi ----------------
public class Lightning : Weapon
{
    static readonly int[] Chains = { 3, 4, 4, 6, 6 };
    static readonly float[] Dmg = { 14f, 14f, 18f, 18f, 18f };
    static readonly int[] Bolts = { 1, 1, 1, 1, 2 };
    static readonly HashSet<Enemy> hit = new HashSet<Enemy>();

    public override void Tick(float dt, Arsenal a)
    {
        timer -= dt;
        if (timer > 0f) return;
        if (Director.Nearest(PP, 9f) == null) { timer = 0.2f; return; }
        timer = 1.5f * S.cooldown;
        Color c = new Color(0.65f, 0.85f, 1f);
        for (int b = 0; b < Bolts[L]; b++)
        {
            hit.Clear();
            var cur = Director.RandomInRange(PP, 9f);
            Vector2 from = PP;
            int chains = Chains[L] + S.extraProjectiles;
            for (int i = 0; i < chains && cur != null; i++)
            {
                Fx.Bolt(from, cur.pos, c);
                hit.Add(cur);
                from = cur.pos;
                Director.Hit(cur, Dmg[L] * S.damage, Vector2.zero, 0f);
                cur = NextTarget(from, 3.5f * S.area);
            }
        }
    }

    static Enemy NextTarget(Vector2 p, float range)
    {
        Director.Query(p, range, found);
        Enemy best = null; float bd = range * range;
        foreach (var e in found)
        {
            if (hit.Contains(e)) continue;
            float d = (e.pos - p).sqrMagnitude;
            if (d < bd) { bd = d; best = e; }
        }
        return best;
    }
}

// =====================================================================
//  ARSENAL - giữ các vũ khí đang có + quản lý đạn bay
// =====================================================================
public class Bullet
{
    public Transform t;
    public SpriteRenderer sr;
    public int look;
    public Vector2 pos, vel;
    public float dmg, life, radius, blast;
    public int pierce;
    public Enemy target;
    public readonly HashSet<Enemy> hits = new HashSet<Enemy>();
}

public class Arsenal : MonoBehaviour
{
    public const int ShotPlasma = 0, ShotMissile = 1;

    public static Arsenal I;
    public readonly List<Weapon> weapons = new List<Weapon>();
    readonly List<Bullet> bullets = new List<Bullet>();
    readonly Stack<Bullet>[] pool = { new Stack<Bullet>(), new Stack<Bullet>() };
    static readonly List<Enemy> found = new List<Enemy>();
    static readonly List<Enemy> blastFound = new List<Enemy>();   // riêng cho vụ nổ (tránh sửa list đang duyệt)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg()
    {
        Boot.Register(30, () =>
        {
            Boot.New("Arsenal").AddComponent<Arsenal>();
            Upgrades.ResetRun();
            Upgrades.Grant(Run.StartWeapon);     // vũ khí khởi đầu
        });
    }

    void Awake() { I = this; }
    void OnDestroy()
    {
        foreach (var w in weapons) w.Dispose();
        if (I == this) I = null;
    }

    public static Weapon Create(string id)
    {
        switch (id)
        {
            case "blaster": return new Blaster { id = id };
            case "saws": return new Saws { id = id };
            case "field": return new Field { id = id };
            case "missiles": return new Missiles { id = id };
            case "lightning": return new Lightning { id = id };
        }
        return null;
    }

    public void SetLevel(string id, int level)
    {
        var w = weapons.Find(x => x.id == id);
        if (w == null) { w = Create(id); if (w == null) return; weapons.Add(w); }
        w.level = level;
        w.OnLevelChanged(this);
    }

    void Update()
    {
        if (!Run.Active || Player.Instance == null) return;
        float dt = Time.deltaTime;
        for (int i = 0; i < weapons.Count; i++) weapons[i].Tick(dt, this);
        UpdateBullets(dt);
    }

    public Bullet Fire(Vector2 from, Vector2 dir, float speed, float dmg, int pierce, float life, int look)
    {
        var b = pool[look].Count > 0 ? pool[look].Pop() : Build(look);
        b.pos = from; b.vel = dir.normalized * speed;
        b.dmg = dmg; b.pierce = pierce; b.life = life;
        b.radius = look == ShotPlasma ? 0.16f : 0.25f;
        b.target = null; b.blast = 0f;
        b.hits.Clear();
        b.t.position = from;
        b.t.gameObject.SetActive(true);
        bullets.Add(b);
        return b;
    }

    Bullet Build(int look)
    {
        var b = new Bullet { look = look };
        b.t = Boot.New(look == ShotPlasma ? "Plasma" : "Missile", transform).transform;
        if (look == ShotPlasma)
        {
            Art.Put(b.t, "Glow", Art.Glow, new Color(0.4f, 0.9f, 1f, 0.5f), Vector2.zero, new Vector2(0.9f, 0.5f), 24);
            b.sr = Art.Put(b.t, "Core", Art.Diamond, new Color(0.75f, 0.97f, 1f), Vector2.zero, new Vector2(0.5f, 0.16f), 25);
        }
        else
        {
            Art.Put(b.t, "Flame", Art.Glow, new Color(1f, 0.55f, 0.15f, 0.8f), new Vector2(-0.25f, 0f), new Vector2(0.5f, 0.3f), 24);
            b.sr = Art.Put(b.t, "Body", Art.Square, new Color(0.85f, 0.86f, 0.9f), Vector2.zero, new Vector2(0.36f, 0.13f), 25);
            Art.Put(b.t, "Tip", Art.Triangle, new Color(1f, 0.4f, 0.3f), new Vector2(0.22f, 0f), new Vector2(0.14f, 0.13f), 25, -90f);
        }
        return b;
    }

    void UpdateBullets(float dt)
    {
        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            var b = bullets[i];
            bool dead = false;

            if (b.look == ShotMissile)
            {
                // bẻ lái về mục tiêu, tăng tốc dần
                if (b.target == null || !b.target.alive) b.target = Director.Nearest(b.pos, 8f);
                if (b.target != null)
                {
                    Vector2 want = (b.target.pos - b.pos).normalized * b.vel.magnitude;
                    b.vel = Vector3.RotateTowards(b.vel, want, 7f * dt, 0f);
                }
                b.vel = b.vel.normalized * Mathf.Min(b.vel.magnitude + 14f * dt, 13f);
            }

            b.pos += b.vel * dt;
            b.life -= dt;
            b.t.position = b.pos;
            b.t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.vel.y, b.vel.x) * Mathf.Rad2Deg);

            if (b.look == ShotPlasma && !World.IsFree(b.pos, 0.05f)) dead = true;   // đạn chạm đá thì tắt

            Director.Query(b.pos, b.radius + 1f, found);
            foreach (var e in found)
            {
                if (dead) break;
                if (b.hits.Contains(e)) continue;
                float rr = b.radius + e.radius;
                if ((e.pos - b.pos).sqrMagnitude > rr * rr) continue;
                if (b.look == ShotMissile) { Explode(b); dead = true; break; }
                b.hits.Add(e);
                Director.Hit(e, b.dmg, b.vel.normalized, 3.5f);
                if (--b.pierce < 0) dead = true;
            }

            if (b.life <= 0f)
            {
                if (b.look == ShotMissile && !dead) Explode(b);
                dead = true;
            }
            if (dead)
            {
                b.t.gameObject.SetActive(false);
                pool[b.look].Push(b);
                bullets.RemoveAt(i);
            }
        }
    }

    void Explode(Bullet b)
    {
        Fx.Boom(b.pos, b.blast);
        Director.Query(b.pos, b.blast, blastFound);
        foreach (var e in blastFound)
        {
            float rr = b.blast + e.radius;
            if ((e.pos - b.pos).sqrMagnitude > rr * rr) continue;
            Director.Hit(e, b.dmg, (e.pos - b.pos).normalized, 6f);
        }
    }
}
