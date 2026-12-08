using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  DIRECTOR.AI.CS - hành vi của quái (phần 2 của class Director).
//  - Move(): đuổi theo robot, đẩy nhau ra, chạm robot thì gây sát thương.
//  - Hành vi riêng theo EnemyType.ai: 1 phun axit, 2 tự nổ, 3 trùm.
//  - Skills(): chiêu của quái to xác / tinh anh / trùm - LUÔN có cảnh báo trước để người chơi né.
//  - Shoot() / UpdateShots(): đạn của quái.
// =====================================================================
public partial class Director
{
    // =====================================================================
    //  Di chuyển + đẩy nhau + chạm robot
    // =====================================================================
    void Move(float dt)
    {
        var pl = Player.Instance;
        Vector2 pp = pl.transform.position;
        float decay = Mathf.Exp(-9f * dt);
        for (int i = 0; i < Alive.Count; i++)
        {
            var e = Alive[i];
            Vector2 to = pp - e.pos;
            float d = to.magnitude;
            Vector2 dir = d > 0.001f ? to / d : Vector2.zero;

            // Lõi Huyền Thoại "Ngưng Đọng Thời Gian": quái thường đứng im, không gây sát thương
            if (Legendary.FreezeT > 0f && !e.boss)
            {
                e.body.color = Color.Lerp(e.baseColor, new Color(0.55f, 0.85f, 1f), 0.75f);
                continue;
            }

            float dps;
            float slow = World.HazardAt(e.pos, out dps);
            if (e.slowT > 0f) { slow *= 0.65f; e.slowT -= dt; }
            // ---- hành vi riêng từng loại ----
            Vector2 moveDir = dir;
            float spd = e.type.speed;
            switch (e.type.ai)
            {
                case 1: // PHUN AXIT: giữ khoảng cách 5-7.5 ô, đi vòng, bắn cầu axit
                    if (d < 5f) moveDir = -dir * 0.6f;
                    else if (d < 7.5f) moveDir = new Vector2(-dir.y, dir.x) * 0.5f;
                    e.aiT -= dt;
                    if (e.aiT <= 0f && d < 10f) { e.aiT = 2.3f; Shoot(e.pos + dir * e.radius, dir, 5.5f, e.damage); }
                    break;
                case 2: // TỰ NỔ: lao tới, sát robot thì đứng lại nhấp nháy rồi nổ
                    if (e.aiState == 0)
                    {
                        if (d < 1.9f) { e.aiState = 1; e.aiT = 0.75f; Warn(e, true); }
                    }
                    else
                    {
                        moveDir = Vector2.zero;
                        e.aiT -= dt;
                        float k = 1f - Mathf.Clamp01(e.aiT / 0.75f);
                        e.warn.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, BomberRadius * 2f, k) / e.t.localScale.x;
                        e.warn.color = new Color(1f, 0.25f, 0.15f, 0.35f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 30f)));
                        e.flash = Mathf.Repeat(Time.time * 8f, 1f) < 0.5f ? 0.05f : 0f;
                        if (e.aiT <= 0f) { boomQueue.Add(e); }
                    }
                    break;
                case 3: // TRÙM: triệu hồi đàn con + lao húc có cảnh báo
                    e.aiT -= dt;
                    if (e.aiT <= 0f)
                    {
                        e.aiT = 7f;
                        Fx.Ring(e.pos, 0.5f, 3.5f, new Color(0.9f, 0.4f, 0.8f, 0.9f), 0.5f);
                        for (int s2 = 0; s2 < 5 && Alive.Count < MaxAlive; s2++)
                            Create(Crawler, e.pos + Random.insideUnitCircle * 2.2f, false);
                    }
                    if (e.aiState == 0)
                    {
                        e.aiT2 -= dt;
                        if (e.aiT2 <= 0f && d < 13f && e.skState == 0) { e.aiState = 1; e.aiT2 = 0.9f; e.aiDir = dir; Warn(e, false); }
                    }
                    else if (e.aiState == 1)
                    {
                        moveDir = Vector2.zero;
                        e.aiT2 -= dt;
                        e.warn.color = new Color(1f, 0.2f, 0.2f, 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 20f)));
                        if (e.aiT2 <= 0f) { e.aiState = 2; e.aiT2 = 0.6f; e.warn.gameObject.SetActive(false); Sfx.Play(Snd.Missile); World.Shake(0.15f); }
                    }
                    else
                    {
                        moveDir = e.aiDir;
                        spd = 11f;
                        e.aiT2 -= dt;
                        if (e.aiT2 <= 0f) { e.aiState = 0; e.aiT2 = Random.Range(5f, 7f); }
                    }
                    break;
            }
            if (e.elite || e.boss || e.type == Brute) Skills(e, d, dir, pp, ref moveDir, ref spd, dt);
            Vector2 step = moveDir * spd * slow * dt;

            // đẩy nhau ra để bầy quái không chồng lên một chỗ
            Vector2 sep = Vector2.zero;
            Query(e.pos, e.radius * 2f, tmp);
            for (int k = 0; k < tmp.Count; k++)
            {
                var o = tmp[k];
                if (o == e) continue;
                Vector2 diff = e.pos - o.pos;
                float dd = diff.magnitude, min = e.radius + o.radius;
                if (dd < min && dd > 0.0001f) sep += diff / dd * (min - dd);
            }

            e.pos += step + sep * 0.45f + e.knock * dt;
            e.knock *= decay;
            e.pos = World.Resolve(e.pos, e.radius);
            e.t.position = e.pos;

            if (e.topDown)
            {
                // quay đầu theo hướng đi + chân bước luân phiên
                Vector2 face = ((e.type.ai == 3 && e.aiState > 0) || (e.skState > 0 && e.skMove == SkCharge)) ? e.aiDir : dir;
                float want = Mathf.Atan2(face.y, face.x) * Mathf.Rad2Deg;
                float curA = e.visual.localEulerAngles.z;
                e.visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.MoveTowardsAngle(curA, want, 360f * dt));
                float phase = (Time.time + i * 0.37f) * (8f + e.type.speed * 3f);
                for (int l = 0; l < e.legs.Count; l++)
                    e.legs[l].localRotation = Quaternion.Euler(0f, 0f, e.legBase[l] + Mathf.Sin(phase + l * Mathf.PI) * 14f);
                float breathe = 1f + Mathf.Sin(phase * 0.5f) * 0.03f;
                e.visual.localScale = new Vector3(breathe, breathe, 1f);
            }
            else
            {
                // nhìn về phía robot + nhún nhảy
                float sx = dir.x < 0f ? -1f : 1f;
                float bob = 1f + Mathf.Sin((Time.time + i * 0.37f) * 10f) * 0.05f;
                e.visual.localScale = new Vector3(sx * bob, 2f - bob, 1f);
            }

            if (e.flash > 0f) { e.flash -= dt; e.body.color = e.monster ? new Color(1f, 0.45f, 0.45f) : Color.white; }
            else e.body.color = e.baseColor;

            if (e.type.ai != 2 && d < e.radius + pl.Radius && pl.Hurt(e.damage) && pl.S.thorns > 0f)
            {
                // Giáp Gai Điện: phản sát thương + tia điện nhỏ
                Fx.Bolt(pp, e.pos, new Color(1f, 0.85f, 0.4f));
                Hit(e, pl.S.thorns * pl.S.damage, -dir, 6f);
            }
        }

        // quái tự nổ: xử lý sau vòng lặp để không làm hỏng danh sách đang duyệt
        for (int b = 0; b < boomQueue.Count; b++) Detonate(boomQueue[b]);
        boomQueue.Clear();
    }

    const float BomberRadius = 1.9f;
    readonly List<Enemy> boomQueue = new List<Enemy>();

    // Vòng cảnh báo (tự nổ) hoặc vạch cảnh báo hướng lao (trùm)
    static void Warn(Enemy e, bool ring)
    {
        if (e.warn == null)
            e.warn = Art.Put(e.t, "Warn", ring ? Art.Ring : Art.Square, new Color(1f, 0.25f, 0.2f, 0.5f), Vector2.zero, Vector2.one, 5);
        e.warn.gameObject.SetActive(true);
        e.warn.sprite = ring ? Art.Ring : Art.Square;     // tinh anh dùng cả vòng lẫn vạch
        if (ring)
        {
            e.warn.transform.localPosition = Vector3.zero;
            e.warn.transform.localRotation = Quaternion.identity;
        }
        else
        {
            float len = 9f;
            e.warn.transform.localPosition = (Vector3)(e.aiDir * len * 0.5f) / e.t.localScale.x;
            e.warn.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(e.aiDir.y, e.aiDir.x) * Mathf.Rad2Deg);
            e.warn.transform.localScale = new Vector3(len, e.radius * 1.6f, 1f) / e.t.localScale.x;
        }
    }

    // =====================================================================
    //  CHIÊU ĐẶC BIỆT - mọi chiêu đều có cảnh báo trước để người chơi kịp né
    //   - To xác thường: ĐẬP ĐẤT khi robot ở gần (vòng cam lớn dần rồi nổ).
    //   - Tinh anh: xoay vòng 4 chiêu: VÒNG ĐẠN NỔ TUNG, XOẮN ỐC, LAO HÚC, ĐẬP ĐẤT.
    //   - Trùm: thêm VÒNG ĐẠN 3 lớp và XOẮN ỐC 4 nhánh (ngoài triệu hồi + lao húc).
    // =====================================================================
    const int SkNova = 0, SkSpiral = 1, SkCharge = 2, SkSlam = 3;

    static float SlamR(Enemy e) { return e.elite ? 3.2f : 2.3f; }
    static float WindUp(int move) { return move == SkSlam ? 0.9f : move == SkCharge ? 0.8f : 0.75f; }
    static Vector2 Ang(float deg) { float r = deg * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(r), Mathf.Sin(r)); }

    void Skills(Enemy e, float d, Vector2 dir, Vector2 pp, ref Vector2 moveDir, ref float spd, float dt)
    {
        if (e.boss && e.aiState != 0) return;          // trùm đang lao húc -> chờ
        switch (e.skState)
        {
            case 0:
            {
                e.skT -= dt;
                if (e.skT > 0f || d > 11f) return;
                if (!e.elite && !e.boss)
                {
                    if (d > 3.4f) { e.skT = 0.4f; return; }   // to xác thường chỉ đập khi robot lại gần
                    e.skMove = SkSlam;
                }
                else
                {
                    e.skMove = Random.Range(0, e.boss ? 2 : 3);                       // trùm: vòng đạn / xoắn ốc
                    if (e.elite && d < 3.8f && Random.value < 0.55f) e.skMove = SkSlam;  // tinh anh: gần thì hay đập đất
                }
                e.skState = 1;
                e.skT2 = WindUp(e.skMove);
                if (e.skMove == SkCharge) { e.aiDir = dir; Warn(e, false); }
                else Warn(e, true);
                Sfx.Play(Snd.Block, 0.5f);
                break;
            }
            case 1: // gồng chiêu: đứng yên + cảnh báo nhấp nháy
            {
                moveDir = Vector2.zero;
                e.skT2 -= dt;
                float k = 1f - Mathf.Clamp01(e.skT2 / WindUp(e.skMove));
                float blink = Mathf.Abs(Mathf.Sin(Time.time * 22f));
                float inv = 1f / e.t.localScale.x;
                if (e.skMove == SkSlam)
                {
                    e.warn.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, SlamR(e) * 2f, k) * inv;
                    e.warn.color = new Color(1f, 0.5f, 0.15f, 0.3f + 0.45f * blink);
                }
                else if (e.skMove == SkCharge)
                {
                    e.warn.color = new Color(1f, 0.2f, 0.2f, 0.25f + 0.4f * blink);
                }
                else
                {
                    e.warn.transform.localScale = Vector3.one * (e.radius * 2.4f + k * 1.4f) * inv;
                    e.warn.color = new Color(1f, 0.3f, 0.85f, 0.3f + 0.5f * blink);
                }
                if (blink > 0.8f) e.flash = 0.04f;
                if (e.skT2 <= 0f) StartSkill(e, pp);
                break;
            }
            default: // đang tung chiêu
            {
                e.skT2 -= dt;
                e.skFire -= dt;
                if (e.skMove == SkSpiral)
                {
                    moveDir = Vector2.zero;
                    if (e.skFire <= 0f)
                    {
                        e.skFire = e.boss ? 0.075f : 0.11f;
                        int arms = e.boss ? 4 : 3;
                        for (int a = 0; a < arms; a++)
                        {
                            Vector2 v = Ang(e.skAng + a * 360f / arms);
                            Shoot(e.pos + v * e.radius, v, 4.3f, e.damage * 0.5f, 1);
                        }
                        e.skAng += 12f;
                    }
                }
                else if (e.skMove == SkNova)
                {
                    moveDir = Vector2.zero;
                    int waves = e.boss ? 3 : 2;
                    if (e.skFire <= 0f && e.skWave < waves)
                    {
                        int n = e.boss ? 22 : 14;
                        float off = e.skAng + e.skWave * 180f / n;     // lớp sau lệch nửa khe -> phải lách qua
                        for (int b = 0; b < n; b++)
                        {
                            Vector2 v = Ang(off + b * 360f / n);
                            Shoot(e.pos + v * e.radius, v, 4.8f, e.damage * 0.55f, 1);
                        }
                        Fx.Ring(e.pos, e.radius, e.radius * 2.5f, new Color(1f, 0.35f, 0.85f, 0.9f), 0.3f);
                        e.skWave++;
                        e.skFire = 0.38f;
                    }
                }
                else if (e.skMove == SkCharge)
                {
                    moveDir = e.aiDir;
                    spd = 9.5f;
                }
                else moveDir = Vector2.zero;       // khựng lại sau cú đập đất

                if (e.skT2 <= 0f)
                {
                    e.skState = 0;
                    e.skT = e.boss ? Random.Range(4.5f, 6.5f) : e.elite ? Random.Range(3.2f, 5f) : Random.Range(5f, 7f);
                }
                break;
            }
        }
    }

    void StartSkill(Enemy e, Vector2 pp)
    {
        e.skState = 2; e.skFire = 0f; e.skWave = 0;
        if (e.warn != null) e.warn.gameObject.SetActive(false);
        switch (e.skMove)
        {
            case SkSlam:
            {
                float r = SlamR(e);
                Fx.Ring(e.pos, 0.3f, r, new Color(1f, 0.6f, 0.25f, 0.95f), 0.35f);
                Fx.Burst(e.pos, new Color(1f, 0.6f, 0.25f), r * 1.4f);
                Fx.Sparks(e.pos, new Color(0.8f, 0.6f, 0.35f), 12);
                World.Shake(e.elite ? 0.35f : 0.18f);
                Sfx.Play(Snd.Explode, 0.8f);
                var pl = Player.Instance;
                if (pl != null && (pp - e.pos).magnitude < r + pl.Radius) pl.Hurt(e.damage * 1.3f);
                e.skT2 = 0.3f;
                break;
            }
            case SkNova:
                e.skAng = Random.Range(0f, 360f);
                e.skT2 = e.boss ? 0.95f : 0.55f;
                Sfx.Play(Snd.Zap);
                break;
            case SkSpiral:
                e.skAng = Random.Range(0f, 360f);
                e.skT2 = e.boss ? 3.2f : 2.4f;
                Sfx.Play(Snd.Zap);
                break;
            case SkCharge:
                e.skT2 = 0.55f;
                Sfx.Play(Snd.Missile);
                World.Shake(0.12f);
                break;
        }
    }

    void Detonate(Enemy e)
    {
        if (!e.alive) return;
        var pl = Player.Instance;
        Fx.Boom(e.pos, BomberRadius);
        Fx.Sparks(e.pos, new Color(1f, 0.6f, 0.2f), 10);
        World.Shake(0.25f);
        Sfx.Play(Snd.Explode);
        if (pl != null && (e.pos - (Vector2)pl.transform.position).magnitude < BomberRadius + pl.Radius) pl.Hurt(e.damage);
        // nổ trúng cả quái xung quanh
        Query(e.pos, BomberRadius, tmp);
        foreach (var o in tmp)
            if (o != e && (o.pos - e.pos).sqrMagnitude < BomberRadius * BomberRadius) Hit(o, 25f, (o.pos - e.pos).normalized, 6f);
        if (e.warn != null) e.warn.gameObject.SetActive(false);
        Kill(e);
    }

    // =====================================================================
    //  Đạn axit của quái
    // =====================================================================
    // style 0: cầu axit xanh (quái phun axit) | 1: đạn năng lượng hồng (tinh anh / trùm)
    void Shoot(Vector2 from, Vector2 dir, float speed, float dmg, int style = 0)
    {
        Shot s = shotPool.Count > 0 ? shotPool.Pop() : null;
        if (s == null)
        {
            s = new Shot { t = Boot.New("EnemyShot", container).transform };
            s.glow = Art.Put(s.t, "Glow", Art.Glow, Color.white, Vector2.zero, Vector2.one * 0.75f, 26);
            s.core = Art.Put(s.t, "Core", Art.Circle, Color.white, Vector2.zero, Vector2.one * 0.24f, 27);
        }
        bool pink = style == 1;
        s.glow.color = pink ? new Color(1f, 0.25f, 0.7f, 0.65f) : new Color(0.6f, 1f, 0.25f, 0.6f);
        s.core.color = pink ? new Color(1f, 0.8f, 0.95f) : new Color(0.8f, 1f, 0.4f);
        s.size = pink ? 0.22f : 0.18f;
        s.t.localScale = Vector3.one * (pink ? 1.15f : 1f);
        s.pos = from; s.vel = dir * speed; s.dmg = dmg; s.life = pink ? 4f : 3f;
        s.t.position = from;
        s.t.gameObject.SetActive(true);
        shots.Add(s);
        Sfx.Play(Snd.Zap, 0.4f);
    }

    void UpdateShots(float dt)
    {
        var pl = Player.Instance;
        Vector2 pp = pl.transform.position;
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var s = shots[i];
            s.pos += s.vel * dt;
            s.life -= dt;
            s.t.position = s.pos;
            bool dead = s.life <= 0f || !World.IsFree(s.pos, 0.05f);
            if (!dead && (s.pos - pp).sqrMagnitude < (pl.Radius + s.size) * (pl.Radius + s.size))
            {
                pl.Hurt(s.dmg);
                dead = true;
            }
            if (dead)
            {
                Fx.Burst(s.pos, s.core.color, 0.8f);
                s.t.gameObject.SetActive(false);
                shotPool.Push(s);
                shots.RemoveAt(i);
            }
        }
    }
}
