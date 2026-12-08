using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  LEGENDARY.CS - "LÕI HUYỀN THOẠI": thẻ vàng cam cho giai đoạn cuối trận.
//  - Xuất hiện từ cấp 10 (hoặc khi đã đầy ô vũ khí + nâng cấp phụ).
//  - Tối đa 3 lõi mỗi trận (phải chọn!), mỗi lõi nâng được 3 cấp.
//  - Mỗi lõi là 1 cơ chế mới hẳn, không phải cộng chỉ số:
//      railgun   Vệ Tinh Diệt Vong   - bắn tia từ vũ trụ vào quái mạnh nhất
//      blackhole Lỗ Đen               - hút cả đàn quái vào 1 điểm rồi nổ
//      meteor    Mưa Sao Băng         - thiên thạch rơi xuống đám quái
//      chain     Phản Ứng Dây Chuyền  - quái chết có thể nổ, nổ lan sang con khác
//      timestop  Ngưng Đọng Thời Gian - định kỳ đóng băng mọi quái thường
//      phoenix   Giao Thức Phượng Hoàng - chết thì hồi sinh + sóng lửa
//      berserk   Lõi Cuồng Nộ         - càng ít máu càng mạnh
// =====================================================================
public class Legendary : MonoBehaviour
{
    public static Legendary I;
    public const int MaxOwned = 3;
    public static float FreezeT;          // > 0: quái thường đứng im (Ngưng Đọng Thời Gian)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg() { Boot.Register(45, () => Boot.New("Legendary").AddComponent<Legendary>()); }

    static int Lv(string id) { return Upgrades.Level(id); }
    static Stats S { get { return Player.Instance.S; } }

    float railT, holeT, meteorT, stopT;
    int revives;
    float rageAdded;

    // lỗ đen đang mở
    Transform hole;
    SpriteRenderer holeCore, holeGlow, holeRing, holeRing2;
    Vector2 holePos;
    float holeLife, holeTick;

    struct Meteor { public Vector2 p; public float t; public SpriteRenderer mark; }
    readonly List<Meteor> meteors = new List<Meteor>();
    readonly Stack<SpriteRenderer> markPool = new Stack<SpriteRenderer>();
    readonly List<Vector2> chainQueue = new List<Vector2>();
    static readonly List<Enemy> tmp = new List<Enemy>();

    void Awake() { I = this; ResetRun(); }
    void OnDestroy() { if (I == this) I = null; }

    public void ResetRun()
    {
        railT = 3f; holeT = 5f; meteorT = 4f; stopT = 18f;
        FreezeT = 0f; revives = 0; rageAdded = 0f;
        holeLife = 0f;
        if (hole != null) hole.gameObject.SetActive(false);
        foreach (var m in meteors) { m.mark.gameObject.SetActive(false); markPool.Push(m.mark); }
        meteors.Clear();
        chainQueue.Clear();
    }

    // gọi khi nhận 1 cấp lõi
    public static void OnTake(string id, int lv)
    {
        if (I == null) return;
        if (id == "phoenix") I.revives++;
        if (Player.Instance != null)
        {
            Vector2 p = Player.Instance.transform.position;
            Fx.Ring(p, 0.3f, 7f, new Color(1f, 0.65f, 0.2f, 0.95f), 0.7f);
            Fx.ScreenFlash(new Color(1f, 0.7f, 0.3f), 0.55f);
            World.Shake(0.4f);
        }
        Sfx.Play(Snd.Evolve);
    }

    void Update()
    {
        if (Player.Instance == null) return;
        if (!Run.Playing) { FreezeT = 0f; return; }
        if (!Run.Active) return;
        float dt = Time.deltaTime;
        Vector2 pp = Player.Instance.transform.position;

        if (FreezeT > 0f) FreezeT -= dt;

        if (Lv("railgun") > 0) Railgun(pp, dt);
        if (Lv("blackhole") > 0 || holeLife > 0f) BlackHole(pp, dt);
        if (Lv("meteor") > 0 || meteors.Count > 0) Meteors(pp, dt);
        if (Lv("timestop") > 0) TimeStop(pp, dt);
        Berserk();
        ChainBlasts();
    }

    // ------------------------------------------------------------------
    //  VỆ TINH DIỆT VONG: mỗi 6 / 5 / 4 giây bắn tia vào quái mạnh nhất (trùm > tinh anh > máu cao)
    // ------------------------------------------------------------------
    void Railgun(Vector2 pp, float dt)
    {
        railT -= dt;
        if (railT > 0f) return;
        int lv = Lv("railgun");
        railT = 7f - lv;
        Enemy best = null; float score = -1f;
        foreach (var e in Director.Alive)
        {
            if ((e.pos - pp).sqrMagnitude > 14f * 14f) continue;
            float s = e.hp + (e.boss ? 1e6f : e.elite ? 1e5f : 0f);
            if (s > score) { score = s; best = e; }
        }
        if (best == null) { railT = 0.5f; return; }
        Vector2 p = best.pos;
        float dmg = (90f + 90f * lv) * S.damage;
        Fx.Column(p, 1.3f, new Color(0.45f, 0.9f, 1f), 0.55f);
        Fx.Ring(p, 0.3f, 2.2f, new Color(0.6f, 0.95f, 1f, 0.95f), 0.4f);
        Fx.Sparks(p, new Color(0.6f, 0.95f, 1f), 12);
        World.Shake(0.22f);
        Sfx.Play(Snd.Beam);
        Director.Hit(best, dmg, Vector2.zero, 0f);
        Director.Query(p, 2f, tmp);
        foreach (var o in tmp)
            if (o != best && (o.pos - p).sqrMagnitude < 4f) Director.Hit(o, dmg * 0.35f, (o.pos - p).normalized, 8f);
    }

    // ------------------------------------------------------------------
    //  LỖ ĐEN: mở ở đám quái đông nhất, hút quái vào giữa, cuối cùng sụp đổ thành vụ nổ
    // ------------------------------------------------------------------
    void BlackHole(Vector2 pp, float dt)
    {
        int lv = Mathf.Max(1, Lv("blackhole"));
        float radius = 3.2f + 0.6f * lv;
        if (holeLife <= 0f)
        {
            holeT -= dt;
            if (holeT > 0f || Lv("blackhole") == 0) return;
            var target = Director.BestCluster(pp, 11f, 8);
            if (target == null) { holeT = 1f; return; }
            holeT = 11f - 1.5f * lv;
            holePos = target.pos;
            holeLife = 2.8f + 0.4f * lv;
            holeTick = 0f;
            EnsureHole();
            hole.position = holePos;
            hole.gameObject.SetActive(true);
            Fx.Ring(holePos, radius, 0.4f, new Color(0.7f, 0.4f, 1f, 0.9f), 0.5f);
            Sfx.Play(Snd.Beam, 0.7f);
            return;
        }

        holeLife -= dt;
        float grow = Mathf.Clamp01((2.8f + 0.4f * lv - holeLife) / 0.3f);
        hole.localScale = Vector3.one * radius * grow;
        holeRing.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 220f);
        holeRing2.transform.localRotation = Quaternion.Euler(0f, 0f, -Time.time * 140f);
        holeGlow.color = new Color(0.6f, 0.3f, 1f, 0.45f + 0.15f * Mathf.Sin(Time.time * 12f));

        Director.Query(holePos, radius, tmp);
        holeTick -= dt;
        bool tick = holeTick <= 0f;
        if (tick) holeTick = 0.3f;
        foreach (var e in tmp)
        {
            Vector2 to = holePos - e.pos;
            float d = to.magnitude;
            if (d > radius || d < 0.05f) continue;
            if (!e.boss && !e.elite) e.knock += to / d * 38f * dt;   // không hút tinh anh (tránh kéo chúng đè lên robot)
            if (tick) Director.Hit(e, (5f + 4f * lv) * S.damage, Vector2.zero, 0f);
        }

        if (holeLife <= 0f)
        {
            // sụp đổ: nổ lớn
            float dmg = (40f + 35f * lv) * S.damage;
            Fx.Boom(holePos, radius * 0.8f);
            Fx.Ring(holePos, 0.3f, radius * 1.3f, new Color(0.75f, 0.45f, 1f, 0.95f), 0.45f);
            World.Shake(0.35f);
            Sfx.Play(Snd.Explode);
            Director.Query(holePos, radius * 1.2f, tmp);
            foreach (var e in tmp)
                if ((e.pos - holePos).sqrMagnitude < radius * radius * 1.44f) Director.Hit(e, dmg, (e.pos - holePos).normalized, 10f);
            hole.gameObject.SetActive(false);
        }
    }

    void EnsureHole()
    {
        if (hole != null) return;
        hole = Boot.New("BlackHole").transform;
        holeGlow = Art.Put(hole, "Glow", Art.Glow, new Color(0.6f, 0.3f, 1f, 0.5f), Vector2.zero, Vector2.one * 2.6f, 3);
        holeRing2 = Art.Put(hole, "Ring2", Art.ThinRing, new Color(0.85f, 0.6f, 1f, 0.6f), Vector2.zero, Vector2.one * 2f, 4);
        holeRing = Art.Put(hole, "Ring", Art.Ring, new Color(0.75f, 0.45f, 1f, 0.85f), Vector2.zero, Vector2.one * 0.9f, 5);
        holeCore = Art.Put(hole, "Core", Art.Circle, new Color(0.04f, 0f, 0.08f), Vector2.zero, Vector2.one * 0.6f, 6);
    }

    // ------------------------------------------------------------------
    //  MƯA SAO BĂNG: mỗi 8 / 7 / 6 giây, 4 / 6 / 8 thiên thạch rơi vào chỗ quái (có vòng báo trước)
    // ------------------------------------------------------------------
    void Meteors(Vector2 pp, float dt)
    {
        int lv = Lv("meteor");
        if (lv > 0)
        {
            meteorT -= dt;
            if (meteorT <= 0f)
            {
                meteorT = 9f - lv;
                int n = 2 + 2 * lv;
                for (int i = 0; i < n; i++)
                {
                    var e = Director.RandomInRange(pp, 11f);
                    Vector2 p = e != null ? e.pos + Random.insideUnitCircle * 0.6f : pp + Random.insideUnitCircle * 8f;
                    var mark = markPool.Count > 0 ? markPool.Pop() : Art.Put(transform, "MeteorMark", Art.Ring, Color.white, Vector2.zero, Vector2.one, 6);
                    mark.transform.position = p;
                    mark.gameObject.SetActive(true);
                    meteors.Add(new Meteor { p = p, t = 0.7f + i * 0.12f, mark = mark });
                }
            }
        }
        float r = 1.5f + 0.15f * lv;
        for (int i = meteors.Count - 1; i >= 0; i--)
        {
            var m = meteors[i];
            m.t -= dt;
            float k = 1f - Mathf.Clamp01(m.t / 0.7f);
            m.mark.transform.localScale = Vector3.one * r * 2f * (1.2f - 0.2f * k);
            m.mark.color = new Color(1f, 0.55f, 0.2f, 0.25f + 0.5f * k);
            meteors[i] = m;
            if (m.t > 0f) continue;
            Fx.Column(m.p, 0.8f, new Color(1f, 0.55f, 0.2f), 0.3f);
            Fx.Boom(m.p, r);
            Fx.Sparks(m.p, new Color(1f, 0.6f, 0.25f), 8);
            World.Shake(0.1f);
            Sfx.Play(Snd.Explode, 0.7f);
            float dmg = (30f + 25f * Mathf.Max(1, lv)) * S.damage;
            Director.Query(m.p, r, tmp);
            foreach (var e in tmp)
                if ((e.pos - m.p).sqrMagnitude < r * r) Director.Hit(e, dmg, (e.pos - m.p).normalized, 7f);
            m.mark.gameObject.SetActive(false);
            markPool.Push(m.mark);
            meteors.RemoveAt(i);
        }
    }

    // ------------------------------------------------------------------
    //  PHẢN ỨNG DÂY CHUYỀN: quái chết có 20 / 30 / 40% phát nổ (nổ có thể kích nổ tiếp)
    // ------------------------------------------------------------------
    public static void OnKill(Enemy e)
    {
        if (I == null || e.boss) return;
        int lv = Lv("chain");
        if (lv <= 0 || I.chainQueue.Count > 40) return;
        if (Random.value < 0.1f + 0.1f * lv) I.chainQueue.Add(e.pos);
    }

    void ChainBlasts()
    {
        if (chainQueue.Count == 0) return;
        int lv = Mathf.Max(1, Lv("chain"));
        float r = 1.3f + 0.2f * lv;
        float dmg = (14f + 12f * lv) * S.damage;
        int n = Mathf.Min(chainQueue.Count, 10);          // tối đa 10 vụ / khung hình -> dây chuyền lan dần, đẹp mắt
        var batch = chainQueue.GetRange(0, n);
        chainQueue.RemoveRange(0, n);
        foreach (var p in batch)
        {
            Fx.Boom(p, r);
            Fx.Sparks(p, new Color(1f, 0.75f, 0.3f), 4);
            Director.Query(p, r, tmp);
            foreach (var e in tmp)
                if ((e.pos - p).sqrMagnitude < r * r) Director.Hit(e, dmg, (e.pos - p).normalized, 5f);
        }
        Sfx.Play(Snd.Explode, 0.5f);
    }

    // ------------------------------------------------------------------
    //  NGƯNG ĐỌNG THỜI GIAN: mỗi 28 / 24 / 20 giây đóng băng quái thường 2.5 / 3 / 3.5 giây
    // ------------------------------------------------------------------
    void TimeStop(Vector2 pp, float dt)
    {
        stopT -= dt;
        if (stopT > 0f) return;
        int lv = Lv("timestop");
        stopT = 32f - 4f * lv;
        FreezeT = 2f + 0.5f * lv;
        Fx.ScreenFlash(new Color(0.55f, 0.85f, 1f), 0.5f);
        Fx.Ring(pp, 0.5f, 14f, new Color(0.6f, 0.9f, 1f, 0.9f), 0.8f);
        Fx.Label(pp + Vector2.up * 1.2f, Loc.T("NGƯNG ĐỌNG!", "TIME STOP!"), new Color(0.6f, 0.9f, 1f), 1.3f);
        Sfx.Play(Snd.Evolve, 0.6f);
    }

    // ------------------------------------------------------------------
    //  GIAO THỨC PHƯỢNG HOÀNG: mỗi cấp = 1 lần hồi sinh (50% máu, sóng lửa đẩy lùi mọi quái)
    // ------------------------------------------------------------------
    public static bool TryRevive(Player pl)
    {
        if (I == null || I.revives <= 0) return false;
        I.revives--;
        pl.Hp = pl.S.maxHp * 0.5f;
        pl.Invulnerable(2.5f);
        Vector2 p = pl.transform.position;
        Fx.ScreenFlash(new Color(1f, 0.55f, 0.2f), 0.9f);
        Fx.Ring(p, 0.4f, 8f, new Color(1f, 0.6f, 0.2f, 0.95f), 0.8f);
        Fx.Boom(p, 3f);
        Fx.Label(p + Vector2.up * 1.3f, Loc.T("PHƯỢNG HOÀNG TÁI SINH!", "PHOENIX REBIRTH!"), new Color(1f, 0.7f, 0.3f), 1.4f);
        World.Shake(0.7f);
        Sfx.Play(Snd.Evolve);
        float dmg = 150f * pl.S.damage;
        Director.Query(p, 7f, tmp);
        foreach (var e in tmp)
            if ((e.pos - p).sqrMagnitude < 49f) Director.Hit(e, e.boss ? dmg : dmg * 2f, (e.pos - p).normalized, 18f);
        return true;
    }

    public static int RevivesLeft { get { return I != null ? I.revives : 0; } }

    // ------------------------------------------------------------------
    //  LÕI CUỒNG NỘ: mất càng nhiều máu, sát thương càng tăng (tối đa +50 / +75 / +100%)
    // ------------------------------------------------------------------
    void Berserk()
    {
        var pl = Player.Instance;
        int lv = Lv("berserk");
        float want = 0f;
        if (lv > 0)
        {
            float missing = 1f - Mathf.Clamp01(pl.Hp / pl.S.maxHp);
            want = missing * (0.25f + 0.25f * lv) * 2f;   // mất 50% máu -> đã đạt mức tối đa
            want = Mathf.Min(want, 0.25f + 0.25f * lv);
            if (want > 0.2f && Random.value < want * 0.15f) Fx.Sparks(pl.transform.position, new Color(1f, 0.3f, 0.2f), 1);
        }
        if (Mathf.Abs(want - rageAdded) < 0.001f) return;
        pl.S.damage += want - rageAdded;
        rageAdded = want;
    }
}
