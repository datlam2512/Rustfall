using System.Collections.Generic;
using UnityEngine;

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
