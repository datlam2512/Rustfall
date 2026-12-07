using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  UPGRADES.CS - danh sách thẻ nâng cấp + luật chọn thẻ.
//
//  Giới hạn (tham khảo dòng game "survivors": Vampire Survivors 6+6 ô,
//  Brotato 6 vũ khí, 20 Minutes Till Dawn ít ô nhưng mạnh):
//    - Tối đa 4 VŨ KHÍ và 4 NÂNG CẤP PHỤ cùng lúc.
//    - Mỗi món tối đa cấp 5  ->  cả trận tối đa 40 lần nâng.
//    - Hết ô thì chỉ còn nâng món đang có; nâng hết thì ra thẻ thưởng
//      (Sửa chữa / Thùng phế liệu) để lên cấp vẫn có ích.
//  Robot "tiến hoá" theo tổng cấp nâng: Mini -> Trinh sát -> Chiến binh -> Cỗ máy chiến tranh.
// =====================================================================

public enum UpKind { Weapon, Passive, Bonus }

// Một mảnh của icon (vẽ bằng hình cơ bản, màu kem giống thẻ trong ảnh mẫu)
public struct IconPart
{
    public int shape;          // 0 vuông, 1 tròn, 2 thoi, 3 tam giác, 4 vòng, 5 vòng mảnh, 6 quầng sáng
    public Vector2 pos, size;  // trong khung 100 x 100
    public float rot;
    public bool cut;           // true = màu nền (khoét lỗ)
    public float alpha;
    public IconPart(int shape, float x, float y, float w, float h, float rot = 0f, bool cut = false, float alpha = 1f)
    { this.shape = shape; pos = new Vector2(x, y); size = new Vector2(w, h); this.rot = rot; this.cut = cut; this.alpha = alpha; }

    public static Sprite SpriteOf(int shape)
    {
        switch (shape)
        {
            case 1: return Art.Circle;
            case 2: return Art.Diamond;
            case 3: return Art.Triangle;
            case 4: return Art.Ring;
            case 5: return Art.ThinRing;
            case 6: return Art.Glow;
            default: return Art.Square;
        }
    }
}

public class UpgradeDef
{
    public string id;
    public UpKind kind;
    public int maxLevel = 5;
    public float weight = 1f;
    public System.Func<string> name;
    public System.Func<int, string> desc;     // mô tả khi lên cấp n (1 = nhận mới)
    public System.Action<int> apply;          // nâng cấp phụ / thẻ thưởng: áp dụng cấp n
    public IconPart[] icon;
}

public static class Upgrades
{
    public const int MaxWeapons = 4, MaxPassives = 4;

    public static readonly Dictionary<string, int> Levels = new Dictionary<string, int>();
    public static readonly List<string> Owned = new List<string>();     // theo thứ tự nhận
    public static event System.Action Changed;

    static List<UpgradeDef> all;
    public static List<UpgradeDef> All { get { if (all == null) all = Build(); return all; } }

    public static UpgradeDef Get(string id) { return All.Find(d => d.id == id); }
    public static int Level(string id) { int l; return Levels.TryGetValue(id, out l) ? l : 0; }

    public static int Count(UpKind k)
    {
        int n = 0;
        foreach (var id in Owned) { var d = Get(id); if (d != null && d.kind == k) n++; }
        return n;
    }

    public static int TotalLevels
    {
        get { int n = 0; foreach (var id in Owned) n += Level(id); return n; }
    }

    // Cấp tiến hoá của robot (0..3)
    public static int Tier
    {
        get { int t = TotalLevels; return t >= 20 ? 3 : t >= 12 ? 2 : t >= 5 ? 1 : 0; }
    }

    public static string TierName(int tier)
    {
        switch (tier)
        {
            case 1: return Loc.T("Trinh Sát", "Scout");
            case 2: return Loc.T("Chiến Binh", "Warrior");
            case 3: return Loc.T("Cỗ Máy Chiến Tranh", "War Machine");
            default: return "";
        }
    }

    public static void ResetRun()
    {
        Levels.Clear();
        Owned.Clear();
        if (Changed != null) Changed();
    }

    // Nhận thẳng 1 cấp (dùng cho vũ khí khởi đầu)
    public static void Grant(string id) { var d = Get(id); if (d != null) Take(d); }

    public static void Take(UpgradeDef d)
    {
        int lv = Level(d.id) + 1;
        if (d.kind != UpKind.Bonus)
        {
            Levels[d.id] = lv;
            if (!Owned.Contains(d.id)) Owned.Add(d.id);
        }
        if (d.kind == UpKind.Weapon) { if (Arsenal.I != null) Arsenal.I.SetLevel(d.id, lv); }
        else if (d.apply != null) d.apply(lv);

        if (Player.Instance != null) Player.Instance.SetTier(Tier);
        if (Changed != null) Changed();
    }

    // ---- Rút 3 thẻ ----
    public static List<UpgradeDef> Roll(int n)
    {
        var pool = new List<UpgradeDef>();
        var weights = new List<float>();
        int wCount = Count(UpKind.Weapon), pCount = Count(UpKind.Passive);
        foreach (var d in All)
        {
            if (d.kind == UpKind.Bonus) continue;
            int lv = Level(d.id);
            if (lv >= d.maxLevel) continue;
            if (lv == 0)
            {
                if (d.kind == UpKind.Weapon && wCount >= MaxWeapons) continue;
                if (d.kind == UpKind.Passive && pCount >= MaxPassives) continue;
            }
            float w = d.weight * (lv > 0 ? 1.15f : 1f);          // ưu tiên nhẹ món đang có
            if (d.kind == UpKind.Weapon && lv == 0 && wCount <= 1) w *= 1.4f;   // đầu trận dễ ra vũ khí mới
            pool.Add(d); weights.Add(w);
        }

        var result = new List<UpgradeDef>();
        while (result.Count < n && pool.Count > 0)
        {
            float sum = 0f; foreach (var w in weights) sum += w;
            float r = Random.value * sum;
            int pick = 0;
            for (; pick < pool.Count - 1; pick++) { r -= weights[pick]; if (r <= 0f) break; }
            result.Add(pool[pick]);
            pool.RemoveAt(pick); weights.RemoveAt(pick);
        }
        // không đủ thẻ -> bù bằng thẻ thưởng
        foreach (var d in All)
        {
            if (result.Count >= n) break;
            if (d.kind == UpKind.Bonus) result.Add(d);
        }
        return result;
    }

    // =====================================================================
    //  DANH SÁCH THẺ
    // =====================================================================
    static string P(string t) { return Loc.C(Loc.Dmg, t); }
    static string Sp(string t) { return Loc.C(Loc.Spd, t); }
    static string H(string t) { return Loc.C(Loc.Hp, t); }
    static string N(string t) { return Loc.C(Loc.Nrg, t); }
    static string A(string t) { return Loc.C(Loc.Area, t); }
    static Stats St { get { return Player.Instance.S; } }

    static List<UpgradeDef> Build()
    {
        var l = new List<UpgradeDef>();

        // ------------------------------ VŨ KHÍ ------------------------------
        l.Add(new UpgradeDef
        {
            id = "blaster", kind = UpKind.Weapon,
            name = () => Loc.T("Súng Plasma", "Plasma Blaster"),
            desc = lv =>
            {
                switch (lv)
                {
                    case 1: return Loc.T("Tự động bắn tia plasma vào kẻ địch gần nhất, gây " + P("10 sát thương") + ".",
                                         "Automatically fires plasma at the nearest enemy for " + P("10 damage") + ".");
                    case 2: return Loc.T(P("+20% sát thương") + ". Đạn " + A("xuyên thêm 1") + " mục tiêu.",
                                         P("+20% damage") + ". Shots " + A("pierce 1 more") + " enemy.");
                    case 3: return Loc.T("Bắn thêm " + A("+1 tia") + " mỗi loạt.", "Fires " + A("+1 bolt") + " per volley.");
                    case 4: return Loc.T(P("+20% sát thương") + ", " + Sp("bắn nhanh hơn 18%") + ".",
                                         P("+20% damage") + ", " + Sp("18% faster fire rate") + ".");
                    default: return Loc.T(A("+1 tia") + " và " + A("xuyên thêm 1") + " mục tiêu.",
                                          A("+1 bolt") + " and " + A("pierce 1 more") + " enemy.");
                }
            },
            icon = new[] { new IconPart(6, 10, 10, 90, 90, 0, false, 0.25f), new IconPart(2, 12, 12, 22, 72, -45), new IconPart(1, -20, -20, 30, 30), new IconPart(0, -34, -34, 12, 26, -45) }
        });
        l.Add(new UpgradeDef
        {
            id = "saws", kind = UpKind.Weapon,
            name = () => Loc.T("Lưỡi Cưa Quỹ Đạo", "Orbit Saws"),
            desc = lv =>
            {
                switch (lv)
                {
                    case 1: return Loc.T(A("2 lưỡi cưa") + " xoay quanh robot, cắt mọi kẻ địch chạm vào gây " + P("8 sát thương") + ".",
                                         A("2 saws") + " orbit the robot, slicing anything they touch for " + P("8 damage") + ".");
                    case 2: return Loc.T(A("+1 lưỡi cưa") + ".", A("+1 saw") + ".");
                    case 3: return Loc.T(P("+25% sát thương") + ", " + Sp("quay nhanh hơn") + ".", P("+25% damage") + ", " + Sp("spins faster") + ".");
                    case 4: return Loc.T(A("+1 lưỡi cưa") + ", " + A("bán kính lớn hơn") + ".", A("+1 saw") + ", " + A("wider orbit") + ".");
                    default: return Loc.T(P("+30% sát thương") + ".", P("+30% damage") + ".");
                }
            },
            icon = new[] { new IconPart(4, 0, 0, 72, 72), new IconPart(3, 0, 40, 24, 22), new IconPart(3, 40, 0, 24, 22, -90), new IconPart(3, 0, -40, 24, 22, 180), new IconPart(3, -40, 0, 24, 22, 90), new IconPart(1, 0, 0, 22, 22) }
        });
        l.Add(new UpgradeDef
        {
            id = "field", kind = UpKind.Weapon,
            name = () => Loc.T("Trường Điện Từ", "Shock Field"),
            desc = lv =>
            {
                switch (lv)
                {
                    case 1: return Loc.T("Tạo vùng điện quanh robot, gây " + P("8 sát thương mỗi giây") + " cho kẻ địch bên trong.",
                                         "Electrifies the area around the robot, dealing " + P("8 damage per second") + " to enemies inside.");
                    case 2: return Loc.T(A("+25% phạm vi") + ".", A("+25% radius") + ".");
                    case 3: return Loc.T(P("+40% sát thương") + ".", P("+40% damage") + ".");
                    case 4: return Loc.T(A("+25% phạm vi") + ".", A("+25% radius") + ".");
                    default: return Loc.T(P("+50% sát thương") + ", kẻ địch bên trong bị " + Sp("làm chậm 35%") + ".",
                                          P("+50% damage") + ", enemies inside are " + Sp("slowed by 35%") + ".");
                }
            },
            icon = new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.3f), new IconPart(5, 0, 0, 90, 90), new IconPart(4, 0, 0, 58, 58), new IconPart(0, 4, 8, 10, 30, 25), new IconPart(0, -4, -8, 10, 30, 25) }
        });
        l.Add(new UpgradeDef
        {
            id = "missiles", kind = UpKind.Weapon, weight = 0.9f,
            name = () => Loc.T("Tên Lửa Truy Đuổi", "Homing Missiles"),
            desc = lv =>
            {
                switch (lv)
                {
                    case 1: return Loc.T("Phóng tên lửa tự tìm mục tiêu, nổ gây " + P("24 sát thương") + " " + A("diện rộng") + ".",
                                         "Launches homing missiles that explode for " + P("24 damage") + " in an " + A("area") + ".");
                    case 2: return Loc.T(P("+25% sát thương") + ".", P("+25% damage") + ".");
                    case 3: return Loc.T(A("+1 tên lửa") + " mỗi loạt.", A("+1 missile") + " per salvo.");
                    case 4: return Loc.T(A("+30% bán kính nổ") + ".", A("+30% blast radius") + ".");
                    default: return Loc.T(A("+1 tên lửa") + ", " + Sp("nạp nhanh hơn 25%") + ".", A("+1 missile") + ", " + Sp("25% faster reload") + ".");
                }
            },
            icon = new[] { new IconPart(0, 0, 0, 22, 56, -45), new IconPart(3, 22, 22, 24, 22, -45), new IconPart(3, -20, -28, 20, 16, 135), new IconPart(3, -28, -20, 20, 16, 135), new IconPart(6, -30, -30, 40, 40, 0, false, 0.6f) }
        });
        l.Add(new UpgradeDef
        {
            id = "lightning", kind = UpKind.Weapon, weight = 0.9f,
            name = () => Loc.T("Sét Chuỗi", "Chain Lightning"),
            desc = lv =>
            {
                switch (lv)
                {
                    case 1: return Loc.T("Phóng tia sét " + A("nảy qua 3 kẻ địch") + ", mỗi lần gây " + P("14 sát thương") + ".",
                                         "Lightning " + A("jumps between 3 enemies") + ", dealing " + P("14 damage") + " each.");
                    case 2: return Loc.T(A("+1 lần nảy") + ".", A("+1 jump") + ".");
                    case 3: return Loc.T(P("+30% sát thương") + ".", P("+30% damage") + ".");
                    case 4: return Loc.T(A("+2 lần nảy") + ".", A("+2 jumps") + ".");
                    default: return Loc.T("Phóng " + A("2 tia sét") + " mỗi lần.", "Casts " + A("2 bolts") + " at once.");
                }
            },
            icon = new[] { new IconPart(6, 0, 0, 90, 90, 0, false, 0.25f), new IconPart(0, 8, 26, 13, 42, 28), new IconPart(0, -4, 0, 13, 42, -28), new IconPart(0, 8, -26, 13, 42, 28) }
        });

        // ---------------------------- NÂNG CẤP PHỤ ----------------------------
        l.Add(Passive("armor", "Giáp Thép", "Steel Plating",
            () => Loc.T(H("+20 máu tối đa") + " và hồi " + H("20 máu") + ".", H("+20 max HP") + " and heal " + H("20 HP") + "."),
            lv => Player.Instance.AddMaxHp(20f),
            new[] { new IconPart(2, 0, 0, 70, 84), new IconPart(2, 0, 0, 44, 56, 0, true), new IconPart(2, 0, 0, 22, 28) }));
        l.Add(Passive("servo", "Động Cơ Servo", "Servo Motors",
            () => Loc.T(Sp("+8% tốc độ di chuyển") + ".", Sp("+8% move speed") + "."),
            lv => St.moveSpeed *= 1.08f,
            new[] { new IconPart(0, 0, 36, 16, 22), new IconPart(0, 36, 0, 22, 16), new IconPart(0, 0, -36, 16, 22), new IconPart(0, -36, 0, 22, 16), new IconPart(1, 0, 0, 62, 62), new IconPart(1, 0, 0, 28, 28, 0, true) }));
        l.Add(Passive("overclock", "Ép Xung", "Overclock",
            () => Loc.T(Sp("-8% thời gian hồi") + " của mọi vũ khí.", Sp("-8% cooldown") + " on all weapons."),
            lv => St.cooldown *= 0.92f,
            new[] { new IconPart(4, 0, 0, 74, 74), new IconPart(0, 8, 8, 9, 34, -40), new IconPart(0, 0, 36, 10, 14), new IconPart(1, 0, 0, 14, 14) }));
        l.Add(Passive("core", "Lõi Năng Lượng", "Power Core",
            () => Loc.T(P("+12% sát thương") + " cho mọi vũ khí.", P("+12% damage") + " for all weapons."),
            lv => St.damage += 0.12f,
            new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.35f), new IconPart(2, 0, 0, 52, 74), new IconPart(2, 0, 0, 24, 36, 0, true) }));
        l.Add(Passive("magnet", "Nam Châm Hút", "Magnet Coil",
            () => Loc.T(N("+35% tầm hút") + " năng lượng và phế liệu.", N("+35% pickup range") + " for energy and scrap."),
            lv => St.magnet *= 1.35f,
            new[] { new IconPart(4, 0, 6, 70, 70), new IconPart(0, 0, -16, 74, 46, 0, true), new IconPart(0, -26, -14, 16, 26), new IconPart(0, 26, -14, 16, 26) }));
        l.Add(Passive("nanobots", "Nano Sửa Chữa", "Repair Nanobots",
            () => Loc.T("Hồi " + H("0.6 máu mỗi giây") + ".", "Regenerate " + H("0.6 HP per second") + "."),
            lv => St.regen += 0.6f,
            new[] { new IconPart(5, 0, 0, 86, 86), new IconPart(0, 0, 0, 18, 58), new IconPart(0, 0, 0, 58, 18) }));
        l.Add(Passive("amplifier", "Bộ Khuếch Đại", "Amplifier",
            () => Loc.T(A("+12% phạm vi") + " (nổ, cưa, trường điện, sét nảy).", A("+12% area") + " (blasts, saws, field, chain range)."),
            lv => St.area += 0.12f,
            new[] { new IconPart(1, 0, 0, 22, 22), new IconPart(4, 0, 0, 50, 50), new IconPart(5, 0, 0, 92, 92, 0, false, 0.7f) }));
        l.Add(Passive("converter", "Bộ Chuyển Đổi", "Converter",
            () => Loc.T(N("+15% năng lượng") + " nhận được (lên cấp nhanh hơn).", N("+15% energy") + " gained (level up faster)."),
            lv => St.energyGain += 0.15f,
            new[] { new IconPart(2, -14, 0, 38, 56), new IconPart(2, 16, 0, 38, 56, 0, false, 0.55f), new IconPart(3, 34, 26, 18, 16, -90) }));
        var barrel = Passive("multibarrel", "Nòng Phụ", "Extra Barrel",
            () => Loc.T(A("+1 đạn / lưỡi cưa / tên lửa / lần nảy") + " cho mọi vũ khí.", A("+1 projectile / saw / missile / jump") + " for all weapons."),
            lv => St.extraProjectiles += 1,
            new[] { new IconPart(0, -16, 6, 13, 64), new IconPart(0, 16, 6, 13, 64), new IconPart(0, 0, -28, 54, 16) });
        barrel.maxLevel = 2;      // rất mạnh -> chỉ 2 cấp
        barrel.weight = 0.6f;
        l.Add(barrel);

        // ------------------------------ THẺ THƯỞNG ------------------------------
        l.Add(new UpgradeDef
        {
            id = "repair", kind = UpKind.Bonus, maxLevel = 999,
            name = () => Loc.T("Sửa Chữa Khẩn Cấp", "Emergency Repair"),
            desc = lv => Loc.T("Hồi ngay " + H("35% máu tối đa") + ".", "Instantly restore " + H("35% max HP") + "."),
            apply = lv => Player.Instance.Heal(Player.Instance.S.maxHp * 0.35f),
            icon = new[] { new IconPart(4, 0, 0, 80, 80), new IconPart(0, 0, 0, 16, 50), new IconPart(0, 0, 0, 50, 16) }
        });
        l.Add(new UpgradeDef
        {
            id = "scrapcache", kind = UpKind.Bonus, maxLevel = 999,
            name = () => Loc.T("Thùng Phế Liệu", "Scrap Cache"),
            desc = lv => Loc.T("Nhận " + N("+15 phế liệu") + " để nâng cấp căn cứ.", "Gain " + N("+15 scrap") + " for base upgrades."),
            apply = lv => Run.Scrap += 15,
            icon = new[] { new IconPart(0, 0, -6, 64, 50), new IconPart(0, 0, 6, 64, 8, 0, true), new IconPart(0, 0, 26, 40, 10) }
        });
        return l;
    }

    static UpgradeDef Passive(string id, string vi, string en, System.Func<string> desc, System.Action<int> apply, IconPart[] icon)
    {
        return new UpgradeDef
        {
            id = id, kind = UpKind.Passive, weight = 0.85f,
            name = () => Loc.T(vi, en),
            desc = lv => desc(),
            apply = apply,
            icon = icon
        };
    }
}
