using System.Collections.Generic;
using UnityEngine;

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
