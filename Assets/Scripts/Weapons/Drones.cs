using System.Collections.Generic;
using UnityEngine;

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
