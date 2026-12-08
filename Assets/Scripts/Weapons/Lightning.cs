using System.Collections.Generic;
using UnityEngine;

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
