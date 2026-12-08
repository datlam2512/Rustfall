using System.Collections.Generic;
using UnityEngine;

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
