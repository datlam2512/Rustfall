using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  3. TRƯỜNG ĐIỆN TỪ  ->  tiến hoá: LÕI BÃO (vùng lớn + sét đánh liên tục bên trong)
// =====================================================================
public class Field : Weapon
{
    static readonly float[] Radius = { 1.8f, 2.25f, 2.25f, 2.8f, 2.8f };
    static readonly float[] Dmg = { 4f, 4f, 5.6f, 5.6f, 8.4f };      // mỗi nhịp 0.5 giây

    Transform vis;
    SpriteRenderer glow, ring, ring2;
    float strikeTimer;

    public override void Tick(float dt, Arsenal a)
    {
        float r = (Evolved ? 3.4f : Radius[L]) * S.area;
        if (vis == null)
        {
            vis = Boot.New("Shock Field", a.transform).transform;
            glow = Art.Put(vis, "Glow", Art.Glow, new Color(0.45f, 0.75f, 1f, 0.25f), Vector2.zero, Vector2.one * 2f, 2);
            ring = Art.Put(vis, "Ring", Art.ThinRing, new Color(0.5f, 0.85f, 1f, 0.6f), Vector2.zero, Vector2.one * 2f, 3);
            ring2 = Art.Put(vis, "Ring 2", Art.ThinRing, new Color(0.5f, 0.85f, 1f, 0.3f), Vector2.zero, Vector2.one * 1.4f, 3);
        }
        Color main = Evolved ? new Color(0.75f, 0.5f, 1f) : new Color(0.5f, 0.85f, 1f);
        ring.color = new Color(main.r, main.g, main.b, 0.65f);
        ring2.color = new Color(main.r, main.g, main.b, Evolved ? 0.5f : 0.25f);
        vis.position = PP;
        float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.03f;
        vis.localScale = Vector3.one * r * pulse;
        ring.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 40f);
        ring2.transform.localScale = Vector3.one * (1.2f + Mathf.Sin(Time.time * 3f) * 0.25f);
        glow.color = Color.Lerp(glow.color, new Color(main.r, main.g, main.b, 0.22f), 4f * dt);

        if (Evolved)
        {
            // sét đánh ngẫu nhiên vào quái trong vùng
            strikeTimer -= dt;
            if (strikeTimer <= 0f)
            {
                strikeTimer = 0.33f * S.cooldown;
                var e = Director.RandomInRange(PP, r);
                if (e != null)
                {
                    Fx.Bolt(e.pos + new Vector2(Random.Range(-1f, 1f), 5f), e.pos, new Color(0.85f, 0.7f, 1f));
                    Fx.Sparks(e.pos, new Color(0.8f, 0.6f, 1f), 4);
                    Sfx.Play(Snd.Zap, 0.7f);
                    Director.Hit(e, 20f * S.damage, Vector2.zero, 0f);
                }
            }
        }

        timer -= dt;
        if (timer > 0f) return;
        timer = 0.5f;
        float dmg = (Evolved ? 12f : Dmg[L]) * S.damage;
        Director.Query(PP, r, found);
        foreach (var e in found)
        {
            if ((e.pos - PP).sqrMagnitude > (r + e.radius) * (r + e.radius)) continue;
            Director.Hit(e, dmg, (e.pos - PP).normalized, 1.5f);
            if (level >= 5) Director.Slow(e, 0.6f);
        }
        glow.color = new Color(main.r, main.g, main.b, 0.45f);
    }

    public override void Dispose() { if (vis != null) Object.Destroy(vis.gameObject); }
}
