using System.Collections.Generic;
using UnityEngine;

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
