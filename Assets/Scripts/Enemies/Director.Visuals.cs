using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  DIRECTOR.VISUALS.CS - vẽ hình con quái (phần 3 của class Director).
//  Mặc định: quái nhìn từ trên xuống vẽ bằng hình cơ bản (BuildAlien).
//  Tuỳ chọn: quái lắp ráp từ Kenney Monster Builder (bật trong RustfallSkin).
// =====================================================================
public partial class Director
{
    Enemy Build(EnemyType type)
    {
        var e = new Enemy { type = type };
        e.t = Boot.New(type.id, container).transform;
        e.visual = Boot.New("Visual", e.t).transform;
        Color c = type.color;
        Color dark = c * 0.6f; dark.a = 1f;
        Art.Put(e.t, "Shadow", Art.Circle, new Color(0, 0, 0, 0.3f), new Vector2(0f, -0.38f) * (type.radius / 0.42f),
                new Vector2(0.95f, 0.4f) * (type.radius / 0.42f), 6);
        var elite = Art.Put(e.t, "Elite", Art.Ring, new Color(1f, 0.8f, 0.25f, 0.9f), Vector2.zero, Vector2.one * type.radius * 2.6f, 7);
        elite.gameObject.SetActive(false);
        e.eliteMark = elite.gameObject;
        var v = e.visual;
        e.fxColor = c;

        // Bật "Use Monster Builder" trong Skin -> dùng quái lắp ráp (kiểu hoạt hình nhìn thẳng)
        var skin = UiKit.Skin;
        var look = skin != null ? skin.LookFor(type.id) : null;
        if (skin != null && skin.useMonsterBuilder && look != null && look.body != null)
        {
            BuildMonster(e, look, type);
            return e;
        }

        // Mặc định: sinh vật ngoài hành tinh NHÌN TỪ TRÊN XUỐNG, cùng phong cách với bản đồ
        BuildAlien(e, type, c);
        return e;
    }

    // =====================================================================
    //  Quái nhìn từ trên xuống (phong cách phẳng, viền tối, điểm sáng - giống ảnh Kenney trên bản đồ).
    //  Đầu quay theo trục +X; Move() xoay cả con theo hướng di chuyển và cho chân cử động.
    // =====================================================================
    static void BuildAlien(Enemy e, EnemyType type, Color c)
    {
        var v = e.visual;
        e.topDown = true;
        e.legs.Clear();
        Color outline = c * 0.42f; outline.a = 1f;
        Color dark = c * 0.62f; dark.a = 1f;
        Color light = Color.Lerp(c, Color.white, 0.38f);
        Color shine = new Color(1f, 1f, 1f, 0.28f);
        Color eyeCol = new Color(1f, 0.28f, 0.2f);
        float s = type.radius / 0.34f;                 // tỉ lệ theo bán kính (bò sát = 1)

        System.Func<string, Sprite, Color, Vector2, Vector2, int, float, SpriteRenderer> P =
            (n, sp, col, pos, sc, order, rot) => Art.Put(v, n, sp, col, pos * s, sc * s, order, rot);

        System.Action<Vector2, Vector2, float> Leg = (pos, size, rot) =>
        {
            var l = P("Leg", Art.Square, outline, pos, size, 6, rot);
            e.legs.Add(l.transform);
            e.legBase.Add(rot);
        };

        switch (type.look)
        {
            case 0: // BÒ SÁT: bọ giáp tím, mai tách đôi, 6 chân, càng hàm
                for (int i = 0; i < 3; i++)
                {
                    float x = -0.14f + i * 0.14f;
                    float splay = (i - 1) * 25f;          // chân trước xoè về trước, chân sau xoè về sau
                    Leg(new Vector2(x, 0.21f), new Vector2(0.05f, 0.3f), -splay);
                    Leg(new Vector2(x, -0.21f), new Vector2(0.05f, 0.3f), splay);
                }
                P("Outline", Art.Circle, outline, Vector2.zero, new Vector2(0.64f, 0.5f), 7, 0f);
                e.body = P("Shell", Art.Circle, c, new Vector2(-0.02f, 0f), new Vector2(0.56f, 0.43f), 8, 0f);
                P("Split", Art.Square, outline, new Vector2(-0.06f, 0f), new Vector2(0.42f, 0.025f), 9, 0f);
                P("Shine L", Art.Circle, shine, new Vector2(-0.1f, 0.09f), new Vector2(0.22f, 0.08f), 9, 0f);
                P("Head", Art.Circle, dark, new Vector2(0.27f, 0f), new Vector2(0.2f, 0.22f), 9, 0f);
                P("Jaw L", Art.Triangle, light, new Vector2(0.38f, 0.06f), new Vector2(0.07f, 0.12f), 9, -110f);
                P("Jaw R", Art.Triangle, light, new Vector2(0.38f, -0.06f), new Vector2(0.07f, 0.12f), 9, -70f);
                P("Eye Glow", Art.Glow, new Color(1f, 0.3f, 0.2f, 0.55f), new Vector2(0.31f, 0f), new Vector2(0.22f, 0.22f), 10, 0f);
                P("Eye L", Art.Circle, eyeCol, new Vector2(0.31f, 0.05f), Vector2.one * 0.05f, 10, 0f);
                P("Eye R", Art.Circle, eyeCol, new Vector2(0.31f, -0.05f), Vector2.one * 0.05f, 10, 0f);
                break;

            case 1: // CHẠY NHANH: sinh vật hình mũi tên, 4 chân dài, gai đầu, đuôi nhọn, 1 mắt
                Leg(new Vector2(0.08f, 0.16f), new Vector2(0.04f, 0.42f), 35f);
                Leg(new Vector2(0.08f, -0.16f), new Vector2(0.04f, 0.42f), -35f);
                Leg(new Vector2(-0.1f, 0.16f), new Vector2(0.04f, 0.4f), -30f);
                Leg(new Vector2(-0.1f, -0.16f), new Vector2(0.04f, 0.4f), 30f);
                P("Tail", Art.Triangle, dark, new Vector2(-0.34f, 0f), new Vector2(0.12f, 0.24f), 7, 90f);
                P("Outline", Art.Diamond, outline, Vector2.zero, new Vector2(0.7f, 0.36f), 7, 0f);
                e.body = P("Body", Art.Diamond, c, Vector2.zero, new Vector2(0.62f, 0.29f), 8, 0f);
                P("Ridge", Art.Diamond, dark, new Vector2(-0.04f, 0f), new Vector2(0.4f, 0.08f), 9, 0f);
                P("Shine", Art.Diamond, shine, new Vector2(0.02f, 0.05f), new Vector2(0.3f, 0.06f), 9, 0f);
                P("Spike", Art.Triangle, light, new Vector2(0.36f, 0f), new Vector2(0.13f, 0.2f), 9, -90f);
                P("Eye Glow", Art.Glow, new Color(1f, 0.75f, 0.2f, 0.6f), new Vector2(0.18f, 0f), new Vector2(0.24f, 0.24f), 10, 0f);
                P("Eye", Art.Circle, new Color(1f, 0.8f, 0.25f), new Vector2(0.18f, 0f), Vector2.one * 0.08f, 10, 0f);
                P("Pupil", Art.Square, Color.black, new Vector2(0.18f, 0f), new Vector2(0.016f, 0.06f), 10, 0f);
                break;

            case 2: // TO XÁC: giáp xác lớn, mai nhiều lớp, sừng ngà, gai lưng, đốm phát quang
                Leg(new Vector2(0.32f, 0.62f), new Vector2(0.14f, 0.36f), 20f);
                Leg(new Vector2(0.32f, -0.62f), new Vector2(0.14f, 0.36f), -20f);
                Leg(new Vector2(-0.3f, 0.62f), new Vector2(0.14f, 0.36f), -20f);
                Leg(new Vector2(-0.3f, -0.62f), new Vector2(0.14f, 0.36f), 20f);
                for (int i = 0; i < 5; i++)
                {
                    float a = 140f + i * 20f;
                    Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                    P("Back Spike", Art.Triangle, outline, d * 0.72f, new Vector2(0.18f, 0.24f), 7, a - 90f);
                }
                P("Outline", Art.Circle, outline, Vector2.zero, new Vector2(1.5f, 1.4f), 7, 0f);
                e.body = P("Shell", Art.Circle, c, Vector2.zero, new Vector2(1.38f, 1.28f), 8, 0f);
                P("Plate 1", Art.Circle, dark, new Vector2(-0.12f, 0f), new Vector2(0.95f, 0.9f), 9, 0f);
                P("Plate 2", Art.Circle, c, new Vector2(-0.16f, 0f), new Vector2(0.72f, 0.66f), 9, 0f);
                P("Seam", Art.Square, outline, new Vector2(-0.14f, 0f), new Vector2(0.9f, 0.04f), 9, 0f);
                P("Shine", Art.Circle, shine, new Vector2(-0.2f, 0.3f), new Vector2(0.55f, 0.18f), 9, 0f);
                for (int i = 0; i < 3; i++)
                    P("Glow Spot", Art.Glow, new Color(0.7f, 1f, 0.45f, 0.7f), new Vector2(-0.42f + i * 0.14f, (i - 1) * 0.28f), Vector2.one * 0.18f, 10, 0f);
                P("Head", Art.Circle, dark, new Vector2(0.56f, 0f), new Vector2(0.42f, 0.5f), 9, 0f);
                P("Horn L", Art.Triangle, new Color(0.88f, 0.82f, 0.68f), new Vector2(0.74f, 0.2f), new Vector2(0.16f, 0.36f), 10, -110f);
                P("Horn R", Art.Triangle, new Color(0.88f, 0.82f, 0.68f), new Vector2(0.74f, -0.2f), new Vector2(0.16f, 0.36f), 10, -70f);
                P("Eye Glow", Art.Glow, new Color(1f, 0.3f, 0.2f, 0.55f), new Vector2(0.62f, 0f), new Vector2(0.42f, 0.42f), 10, 0f);
                P("Eye L", Art.Circle, eyeCol, new Vector2(0.62f, 0.1f), Vector2.one * 0.09f, 11, 0f);
                P("Eye R", Art.Circle, eyeCol, new Vector2(0.62f, -0.1f), Vector2.one * 0.09f, 11, 0f);
                break;

            case 3: // PHUN AXIT: túi khí phồng màu vàng xanh, vòi phun phía trước, 4 chân ngắn
                Leg(new Vector2(0.1f, 0.22f), new Vector2(0.05f, 0.22f), -20f);
                Leg(new Vector2(0.1f, -0.22f), new Vector2(0.05f, 0.22f), 20f);
                Leg(new Vector2(-0.12f, 0.22f), new Vector2(0.05f, 0.22f), 20f);
                Leg(new Vector2(-0.12f, -0.22f), new Vector2(0.05f, 0.22f), -20f);
                P("Outline", Art.Circle, outline, new Vector2(-0.04f, 0f), new Vector2(0.62f, 0.56f), 7, 0f);
                e.body = P("Sac", Art.Circle, c, new Vector2(-0.04f, 0f), new Vector2(0.55f, 0.49f), 8, 0f);
                P("Sac Glow", Art.Glow, new Color(0.8f, 1f, 0.3f, 0.5f), new Vector2(-0.08f, 0f), new Vector2(0.42f, 0.38f), 9, 0f);
                P("Spot 1", Art.Circle, dark, new Vector2(-0.16f, 0.1f), Vector2.one * 0.08f, 9, 0f);
                P("Spot 2", Art.Circle, dark, new Vector2(-0.2f, -0.08f), Vector2.one * 0.06f, 9, 0f);
                P("Shine", Art.Circle, shine, new Vector2(-0.1f, 0.12f), new Vector2(0.2f, 0.08f), 9, 0f);
                P("Nozzle", Art.Square, outline, new Vector2(0.27f, 0f), new Vector2(0.16f, 0.1f), 9, 0f);
                P("Nozzle Tip", Art.Circle, new Color(0.8f, 1f, 0.4f), new Vector2(0.35f, 0f), Vector2.one * 0.07f, 10, 0f);
                P("Eye", Art.Circle, eyeCol, new Vector2(0.16f, 0f), Vector2.one * 0.06f, 10, 0f);
                break;

            case 4: // TỰ NỔ: bọ cam có lõi phát sáng, vỏ nứt, 4 chân nhỏ
                Leg(new Vector2(0.08f, 0.2f), new Vector2(0.045f, 0.22f), -25f);
                Leg(new Vector2(0.08f, -0.2f), new Vector2(0.045f, 0.22f), 25f);
                Leg(new Vector2(-0.1f, 0.2f), new Vector2(0.045f, 0.22f), 25f);
                Leg(new Vector2(-0.1f, -0.2f), new Vector2(0.045f, 0.22f), -25f);
                P("Outline", Art.Circle, outline, Vector2.zero, new Vector2(0.58f, 0.54f), 7, 0f);
                e.body = P("Shell", Art.Circle, c, Vector2.zero, new Vector2(0.51f, 0.47f), 8, 0f);
                P("Core Glow", Art.Glow, new Color(1f, 0.85f, 0.3f, 0.9f), Vector2.zero, new Vector2(0.5f, 0.5f), 9, 0f);
                P("Core", Art.Circle, new Color(1f, 0.95f, 0.6f), Vector2.zero, Vector2.one * 0.14f, 9, 0f);
                P("Crack 1", Art.Square, outline, new Vector2(-0.08f, 0.08f), new Vector2(0.2f, 0.025f), 9, 40f);
                P("Crack 2", Art.Square, outline, new Vector2(-0.06f, -0.1f), new Vector2(0.18f, 0.025f), 9, -35f);
                P("Eye L", Art.Circle, Color.black, new Vector2(0.2f, 0.06f), Vector2.one * 0.05f, 10, 0f);
                P("Eye R", Art.Circle, Color.black, new Vector2(0.2f, -0.06f), Vector2.one * 0.05f, 10, 0f);
                break;

            default: // TRÙM MẸ BẦY: bụng trứng phát sáng, ngực giáp, vương miện gai, 6 chân dài
                for (int i = 0; i < 3; i++)
                {
                    float x = 0.02f + i * 0.1f;
                    float splay = (i - 1) * 28f;
                    Leg(new Vector2(x, 0.2f), new Vector2(0.035f, 0.3f), -splay);
                    Leg(new Vector2(x, -0.2f), new Vector2(0.035f, 0.3f), splay);
                }
                P("Abdomen Outline", Art.Circle, outline, new Vector2(-0.18f, 0f), new Vector2(0.5f, 0.4f), 7, 0f);
                P("Abdomen", Art.Circle, dark, new Vector2(-0.18f, 0f), new Vector2(0.45f, 0.35f), 8, 0f);
                for (int i = 0; i < 4; i++)
                    P("Egg Glow", Art.Glow, new Color(1f, 0.45f, 0.8f, 0.8f), new Vector2(-0.28f + (i % 2) * 0.1f, (i / 2 - 0.5f) * 0.14f), Vector2.one * 0.1f, 9, 0f);
                P("Thorax Outline", Art.Circle, outline, new Vector2(0.08f, 0f), new Vector2(0.3f, 0.3f), 8, 0f);
                e.body = P("Thorax", Art.Circle, c, new Vector2(0.08f, 0f), new Vector2(0.26f, 0.26f), 9, 0f);
                P("Shine", Art.Circle, shine, new Vector2(0.05f, 0.05f), new Vector2(0.12f, 0.05f), 10, 0f);
                P("Head", Art.Circle, dark, new Vector2(0.24f, 0f), new Vector2(0.15f, 0.17f), 10, 0f);
                for (int i = -2; i <= 2; i++)
                    P("Crown", Art.Triangle, new Color(1f, 0.75f, 0.9f), new Vector2(0.27f, i * 0.035f), new Vector2(0.04f, 0.09f), 11, -90f + i * 18f);
                for (int i = 0; i < 4; i++)
                    P("Eye", Art.Circle, eyeCol, new Vector2(0.28f, (i - 1.5f) * 0.03f), Vector2.one * 0.025f, 11, 0f);
                break;
        }
        e.baseColor = c;
        e.fxColor = c;
    }

    // Lắp quái: thân ở giữa, chân dưới, tay hai bên, mắt + miệng trên thân, sừng trên đầu.
    // Bộ phận trắng được nhuộm theo bảng màu của game (tay chân tối hơn thân),
    // có viền tối bao quanh + quầng sáng dưới chân để hoà vào bản đồ.
    static void BuildMonster(Enemy e, RustfallSkin.MonsterLook look, EnemyType type)
    {
        var v = e.visual;
        float target = type.radius * 2.3f * look.size;                 // chiều cao thân (đơn vị bản đồ)
        Vector2 bs = look.body.bounds.size;
        float k = target / Mathf.Max(bs.x, bs.y);                      // hệ số chung cho mọi bộ phận
        float w = bs.x * k, h = bs.y * k;
        Color tint = look.tint;
        Color limb = tint * 0.6f; limb.a = 1f;
        Color outline = new Color(0.05f, 0.03f, 0.07f, 0.9f);

        // quầng sáng màu dưới chân
        Art.Put(v, "Aura", Art.Glow, new Color(tint.r, tint.g, tint.b, 0.32f), new Vector2(0f, -h * 0.25f), new Vector2(w * 2.2f, h * 1.3f), 4);

        System.Func<Sprite, Vector2, int, bool, Color, SpriteRenderer> part = (s, pos, order, flip, col) =>
        {
            if (look.outline)
            {
                var o = Art.Put(v, s.name + " Outline", s, outline, pos, Vector2.one * k * 1.14f, 5);
                o.flipX = flip;
            }
            var sr = Art.Put(v, s.name, s, col, pos, Vector2.one * k, order);
            sr.flipX = flip;
            return sr;
        };

        if (look.leg != null)
        {
            float lh = look.leg.bounds.size.y * k;
            part(look.leg, new Vector2(-w * 0.22f, -h * 0.38f - lh * 0.3f), 6, true, limb);
            part(look.leg, new Vector2(w * 0.22f, -h * 0.38f - lh * 0.3f), 6, false, limb);
        }
        if (look.arm != null)
        {
            float ah = look.arm.bounds.size.y * k;
            part(look.arm, new Vector2(-w * 0.48f, -h * 0.05f - ah * 0.15f), 7, true, limb);
            part(look.arm, new Vector2(w * 0.48f, -h * 0.05f - ah * 0.15f), 7, false, limb);
        }
        if (look.detail != null)
        {
            part(look.detail, new Vector2(-w * 0.26f, h * 0.48f), 7, true, limb);
            part(look.detail, new Vector2(w * 0.26f, h * 0.48f), 7, false, limb);
        }
        e.body = part(look.body, Vector2.zero, 8, false, tint);
        if (look.eye != null)
        {
            int n = Mathf.Clamp(look.eyes, 1, 3);
            float eyeK = k * (n == 1 ? 1.25f : 1f) * look.eyeScale;
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0f : (i - (n - 1) * 0.5f) * w * 0.32f;
                Vector2 at = new Vector2(x, h * 0.12f);
                // mắt phát sáng nhẹ cho cảm giác thù địch
                Art.Put(v, "Eye Glow", Art.Glow, new Color(1f, 0.35f, 0.25f, 0.5f), at, Vector2.one * eyeK * 1.5f, 9);
                var eye = Art.Put(v, "Eye", look.eye, Color.white, at, Vector2.one * eyeK, 10);
                eye.flipX = i == 0 && n > 1;
            }
        }
        if (look.mouth != null) Art.Put(v, look.mouth.name, look.mouth, Color.white, new Vector2(0f, -h * 0.17f), Vector2.one * k, 10);
        e.baseColor = tint;
        e.fxColor = tint;
        e.monster = true;
    }
    static void Eye(Transform v, Vector2 at, float size)
    {
        Art.Put(v, "Eye", Art.Circle, Color.white, at, Vector2.one * size, 9);
        Art.Put(v, "Pupil", Art.Circle, new Color(0.1f, 0.05f, 0.15f), at + new Vector2(0f, -0.02f), Vector2.one * size * 0.5f, 10);
    }
}
