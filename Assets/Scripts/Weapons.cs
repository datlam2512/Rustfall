using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  WEAPONS.CS - vũ khí tự động của robot.
//  - Cấp 1..5: chỉ số trong các mảng (khớp mô tả thẻ trong Upgrades.cs).
//  - Cấp 6 = TIẾN HOÁ (vũ khí cấp 5 + đúng nâng cấp phụ) -> hình thái mới, mạnh vượt trội.
//  Chỉ số robot (Stats) nhân thêm: damage, cooldown, area, extraProjectiles.
// =====================================================================

public abstract class Weapon
{
    public string id;
    public int level = 1;                    // 1..5, 6 = tiến hoá
    protected float timer;
    protected int L { get { return Mathf.Clamp(level, 1, 5) - 1; } }
    public bool Evolved { get { return level >= 6; } }
    protected static Stats S { get { return Player.Instance.S; } }
    protected static Vector2 PP { get { return Player.Instance.transform.position; } }
    protected static readonly List<Enemy> found = new List<Enemy>();

    public abstract void Tick(float dt, Arsenal a);
    public virtual void OnLevelChanged(Arsenal a) { }
    public virtual void Dispose() { }

    protected static Vector2 Dir(float deg) { float r = deg * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(r), Mathf.Sin(r)); }
    protected static float Ang(Vector2 v) { return Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg; }
}

// =====================================================================
//  1. SÚNG PLASMA  ->  tiến hoá: PHÁO ION (đạn tím xuyên mọi thứ, nổ lan)
// =====================================================================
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
        var target = Director.Nearest(PP, Evolved ? 12f : 10f);
        if (target == null) { timer = 0.1f; return; }
        Sfx.Play(Snd.Shoot);
        Vector2 dir = (target.pos - PP).normalized;
        float baseAng = Ang(dir);
        if (Evolved)
        {
            timer = 0.42f * S.cooldown;
            int n = 3 + S.extraProjectiles;
            for (int i = 0; i < n; i++)
            {
                var b = a.Fire(PP, Dir(baseAng + (i - (n - 1) * 0.5f) * 7f), 19f, 24f * S.damage, 999, 0.85f, Arsenal.ShotIon);
                b.splash = 1.1f * S.area;
            }
            return;
        }
        timer = Cd[L] * S.cooldown;
        int count = Count[L] + S.extraProjectiles;
        for (int i = 0; i < count; i++)
            a.Fire(PP, Dir(baseAng + (i - (count - 1) * 0.5f) * 9f), 15f, Dmg[L] * S.damage, Pierce[L], 0.9f, Arsenal.ShotPlasma);
    }
}

// =====================================================================
//  2. LƯỠI CƯA QUỸ ĐẠO  ->  tiến hoá: VÀNH ĐAI HUỶ DIỆT (8 lưỡi, co giãn như nhịp thở)
// =====================================================================
public class Saws : Weapon
{
    static readonly int[] Count = { 2, 3, 3, 4, 4 };
    static readonly float[] Dmg = { 8f, 8f, 10f, 10f, 13f };
    static readonly float[] Spin = { 180f, 180f, 240f, 240f, 260f };
    static readonly float[] Radius = { 1.7f, 1.7f, 1.7f, 2.1f, 2.1f };

    readonly List<Transform> blades = new List<Transform>();
    readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
    float angle;
    bool builtEvolved;

    public override void Tick(float dt, Arsenal a)
    {
        int n = Evolved ? 8 + S.extraProjectiles : Count[L] + S.extraProjectiles;
        if (blades.Count != n || builtEvolved != Evolved) Rebuild(a, n);
        angle += (Evolved ? 320f : Spin[L]) * dt;
        float r = Evolved ? (2.6f + Mathf.Sin(Time.time * 2.2f) * 1.1f) * S.area : Radius[L] * S.area;
        float size = Mathf.Sqrt(S.area) * (Evolved ? 1.35f : 1f);
        float bladeR = 0.42f * size;
        float dmg = (Evolved ? 18f : Dmg[L]) * S.damage;
        float cd = Evolved ? 0.3f : 0.45f;
        float now = Time.time;
        for (int i = 0; i < n; i++)
        {
            Vector2 p = PP + Dir(angle + i * 360f / n) * r;
            var b = blades[i];
            b.position = p;
            b.localRotation = Quaternion.Euler(0f, 0f, -angle * 3f);
            b.localScale = Vector3.one * size;
            Director.Query(p, bladeR, found);
            foreach (var e in found)
            {
                if ((e.pos - p).sqrMagnitude > (bladeR + e.radius) * (bladeR + e.radius)) continue;
                float t;
                if (lastHit.TryGetValue(e, out t) && now - t < cd) continue;
                lastHit[e] = now;
                Sfx.Play(Snd.Saw);
                Director.Hit(e, dmg, (e.pos - PP).normalized, 5f);
            }
        }
        if (lastHit.Count > 400) lastHit.Clear();
    }

    void Rebuild(Arsenal a, int n)
    {
        Dispose();
        builtEvolved = Evolved;
        Color glow = Evolved ? new Color(1f, 0.35f, 0.9f, 0.45f) : new Color(1f, 0.75f, 0.3f, 0.35f);
        Color hub = Evolved ? new Color(1f, 0.4f, 0.95f) : new Color(1f, 0.6f, 0.2f);
        for (int i = 0; i < n; i++)
        {
            var t = Boot.New("Saw", a.transform).transform;
            Art.Put(t, "Glow", Art.Glow, glow, Vector2.zero, Vector2.one * 1.3f, 18);
            int teeth = Evolved ? 6 : 4;
            for (int k = 0; k < teeth; k++)
            {
                float ang = k * 360f / teeth;
                Art.Put(t, "Tooth", Art.Triangle, new Color(0.85f, 0.88f, 0.92f), Dir(ang) * 0.3f, Vector2.one * 0.3f, 19, ang - 90f);
            }
            Art.Put(t, "Disc", Art.Circle, new Color(0.7f, 0.74f, 0.8f), Vector2.zero, Vector2.one * 0.5f, 20);
            Art.Put(t, "Hub", Art.Circle, hub, Vector2.zero, Vector2.one * 0.18f, 21);
            blades.Add(t);
        }
    }

    public override void Dispose()
    {
        foreach (var b in blades) if (b != null) Object.Destroy(b.gameObject);
        blades.Clear();
    }
}

// =====================================================================
//  3. TRƯỜNG ĐIỆN TỪ  ->  tiến hoá: LÕI BÃO (vùng lớn + sét đánh liên tục bên trong)
// =====================================================================
public class Field : Weapon
{
    static readonly float[] Radius = { 1.8f, 2.25f, 2.25f, 2.8f, 2.8f };
    static readonly float[] Dmg = { 4f, 4f, 5.6f, 5.6f, 8.4f };      // mỗi nhịp 0.5 giây

    Transform vis;
    SpriteRenderer glow, ring, ring2;
    float strikeTimer;

    public override void Tick(float dt, Arsenal a)
    {
        float r = (Evolved ? 3.4f : Radius[L]) * S.area;
        if (vis == null)
        {
            vis = Boot.New("Shock Field", a.transform).transform;
            glow = Art.Put(vis, "Glow", Art.Glow, new Color(0.45f, 0.75f, 1f, 0.25f), Vector2.zero, Vector2.one * 2f, 2);
            ring = Art.Put(vis, "Ring", Art.ThinRing, new Color(0.5f, 0.85f, 1f, 0.6f), Vector2.zero, Vector2.one * 2f, 3);
            ring2 = Art.Put(vis, "Ring 2", Art.ThinRing, new Color(0.5f, 0.85f, 1f, 0.3f), Vector2.zero, Vector2.one * 1.4f, 3);
        }
        Color main = Evolved ? new Color(0.75f, 0.5f, 1f) : new Color(0.5f, 0.85f, 1f);
        ring.color = new Color(main.r, main.g, main.b, 0.65f);
        ring2.color = new Color(main.r, main.g, main.b, Evolved ? 0.5f : 0.25f);
        vis.position = PP;
        float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.03f;
        vis.localScale = Vector3.one * r * pulse;
        ring.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 40f);
        ring2.transform.localScale = Vector3.one * (1.2f + Mathf.Sin(Time.time * 3f) * 0.25f);
        glow.color = Color.Lerp(glow.color, new Color(main.r, main.g, main.b, 0.22f), 4f * dt);

        if (Evolved)
        {
            // sét đánh ngẫu nhiên vào quái trong vùng
            strikeTimer -= dt;
            if (strikeTimer <= 0f)
            {
                strikeTimer = 0.33f * S.cooldown;
                var e = Director.RandomInRange(PP, r);
                if (e != null)
                {
                    Fx.Bolt(e.pos + new Vector2(Random.Range(-1f, 1f), 5f), e.pos, new Color(0.85f, 0.7f, 1f));
                    Fx.Sparks(e.pos, new Color(0.8f, 0.6f, 1f), 4);
                    Sfx.Play(Snd.Zap, 0.7f);
                    Director.Hit(e, 20f * S.damage, Vector2.zero, 0f);
                }
            }
        }

        timer -= dt;
        if (timer > 0f) return;
        timer = 0.5f;
        float dmg = (Evolved ? 12f : Dmg[L]) * S.damage;
        Director.Query(PP, r, found);
        foreach (var e in found)
        {
            if ((e.pos - PP).sqrMagnitude > (r + e.radius) * (r + e.radius)) continue;
            Director.Hit(e, dmg, (e.pos - PP).normalized, 1.5f);
            if (level >= 5) Director.Slow(e, 0.6f);
        }
        glow.color = new Color(main.r, main.g, main.b, 0.45f);
    }

    public override void Dispose() { if (vis != null) Object.Destroy(vis.gameObject); }
}

// =====================================================================
//  4. TÊN LỬA TRUY ĐUỔI  ->  tiến hoá: MƯA TÊN LỬA (8 quả xoè hình quạt)
// =====================================================================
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
        timer = (Evolved ? 1.6f : Cd[L]) * S.cooldown;
        int n = (Evolved ? 8 : Count[L]) + S.extraProjectiles;
        float dmg = (Evolved ? 36f : Dmg[L]) * S.damage;
        float blast = (Evolved ? 2.4f : Blast[L]) * S.area;
        Sfx.Play(Snd.Missile);
        for (int i = 0; i < n; i++)
        {
            var target = Director.RandomInRange(PP, 13f);
            float ang = Evolved ? i * 360f / n + Random.Range(-10f, 10f) : Random.Range(0f, 360f);
            var b = a.Fire(PP, Dir(ang), Evolved ? 9f : 7f, dmg, 0, 3f, Arsenal.ShotMissile);
            b.target = target;
            b.blast = blast;
            b.big = Evolved;
        }
    }
}

// =====================================================================
//  5. SÉT CHUỖI  ->  tiến hoá: BÃO SẤM (3 tia, nảy 8 lần, sét giáng từ trời)
// =====================================================================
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
        timer = (Evolved ? 0.9f : 1.5f) * S.cooldown;
        Color c = Evolved ? new Color(0.8f, 0.7f, 1f) : new Color(0.65f, 0.85f, 1f);
        int bolts = Evolved ? 3 : Bolts[L];
        int chainsMax = (Evolved ? 8 : Chains[L]) + S.extraProjectiles;
        float dmg = (Evolved ? 22f : Dmg[L]) * S.damage;
        Sfx.Play(Snd.Zap);
        for (int b = 0; b < bolts; b++)
        {
            hit.Clear();
            var cur = Director.RandomInRange(PP, Evolved ? 11f : 9f);
            Vector2 from = PP;
            if (Evolved && cur != null)
            {
                // sét giáng thẳng từ trời xuống mục tiêu đầu tiên
                Fx.Column(cur.pos, 0.35f, c, 0.25f);
                Fx.Boom(cur.pos, 0.9f);
                World.Shake(0.1f);
                from = cur.pos + new Vector2(0f, 6f);
            }
            for (int i = 0; i < chainsMax && cur != null; i++)
            {
                Fx.Bolt(from, cur.pos, c);
                hit.Add(cur);
                from = cur.pos;
                Director.Hit(cur, dmg, Vector2.zero, 0f);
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
//  6. DRONE CHIẾN ĐẤU  ->  tiến hoá: HẠM ĐỘI DRONE (5 drone, đạn xuyên, hút đồ x2)
// =====================================================================
public class Drones : Weapon
{
    static readonly int[] Count = { 1, 1, 2, 2, 3 };
    static readonly float[] Dmg = { 8f, 10f, 10f, 12f, 12f };
    static readonly float[] Cd = { 0.8f, 0.8f, 0.8f, 0.6f, 0.6f };

    readonly List<Transform> drones = new List<Transform>();
    readonly List<float> timers = new List<float>();
    float orbit;
    bool builtEvolved;

    public override void Tick(float dt, Arsenal a)
    {
        int n = Evolved ? 5 : Count[L];
        if (drones.Count != n || builtEvolved != Evolved) Rebuild(a, n);
        Loot.MagnetMul = Evolved ? 2f : 1f;
        orbit += dt * (Evolved ? 70f : 45f);
        float dmg = (Evolved ? 14f : Dmg[L]) * S.damage;
        for (int i = 0; i < n; i++)
        {
            var d = drones[i];
            Vector2 goal = PP + Dir(orbit + i * 360f / n) * (Evolved ? 1.9f : 1.45f) + new Vector2(0f, Mathf.Sin(Time.time * 4f + i) * 0.12f);
            d.position = Vector2.Lerp(d.position, goal, 7f * dt);
            timers[i] -= dt;
            if (timers[i] > 0f) continue;
            Vector2 dp = d.position;
            var t = Director.Nearest(dp, 9f);
            if (t == null) { timers[i] = 0.15f; continue; }
            timers[i] = (Evolved ? 0.35f : Cd[L]) * S.cooldown;
            Vector2 dir = (t.pos - dp).normalized;
            d.rotation = Quaternion.Euler(0f, 0f, Ang(dir) - 90f);
            a.Fire(dp, dir, 17f, dmg, Evolved ? 2 : 0, 0.7f, Arsenal.ShotDrone);
            Sfx.Play(Snd.Shoot, 0.5f);
        }
    }

    void Rebuild(Arsenal a, int n)
    {
        Dispose();
        builtEvolved = Evolved;
        Color body = Evolved ? new Color(1f, 0.75f, 0.3f) : new Color(0.45f, 1f, 0.7f);
        for (int i = 0; i < n; i++)
        {
            var t = Boot.New("Drone", a.transform).transform;
            t.position = PP;
            Art.Put(t, "Glow", Art.Glow, new Color(body.r, body.g, body.b, 0.35f), Vector2.zero, Vector2.one * 1f, 17);
            Art.Put(t, "Wing L", Art.Triangle, new Color(0.3f, 0.35f, 0.42f), new Vector2(-0.2f, -0.05f), new Vector2(0.22f, 0.3f), 18, 90f);
            Art.Put(t, "Wing R", Art.Triangle, new Color(0.3f, 0.35f, 0.42f), new Vector2(0.2f, -0.05f), new Vector2(0.22f, 0.3f), 18, -90f);
            Art.Put(t, "Body", Art.Diamond, body, Vector2.zero, new Vector2(0.3f, 0.42f), 19);
            Art.Put(t, "Eye", Art.Circle, Color.white, new Vector2(0f, 0.06f), Vector2.one * 0.1f, 20);
            drones.Add(t);
            timers.Add(i * 0.15f);
        }
    }

    public override void Dispose()
    {
        foreach (var d in drones) if (d != null) Object.Destroy(d.gameObject);
        drones.Clear();
        timers.Clear();
        Loot.MagnetMul = 1f;
    }
}

// =====================================================================
//  7. PHÁO KÍCH QUỸ ĐẠO  ->  tiến hoá: GIÁO MẶT TRỜI (cột sáng di chuyển nghiền nát đám đông)
// =====================================================================
public class Strike : Weapon
{
    static readonly int[] Count = { 1, 1, 2, 2, 3 };
    static readonly float[] Dmg = { 40f, 50f, 50f, 50f, 60f };
    static readonly float[] Radius = { 1.8f, 1.8f, 1.8f, 2.35f, 2.35f };
    static readonly float[] Cd = { 3.2f, 3.2f, 3.2f, 3.2f, 2.6f };
    const float Delay = 0.85f;
    static readonly Color Hot = new Color(1f, 0.55f, 0.2f);

    class Mark { public Vector2 pos; public float t, r, dmg; public Transform vis; public SpriteRenderer ring; }
    readonly List<Mark> marks = new List<Mark>();

    // Giáo mặt trời (tiến hoá)
    Transform lance;
    SpriteRenderer lanceGlow, lanceCore, lanceGround;
    Vector2 lancePos, lanceGoal;
    float lanceTick, retarget;

    public override void Tick(float dt, Arsenal a)
    {
        timer -= dt;
        if (timer <= 0f && Director.Nearest(PP, 12f) != null)
        {
            timer = (Evolved ? 2.6f : Cd[L]) * S.cooldown;
            int n = (Evolved ? 3 : Count[L]) + S.extraProjectiles;
            float r = (Evolved ? 2.35f : Radius[L]) * S.area;
            float dmg = (Evolved ? 60f : Dmg[L]) * S.damage;
            for (int i = 0; i < n; i++)
            {
                var e = Director.BestCluster(PP, 12f);
                if (e == null) break;
                AddMark(a, e.pos + Random.insideUnitCircle * 0.5f, r, dmg, i * 0.12f);
            }
        }

        for (int i = marks.Count - 1; i >= 0; i--)
        {
            var m = marks[i];
            m.t -= dt;
            float k = Mathf.Clamp01(1f - m.t / Delay);
            m.vis.localScale = Vector3.one * m.r * 2f * Mathf.Lerp(1.6f, 1f, k);
            m.vis.localRotation = Quaternion.Euler(0f, 0f, k * 180f);
            m.ring.color = new Color(1f, 0.3f, 0.25f, 0.4f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 18f)));
            if (m.t <= 0f)
            {
                Land(m.pos, m.r, m.dmg);
                Object.Destroy(m.vis.gameObject);
                marks.RemoveAt(i);
            }
        }

        if (Evolved) TickLance(dt, a);
    }

    void AddMark(Arsenal a, Vector2 pos, float r, float dmg, float extraDelay)
    {
        var t = Boot.New("Strike Mark", a.transform).transform;
        t.position = pos;
        var ring = Art.Put(t, "Ring", Art.ThinRing, new Color(1f, 0.3f, 0.25f, 0.8f), Vector2.zero, Vector2.one, 15);
        Art.Put(t, "Fill", Art.Glow, new Color(1f, 0.25f, 0.2f, 0.25f), Vector2.zero, Vector2.one, 14);
        for (int k = 0; k < 4; k++)
            Art.Put(t, "Tick", Art.Square, new Color(1f, 0.35f, 0.3f, 0.9f), Dir(k * 90f) * 0.42f, new Vector2(0.16f, 0.04f), 15, k * 90f);
        marks.Add(new Mark { pos = pos, t = Delay + extraDelay, r = r, dmg = dmg, vis = t, ring = ring });
    }

    static void Land(Vector2 pos, float r, float dmg)
    {
        Fx.Column(pos, 0.9f, Hot, 0.45f);
        Fx.Boom(pos, r);
        Fx.Ring(pos, 0.3f, r * 1.4f, new Color(1f, 0.7f, 0.35f, 0.9f), 0.35f);
        Fx.Sparks(pos, Hot, 10);
        World.Shake(0.3f);
        Sfx.Play(Snd.Beam);
        Director.Query(pos, r, found);
        foreach (var e in found)
        {
            float rr = r + e.radius;
            if ((e.pos - pos).sqrMagnitude > rr * rr) continue;
            Director.Hit(e, dmg, (e.pos - pos).normalized, 8f);
        }
    }

    void TickLance(float dt, Arsenal a)
    {
        if (lance == null)
        {
            lance = Boot.New("Solar Lance", a.transform).transform;
            lanceGround = Art.Put(lance, "Ground", Art.Glow, new Color(1f, 0.7f, 0.3f, 0.6f), Vector2.zero, Vector2.one * 4f, 13);
            lanceGlow = Art.Put(lance, "Glow", Art.Glow, new Color(1f, 0.65f, 0.25f, 0.7f), new Vector2(0f, 7f), new Vector2(3.2f, 16f), 35);
            lanceCore = Art.Put(lance, "Core", Art.Square, new Color(1f, 0.95f, 0.8f), new Vector2(0f, 7f), new Vector2(0.8f, 14f), 36);
            lancePos = PP;
        }
        retarget -= dt;
        if (retarget <= 0f)
        {
            retarget = 1f;
            var e = Director.BestCluster(PP, 11f);
            lanceGoal = e != null ? e.pos : PP + Random.insideUnitCircle * 4f;
        }
        lancePos = Vector2.MoveTowards(lancePos, lanceGoal, 3.5f * dt);
        lance.position = lancePos;
        float w = 0.8f + Mathf.Sin(Time.time * 25f) * 0.12f;
        lanceCore.transform.localScale = new Vector3(w, 14f, 1f);
        lanceGlow.transform.localScale = new Vector3(w * 4f, 16f, 1f);
        lanceGround.transform.localScale = Vector3.one * (3.6f + Mathf.Sin(Time.time * 9f) * 0.4f) * S.area;

        lanceTick -= dt;
        if (lanceTick > 0f) return;
        lanceTick = 0.15f;
        float r = 1.8f * S.area;
        World.Shake(0.06f);
        Director.Query(lancePos, r, found);
        foreach (var e in found)
        {
            float rr = r + e.radius;
            if ((e.pos - lancePos).sqrMagnitude > rr * rr) continue;
            Director.Hit(e, 16f * S.damage, (e.pos - lancePos).normalized, 2f);
        }
    }

    public override void Dispose()
    {
        foreach (var m in marks) if (m.vis != null) Object.Destroy(m.vis.gameObject);
        marks.Clear();
        if (lance != null) Object.Destroy(lance.gameObject);
    }
}

// =====================================================================
//  8. TIA LASER QUÉT  ->  tiến hoá: TIA TỬ THẦN (4 tia xoay liên tục quanh robot)
// =====================================================================
public class SweepLaser : Weapon
{
    static readonly float[] Dmg = { 6f, 7.5f, 7.5f, 7.5f, 9f };        // mỗi lần chạm (0.15s/quái)
    static readonly float[] Len = { 6f, 6f, 7.5f, 7.5f, 7.5f };
    static readonly int[] Beams = { 1, 1, 1, 2, 2 };
    static readonly float[] Cd = { 3f, 3f, 3f, 3f, 2.2f };
    const float SweepTime = 0.7f, SweepArc = 110f;

    class Beam { public Transform t; public SpriteRenderer glow, core; }
    readonly List<Beam> beams = new List<Beam>();
    readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
    bool sweeping;
    float sweepT, startAng, angle;

    public override void Tick(float dt, Arsenal a)
    {
        int count = Evolved ? 4 : Beams[L];
        while (beams.Count < count) beams.Add(MakeBeam(a));
        float len = (Evolved ? 8.5f : Len[L]) * S.area;
        float width = Evolved ? 0.6f : (level >= 5 ? 0.5f : 0.35f);
        float dmg = (Evolved ? 10f : Dmg[L]) * S.damage;

        if (Evolved)
        {
            angle += 95f * dt;
        }
        else if (!sweeping)
        {
            Show(false);
            timer -= dt;
            if (timer > 0f) return;
            var t = Director.Nearest(PP, len);
            if (t == null) { timer = 0.2f; return; }
            startAng = Ang(t.pos - PP) - SweepArc * 0.5f;
            sweepT = 0f;
            sweeping = true;
            timer = Cd[L] * S.cooldown;
            Sfx.Play(Snd.Zap);
        }
        else
        {
            sweepT += dt;
            angle = startAng + SweepArc * Mathf.SmoothStep(0f, 1f, sweepT / SweepTime);
            if (sweepT >= SweepTime) { sweeping = false; Show(false); return; }
        }

        float now = Time.time;
        for (int i = 0; i < beams.Count; i++)
        {
            bool on = i < count;
            beams[i].t.gameObject.SetActive(on);
            if (!on) continue;
            Vector2 dir = Dir(angle + i * 360f / count);
            Draw(beams[i], dir, len, width);
            Director.Query(PP + dir * len * 0.5f, len * 0.5f + 1f, found);
            foreach (var e in found)
            {
                Vector2 v = e.pos - PP;
                float along = Vector2.Dot(v, dir);
                if (along < 0f || along > len) continue;
                if ((v - dir * along).magnitude > width * 0.5f + e.radius) continue;
                float last;
                if (lastHit.TryGetValue(e, out last) && now - last < 0.15f) continue;
                lastHit[e] = now;
                Director.Hit(e, dmg, new Vector2(-dir.y, dir.x), 1.5f);
            }
        }
        if (lastHit.Count > 400) lastHit.Clear();
    }

    Beam MakeBeam(Arsenal a)
    {
        var t = Boot.New("Laser", a.transform).transform;
        Color c = new Color(1f, 0.3f, 0.45f);
        var b = new Beam
        {
            t = t,
            glow = Art.Put(t, "Glow", Art.Glow, new Color(c.r, c.g, c.b, 0.7f), Vector2.zero, Vector2.one, 22),
            core = Art.Put(t, "Core", Art.Square, new Color(1f, 0.85f, 0.9f), Vector2.zero, Vector2.one, 23)
        };
        t.gameObject.SetActive(false);
        return b;
    }

    void Draw(Beam b, Vector2 dir, float len, float width)
    {
        float flick = 1f + Mathf.Sin(Time.time * 40f) * 0.15f;
        b.t.position = PP + dir * len * 0.5f;
        b.t.rotation = Quaternion.Euler(0f, 0f, Ang(dir));
        b.core.transform.localScale = new Vector3(len, width * flick, 1f);
        b.glow.transform.localScale = new Vector3(len * 1.08f, width * 4.5f * flick, 1f);
    }

    void Show(bool on) { foreach (var b in beams) b.t.gameObject.SetActive(on); }

    public override void Dispose() { foreach (var b in beams) if (b.t != null) Object.Destroy(b.t.gameObject); beams.Clear(); }
}

// =====================================================================
//  9. SÓNG XUNG KÍCH  ->  tiến hoá: SIÊU TÂN TINH (sóng vàng khổng lồ, hồi máu theo số quái trúng)
// =====================================================================
public class Nova : Weapon
{
    static readonly float[] Radius = { 4f, 4.6f, 4.6f, 4.6f, 5.2f };
    static readonly float[] Dmg = { 18f, 18f, 25f, 25f, 25f };
    static readonly float[] Cd = { 4.5f, 4.5f, 4.5f, 3.4f, 3.4f };
    static readonly int[] Pulses = { 1, 1, 1, 1, 2 };

    float second = -1f;

    public override void Tick(float dt, Arsenal a)
    {
        float r = (Evolved ? 7f : Radius[L]) * S.area;
        if (second > 0f)
        {
            second -= dt;
            if (second <= 0f) Pulse(r);
        }
        timer -= dt;
        if (timer > 0f || Director.Nearest(PP, r) == null) return;
        timer = (Evolved ? 2.2f : Cd[L]) * S.cooldown;
        Pulse(r);
        if ((Evolved ? 2 : Pulses[L]) >= 2) second = 0.3f;
    }

    void Pulse(float r)
    {
        Color c = Evolved ? new Color(1f, 0.82f, 0.35f, 0.95f) : new Color(0.55f, 0.9f, 1f, 0.9f);
        Fx.Ring(PP, 0.3f, r, c, 0.4f);
        Fx.Ring(PP, 0.2f, r * 0.6f, new Color(1f, 1f, 1f, 0.6f), 0.25f);
        World.Shake(Evolved ? 0.35f : 0.18f);
        Sfx.Play(Snd.Explode, 0.8f);
        float dmg = (Evolved ? 40f : Dmg[L]) * S.damage;
        int hits = 0;
        Director.Query(PP, r, found);
        foreach (var e in found)
        {
            float rr = r + e.radius;
            if ((e.pos - PP).sqrMagnitude > rr * rr) continue;
            Director.Hit(e, dmg, (e.pos - PP).normalized, 10f);
            Director.Slow(e, 0.8f);
            hits++;
        }
        if (Evolved && hits > 0) Player.Instance.Heal(Mathf.Min(hits, 15));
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
    public float dmg, life, radius, blast, splash;
    public bool big;
    public int pierce;
    public Enemy target;
    public readonly HashSet<Enemy> hits = new HashSet<Enemy>();
}

public class Arsenal : MonoBehaviour
{
    public const int ShotPlasma = 0, ShotMissile = 1, ShotDrone = 2, ShotIon = 3;

    public static Arsenal I;
    public readonly List<Weapon> weapons = new List<Weapon>();
    readonly List<Bullet> bullets = new List<Bullet>();
    readonly Stack<Bullet>[] pool = { new Stack<Bullet>(), new Stack<Bullet>(), new Stack<Bullet>(), new Stack<Bullet>() };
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
            case "drones": return new Drones { id = id };
            case "strike": return new Strike { id = id };
            case "laser": return new SweepLaser { id = id };
            case "nova": return new Nova { id = id };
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
        // Quá tải: vũ khí chạy nhanh hơn 45% (hồi chiêu, xoay, quét...)
        float wdt = Player.Instance.OverdriveT > 0f ? dt * 1.45f : dt;
        for (int i = 0; i < weapons.Count; i++) weapons[i].Tick(wdt, this);
        UpdateBullets(dt);
    }

    public Bullet Fire(Vector2 from, Vector2 dir, float speed, float dmg, int pierce, float life, int look)
    {
        var b = pool[look].Count > 0 ? pool[look].Pop() : Build(look);
        b.pos = from; b.vel = dir.normalized * speed;
        b.dmg = dmg; b.pierce = pierce; b.life = life;
        b.radius = look == ShotMissile ? 0.25f : look == ShotIon ? 0.3f : look == ShotDrone ? 0.12f : 0.16f;
        b.target = null; b.blast = 0f; b.splash = 0f; b.big = false;
        b.hits.Clear();
        b.t.position = from;
        b.t.gameObject.SetActive(true);
        bullets.Add(b);
        return b;
    }

    Bullet Build(int look)
    {
        var b = new Bullet { look = look };
        b.t = Boot.New(look == ShotMissile ? "Missile" : look == ShotIon ? "Ion" : look == ShotDrone ? "Drone Shot" : "Plasma", transform).transform;
        switch (look)
        {
            case ShotPlasma:
                Art.Put(b.t, "Glow", Art.Glow, new Color(0.4f, 0.9f, 1f, 0.5f), Vector2.zero, new Vector2(0.9f, 0.5f), 24);
                b.sr = Art.Put(b.t, "Core", Art.Diamond, new Color(0.75f, 0.97f, 1f), Vector2.zero, new Vector2(0.5f, 0.16f), 25);
                break;
            case ShotMissile:
                Art.Put(b.t, "Flame", Art.Glow, new Color(1f, 0.55f, 0.15f, 0.8f), new Vector2(-0.25f, 0f), new Vector2(0.5f, 0.3f), 24);
                b.sr = Art.Put(b.t, "Body", Art.Square, new Color(0.85f, 0.86f, 0.9f), Vector2.zero, new Vector2(0.36f, 0.13f), 25);
                Art.Put(b.t, "Tip", Art.Triangle, new Color(1f, 0.4f, 0.3f), new Vector2(0.22f, 0f), new Vector2(0.14f, 0.13f), 25, -90f);
                break;
            case ShotDrone:
                Art.Put(b.t, "Glow", Art.Glow, new Color(0.45f, 1f, 0.6f, 0.5f), Vector2.zero, new Vector2(0.6f, 0.3f), 24);
                b.sr = Art.Put(b.t, "Core", Art.Square, new Color(0.8f, 1f, 0.85f), Vector2.zero, new Vector2(0.32f, 0.07f), 25);
                break;
            default: // Ion
                Art.Put(b.t, "Glow", Art.Glow, new Color(0.8f, 0.4f, 1f, 0.7f), Vector2.zero, new Vector2(1.6f, 0.9f), 24);
                b.sr = Art.Put(b.t, "Core", Art.Diamond, new Color(0.95f, 0.85f, 1f), Vector2.zero, new Vector2(0.9f, 0.3f), 25);
                Art.Put(b.t, "Ring", Art.ThinRing, new Color(0.85f, 0.6f, 1f, 0.8f), Vector2.zero, Vector2.one * 0.55f, 25);
                break;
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
                b.vel = b.vel.normalized * Mathf.Min(b.vel.magnitude + 14f * dt, b.big ? 15f : 13f);
            }

            b.pos += b.vel * dt;
            b.life -= dt;
            b.t.position = b.pos;
            b.t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.vel.y, b.vel.x) * Mathf.Rad2Deg);

            // đạn thường chạm đá thì tắt (đạn ion xuyên qua)
            if ((b.look == ShotPlasma || b.look == ShotDrone) && !World.IsFree(b.pos, 0.05f)) dead = true;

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
                if (b.splash > 0f) Splash(e.pos, b.splash, b.dmg * 0.5f);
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
        Fx.Sparks(b.pos, new Color(1f, 0.6f, 0.2f), b.big ? 6 : 3);
        if (b.big) World.Shake(0.12f);
        Sfx.Play(Snd.Explode);
        Director.Query(b.pos, b.blast, blastFound);
        foreach (var e in blastFound)
        {
            float rr = b.blast + e.radius;
            if ((e.pos - b.pos).sqrMagnitude > rr * rr) continue;
            Director.Hit(e, b.dmg, (e.pos - b.pos).normalized, 6f);
        }
    }

    // Nổ lan nhỏ (đạn ion)
    void Splash(Vector2 p, float r, float dmg)
    {
        Fx.Ring(p, 0.2f, r, new Color(0.85f, 0.55f, 1f, 0.8f), 0.22f);
        Director.Query(p, r, blastFound);
        foreach (var e in blastFound)
        {
            float rr = r + e.radius;
            if ((e.pos - p).sqrMagnitude > rr * rr) continue;
            Director.Hit(e, dmg, (e.pos - p).normalized, 2f);
        }
    }
}
