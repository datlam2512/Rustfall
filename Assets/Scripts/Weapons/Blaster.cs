using System.Collections.Generic;
using UnityEngine;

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
