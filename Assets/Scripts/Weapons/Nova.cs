using System.Collections.Generic;
using UnityEngine;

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
