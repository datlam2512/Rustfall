using System.Collections.Generic;
using UnityEngine;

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
