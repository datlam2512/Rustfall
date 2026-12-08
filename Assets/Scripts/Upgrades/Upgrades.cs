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
//      (Sửa chữa / Gói năng lượng / Phá Vỡ Giới Hạn / Thùng phế liệu) để lên cấp vẫn có ích.
//    - TIẾN HOÁ (giống Vampire Survivors): vũ khí cấp 5 + đúng nâng cấp phụ
//      -> thẻ tím "Tiến hoá" luôn xuất hiện, biến vũ khí thành hình thái mới (cấp 6).
//    - LÕI HUYỀN THOẠI (thẻ vàng cam, hiệu ứng nằm ở Legendary.cs): từ cấp 12, mỗi lần lên cấp
//      chỉ 3% ra (+2% mỗi lần trượt, tối đa 25%), hạ trùm thì chắc chắn ra. Tối đa 3 lõi / trận.
//
//  Thứ tự đọc file: các hằng số & Roll() (luật rút thẻ) ở trên, Build() (danh sách thẻ) ở dưới.
//  Robot "tiến hoá" theo tổng cấp nâng: Mini -> Trinh sát -> Chiến binh -> Cỗ máy chiến tranh.
// =====================================================================

public enum UpKind { Weapon, Passive, Bonus, Evolution, Legendary }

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

    // Tiến hoá (chỉ vũ khí): đạt cấp 5 + có nâng cấp phụ evoPassive -> ra thẻ tiến hoá
    public string evoPassive;
    public System.Func<string> evoName;
    public System.Func<string> evoDesc;
    public UpgradeDef evoOf;                  // thẻ tiến hoá trỏ về vũ khí gốc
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

    // ---- Chống lặp thẻ + Đổi thẻ / Bỏ qua ----
    static readonly HashSet<string> lastOffer = new HashSet<string>();
    public const int RerollsPerRun = 3;
    public static int Rerolls;

    // ---- Tỉ lệ ra LÕI HUYỀN THOẠI: hiếm, có bảo hiểm ----
    //  - Chỉ từ cấp 12 (hoặc đã đầy ô vũ khí + phụ).
    //  - Mỗi lần lên cấp: 3% cơ hội. Mỗi lần trượt +2% (bảo hiểm), tối đa 25%. Ra rồi thì về lại 3%.
    //  - Hạ trùm -> lần chọn thẻ kế tiếp CHẮC CHẮN có lõi huyền thoại.
    //  - Đổi thẻ không quay lại tỉ lệ (không "câu" thẻ vàng bằng nút Đổi thẻ được).
    public const float LegendBase = 0.03f, LegendPity = 0.02f, LegendMax = 0.25f;
    static int legendMisses;
    static bool lastHadLegend;
    public static int GuaranteedLegends;          // tăng khi hạ trùm
    public static float LegendChance { get { return Mathf.Min(LegendBase + legendMisses * LegendPity, LegendMax); } }

    public static void ResetRun()
    {
        Levels.Clear();
        Owned.Clear();
        lastOffer.Clear();
        legendMisses = 0; lastHadLegend = false; GuaranteedLegends = 0;
        Rerolls = RerollsPerRun + BaseUpgrades.BonusRerolls;
        if (Legendary.I != null) Legendary.I.ResetRun();
        if (Changed != null) Changed();
    }

    // Nhận thẳng 1 cấp (dùng cho vũ khí khởi đầu)
    public static void Grant(string id) { var d = Get(id); if (d != null) Take(d); }

    public static void Take(UpgradeDef d)
    {
        if (d.kind == UpKind.Evolution)
        {
            Levels[d.id] = 6;
            if (Arsenal.I != null) Arsenal.I.SetLevel(d.id, 6);
            Fx.ScreenFlash(new Color(0.75f, 0.45f, 1f), 0.7f);
            World.Shake(0.45f);
            if (Player.Instance != null)
            {
                Fx.Ring(Player.Instance.transform.position, 0.3f, 6f, new Color(0.8f, 0.55f, 1f, 0.9f), 0.6f);
                Player.Instance.SetTier(Tier);
            }
            Sfx.Play(Snd.Evolve);
            if (Changed != null) Changed();
            return;
        }
        int lv = Level(d.id) + 1;
        if (d.kind != UpKind.Bonus)
        {
            Levels[d.id] = lv;
            if (!Owned.Contains(d.id)) Owned.Add(d.id);
        }
        if (d.kind == UpKind.Weapon) { if (Arsenal.I != null) Arsenal.I.SetLevel(d.id, lv); }
        else if (d.apply != null) d.apply(lv);
        if (d.kind == UpKind.Legendary) Legendary.OnTake(d.id, lv);

        if (Player.Instance != null) Player.Instance.SetTier(Tier);
        if (Changed != null) Changed();
    }

    // ---- Rút 3 thẻ ----
    public static List<UpgradeDef> Roll(int n, bool reroll = false)
    {
        var pool = new List<UpgradeDef>();
        var weights = new List<float>();
        var legends = new List<UpgradeDef>();
        int wCount = Count(UpKind.Weapon), pCount = Count(UpKind.Passive), gCount = Count(UpKind.Legendary);
        foreach (var d in All)
        {
            if (d.kind == UpKind.Bonus) continue;
            int lv = Level(d.id);
            if (lv >= d.maxLevel) continue;
            if (d.kind == UpKind.Legendary)
            {
                if (lv > 0 || gCount < Legendary.MaxOwned) legends.Add(d);
                continue;                                         // thẻ vàng không trộn chung với thẻ thường
            }
            if (lv == 0)
            {
                if (d.kind == UpKind.Weapon && wCount >= MaxWeapons) continue;
                if (d.kind == UpKind.Passive && pCount >= MaxPassives) continue;
                if (d.kind == UpKind.Legendary && gCount >= Legendary.MaxOwned) continue;
            }
            float w = d.weight * (lv > 0 ? 1.15f : 1f);          // ưu tiên nhẹ món đang có
            if (lastOffer.Contains(d.id)) w *= 0.3f;              // vừa xuất hiện lượt trước -> khó ra lại
            if (d.kind == UpKind.Weapon && lv == 0 && wCount <= 1) w *= 1.4f;   // đầu trận dễ ra vũ khí mới
            pool.Add(d); weights.Add(w);
        }

        var result = new List<UpgradeDef>();
        // thẻ tiến hoá luôn được ưu tiên 1 chỗ
        var evos = new List<UpgradeDef>();
        foreach (var d in All)
            if (d.kind == UpKind.Weapon && d.evoPassive != null && Level(d.id) == d.maxLevel && Level(d.evoPassive) > 0)
                evos.Add(EvoCard(d));
        if (evos.Count > 0) result.Add(evos[Random.Range(0, evos.Count)]);

        // quay tỉ lệ thẻ huyền thoại (tối đa 1 thẻ vàng / lượt)
        bool legendOpen = Run.Level >= 12 || (wCount >= MaxWeapons && pCount >= MaxPassives) || GuaranteedLegends > 0;
        bool giveLegend = false;
        if (legends.Count > 0 && legendOpen)
        {
            if (reroll) giveLegend = lastHadLegend;              // đổi thẻ: giữ nguyên kết quả quay
            else if (GuaranteedLegends > 0) { GuaranteedLegends--; giveLegend = true; }
            else giveLegend = Random.value < LegendChance;
            if (!reroll) legendMisses = giveLegend ? 0 : legendMisses + 1;
        }
        lastHadLegend = giveLegend;
        UpgradeDef legendCard = null;
        if (giveLegend && result.Count < n)
        {
            // ưu tiên lõi chưa có (cảm giác "mở khoá" mới), nhưng vẫn có thể ra cấp tiếp của lõi đang có
            var fresh = legends.FindAll(d => Level(d.id) == 0);
            var from = fresh.Count > 0 && Random.value < 0.65f ? fresh : legends;
            legendCard = from[Random.Range(0, from.Count)];
            result.Add(legendCard);
        }

        while (result.Count < n && pool.Count > 0)
        {
            float sum = 0f; foreach (var w in weights) sum += w;
            float r = Random.value * sum;
            int pick = 0;
            for (; pick < pool.Count - 1; pick++) { r -= weights[pick]; if (r <= 0f) break; }
            result.Add(pool[pick]);
            pool.RemoveAt(pick); weights.RemoveAt(pick);
        }
        // không đủ thẻ -> bù bằng thẻ thưởng (ngẫu nhiên, không trùng)
        var bonus = All.FindAll(d => d.kind == UpKind.Bonus);
        while (result.Count < n && bonus.Count > 0)
        {
            int k = Random.Range(0, bonus.Count);
            result.Add(bonus[k]);
            bonus.RemoveAt(k);
        }
        if (legendCard != null)
        {
            // đặt thẻ vàng ở vị trí ngẫu nhiên (không cố định ô đầu), nhưng không đè lên thẻ tiến hoá
            result.Remove(legendCard);
            int start = evos.Count > 0 ? 1 : 0;
            result.Insert(Random.Range(start, result.Count + 1), legendCard);
        }
        lastOffer.Clear();
        foreach (var d in result) lastOffer.Add(d.id);
        return result;
    }

    public static bool IsEvolved(string id) { return Level(id) >= 6; }

    static UpgradeDef EvoCard(UpgradeDef w)
    {
        return new UpgradeDef { id = w.id, kind = UpKind.Evolution, maxLevel = 6, name = w.evoName, desc = lv => w.evoDesc(), icon = w.icon, evoOf = w };
    }

    // Dòng gợi ý trên thẻ vũ khí: tiến hoá cần gì
    public static string EvoHint(UpgradeDef d)
    {
        if (d.kind != UpKind.Weapon || d.evoPassive == null) return "";
        var p = Get(d.evoPassive);
        if (p == null) return "";
        bool has = Level(d.evoPassive) > 0;
        return Loc.T("Tiến hoá: cấp 5 + ", "Evolves: Lv 5 + ") + (has ? "<color=#C79BFF>" : "<color=#8C93A3>") + p.name() + "</color>";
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
            icon = new[] { new IconPart(6, 10, 10, 90, 90, 0, false, 0.25f), new IconPart(2, 12, 12, 22, 72, -45), new IconPart(1, -20, -20, 30, 30), new IconPart(0, -34, -34, 12, 26, -45) },
            evoPassive = "overclock",
            evoName = () => Loc.T("Pháo Ion", "Ion Cannon"),
            evoDesc = () => Loc.T("Bắn " + A("3 tia ion") + " " + Sp("cực nhanh") + ", " + A("xuyên mọi kẻ địch") + ", mỗi lần trúng " + P("nổ lan") + ".",
                                  "Fires " + A("3 ion bolts") + " " + Sp("rapidly") + " that " + A("pierce everything") + " and " + P("explode on hit") + ".")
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
            icon = new[] { new IconPart(4, 0, 0, 72, 72), new IconPart(3, 0, 40, 24, 22), new IconPart(3, 40, 0, 24, 22, -90), new IconPart(3, 0, -40, 24, 22, 180), new IconPart(3, -40, 0, 24, 22, 90), new IconPart(1, 0, 0, 22, 22) },
            evoPassive = "servo",
            evoName = () => Loc.T("Vành Đai Huỷ Diệt", "Doom Halo"),
            evoDesc = () => Loc.T(A("8 lưỡi cưa plasma") + " co giãn quanh robot như nhịp thở, " + P("sát thương gần gấp đôi") + ".",
                                  A("8 plasma saws") + " pulse in and out around the robot for " + P("nearly double damage") + ".")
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
            icon = new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.3f), new IconPart(5, 0, 0, 90, 90), new IconPart(4, 0, 0, 58, 58), new IconPart(0, 4, 8, 10, 30, 25), new IconPart(0, -4, -8, 10, 30, 25) },
            evoPassive = "amplifier",
            evoName = () => Loc.T("Lõi Bão", "Storm Core"),
            evoDesc = () => Loc.T("Vùng điện " + A("khổng lồ") + ", " + P("sét giáng liên tục") + " vào mọi kẻ địch bên trong.",
                                  A("Huge") + " electric field with " + P("constant lightning strikes") + " on everything inside.")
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
            icon = new[] { new IconPart(0, 0, 0, 22, 56, -45), new IconPart(3, 22, 22, 24, 22, -45), new IconPart(3, -20, -28, 20, 16, 135), new IconPart(3, -28, -20, 20, 16, 135), new IconPart(6, -30, -30, 40, 40, 0, false, 0.6f) },
            evoPassive = "multibarrel",
            evoName = () => Loc.T("Mưa Tên Lửa", "Missile Barrage"),
            evoDesc = () => Loc.T("Phóng " + A("8 tên lửa") + " xoè hình quạt, " + A("nổ to hơn") + ", " + Sp("nạp nhanh hơn") + ".",
                                  "Launches " + A("8 missiles") + " in a fan with " + A("bigger blasts") + " and " + Sp("faster reload") + ".")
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
            icon = new[] { new IconPart(6, 0, 0, 90, 90, 0, false, 0.25f), new IconPart(0, 8, 26, 13, 42, 28), new IconPart(0, -4, 0, 13, 42, -28), new IconPart(0, 8, -26, 13, 42, 28) },
            evoPassive = "converter",
            evoName = () => Loc.T("Bão Sấm", "Thunderstorm"),
            evoDesc = () => Loc.T(A("3 tia sét") + " giáng từ trời, mỗi tia " + A("nảy qua 8 kẻ địch") + ", " + P("+20% sát thương") + ".",
                                  A("3 bolts") + " strike from the sky, each " + A("chaining 8 enemies") + ", " + P("+20% damage") + ".")
        });
        l.Add(new UpgradeDef
        {
            id = "drones", kind = UpKind.Weapon, weight = 0.95f,
            name = () => Loc.T("Drone Chiến Đấu", "Combat Drones"),
            desc = lv =>
            {
                switch (lv)
                {
                    case 1: return Loc.T("Triệu hồi " + A("1 drone") + " bay quanh robot, tự bắn kẻ địch gần nhất gây " + P("8 sát thương") + ".",
                                         "Summons " + A("1 drone") + " that orbits the robot and shoots nearby enemies for " + P("8 damage") + ".");
                    case 2: return Loc.T(P("+25% sát thương") + ".", P("+25% damage") + ".");
                    case 3: return Loc.T(A("+1 drone") + ".", A("+1 drone") + ".");
                    case 4: return Loc.T(Sp("Bắn nhanh hơn 25%") + ", " + P("+20% sát thương") + ".", Sp("25% faster fire") + ", " + P("+20% damage") + ".");
                    default: return Loc.T(A("+1 drone") + ".", A("+1 drone") + ".");
                }
            },
            icon = new[] { new IconPart(5, 0, 0, 92, 92, 0, false, 0.6f), new IconPart(3, -22, -4, 26, 34, 90), new IconPart(3, 22, -4, 26, 34, -90), new IconPart(2, 0, 0, 32, 46), new IconPart(1, 0, 6, 12, 12, 0, true) },
            evoPassive = "magnet",
            evoName = () => Loc.T("Hạm Đội Drone", "Drone Armada"),
            evoDesc = () => Loc.T(A("5 drone") + " bắn " + Sp("liên tục") + " đạn " + A("xuyên 2 mục tiêu") + ", " + N("tầm hút đồ x2") + ".",
                                  A("5 drones") + " fire " + Sp("rapidly") + " with " + A("piercing shots") + ", " + N("pickup range x2") + ".")
        });
        l.Add(new UpgradeDef
        {
            id = "strike", kind = UpKind.Weapon, weight = 0.85f,
            name = () => Loc.T("Pháo Kích Quỹ Đạo", "Orbital Strike"),
            desc = lv =>
            {
                switch (lv)
                {
                    case 1: return Loc.T("Đánh dấu đám quái đông nhất, sau 0.85 giây " + A("cột sáng từ quỹ đạo") + " giáng xuống gây " + P("40 sát thương") + ".",
                                         "Marks the densest pack; after 0.85s an " + A("orbital beam") + " hits for " + P("40 damage") + ".");
                    case 2: return Loc.T(P("+25% sát thương") + ".", P("+25% damage") + ".");
                    case 3: return Loc.T(A("+1 phát pháo kích") + ".", A("+1 strike") + ".");
                    case 4: return Loc.T(A("+30% bán kính nổ") + ".", A("+30% blast radius") + ".");
                    default: return Loc.T(A("+1 phát") + ", " + P("+20% sát thương") + ", " + Sp("nạp nhanh hơn 20%") + ".",
                                          A("+1 strike") + ", " + P("+20% damage") + ", " + Sp("20% faster reload") + ".");
                }
            },
            icon = new[] { new IconPart(6, 0, 0, 70, 70, 0, false, 0.4f), new IconPart(5, 0, 0, 84, 84), new IconPart(0, 0, 32, 7, 24), new IconPart(0, 0, -32, 7, 24), new IconPart(0, 32, 0, 24, 7), new IconPart(0, -32, 0, 24, 7), new IconPart(1, 0, 0, 18, 18) },
            evoPassive = "core",
            evoName = () => Loc.T("Giáo Mặt Trời", "Solar Lance"),
            evoDesc = () => Loc.T(A("Cột sáng mặt trời") + " liên tục bám theo và " + P("nghiền nát đám quái") + ", kèm " + A("3 phát pháo kích") + ".",
                                  "A " + A("solar beam") + " constantly hunts and " + P("grinds down packs") + ", plus " + A("3 orbital strikes") + ".")
        });
        l.Add(new UpgradeDef
        {
            id = "laser", kind = UpKind.Weapon, weight = 0.85f,
            name = () => Loc.T("Tia Laser Quét", "Sweep Laser"),
            desc = lv =>
            {
                switch (lv)
                {
                    case 1: return Loc.T("Phóng tia laser " + A("quét vòng cung 110°") + ", cắt mọi kẻ địch trên đường (" + P("6 sát thương mỗi nhịp") + ").",
                                         "Fires a laser that " + A("sweeps a 110° arc") + ", cutting everything in its path (" + P("6 damage per tick") + ").");
                    case 2: return Loc.T(P("+25% sát thương") + ".", P("+25% damage") + ".");
                    case 3: return Loc.T(A("+25% chiều dài tia") + ".", A("+25% beam length") + ".");
                    case 4: return Loc.T("Bắn thêm " + A("1 tia ngược chiều") + ".", "Adds " + A("a second beam") + " behind.");
                    default: return Loc.T(P("+20% sát thương") + ", " + A("tia to hơn") + ", " + Sp("hồi nhanh hơn 25%") + ".",
                                          P("+20% damage") + ", " + A("thicker beam") + ", " + Sp("25% faster cooldown") + ".");
                }
            },
            icon = new[] { new IconPart(6, 6, 6, 100, 40, 30, false, 0.4f), new IconPart(0, 8, 6, 92, 10, 30), new IconPart(1, -36, -18, 22, 22), new IconPart(4, -36, -18, 36, 36) },
            evoPassive = "armor",
            evoName = () => Loc.T("Tia Tử Thần", "Death Ray"),
            evoDesc = () => Loc.T(A("4 tia laser") + " " + Sp("xoay liên tục") + " quanh robot, " + A("dài hơn") + " và " + P("mạnh hơn") + ".",
                                  A("4 lasers") + " " + Sp("spin nonstop") + " around the robot, " + A("longer") + " and " + P("stronger") + ".")
        });
        l.Add(new UpgradeDef
        {
            id = "nova", kind = UpKind.Weapon, weight = 0.85f,
            name = () => Loc.T("Sóng Xung Kích", "Shock Nova"),
            desc = lv =>
            {
                switch (lv)
                {
                    case 1: return Loc.T("Phát " + A("sóng xung kích") + " " + Sp("đẩy lùi và làm chậm") + " mọi kẻ địch quanh robot (" + P("18 sát thương") + ").",
                                         "Releases a " + A("shockwave") + " that " + Sp("knocks back and slows") + " nearby enemies (" + P("18 damage") + ").");
                    case 2: return Loc.T(A("+15% bán kính") + ".", A("+15% radius") + ".");
                    case 3: return Loc.T(P("+40% sát thương") + ".", P("+40% damage") + ".");
                    case 4: return Loc.T(Sp("Hồi nhanh hơn 25%") + ".", Sp("25% faster cooldown") + ".");
                    default: return Loc.T("Phát " + A("2 sóng liên tiếp") + ", " + A("+13% bán kính") + ".", "Releases " + A("2 waves") + ", " + A("+13% radius") + ".");
                }
            },
            icon = new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.3f), new IconPart(4, 0, 0, 92, 92), new IconPart(5, 0, 0, 62, 62), new IconPart(1, 0, 0, 22, 22), new IconPart(3, 0, 50, 14, 12), new IconPart(3, 0, -50, 14, 12, 180), new IconPart(3, 50, 0, 14, 12, -90), new IconPart(3, -50, 0, 14, 12, 90) },
            evoPassive = "nanobots",
            evoName = () => Loc.T("Siêu Tân Tinh", "Supernova"),
            evoDesc = () => Loc.T(A("2 sóng vàng khổng lồ") + ", " + P("40 sát thương") + ", mỗi kẻ địch trúng " + H("hồi 1 máu") + ".",
                                  A("2 huge golden waves") + ", " + P("40 damage") + ", each enemy hit " + H("heals 1 HP") + ".")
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
            () => Loc.T("Robot " + N("tự hút năng lượng, phế liệu") + " trong bán kính " + N("+1.3 ô") + " (không có thẻ này phải chạy chạm vào mới nhặt được).",
                        "The robot " + N("pulls in energy and scrap") + " within " + N("+1.3 tiles") + " (without it you must touch pickups to collect them)."),
            lv => St.magnet += 1.3f * BaseUpgrades.MagnetBoost,
            new[] { new IconPart(4, 0, 6, 70, 70), new IconPart(0, 0, -16, 74, 46, 0, true), new IconPart(0, -26, -14, 16, 26), new IconPart(0, 26, -14, 16, 26) }));
        l.Add(Passive("nanobots", "Nano Sửa Chữa", "Repair Nanobots",
            () => Loc.T("Hồi " + H("0.45 máu mỗi giây") + ".", "Regenerate " + H("0.45 HP per second") + "."),
            lv => St.regen += 0.45f,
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
        l.Add(Passive("crit", "Ma Trận Chí Mạng", "Crit Matrix",
            () => Loc.T(P("+8% tỉ lệ chí mạng") + " (gây " + P("x2 sát thương") + ").", P("+8% crit chance") + " (deals " + P("x2 damage") + ")."),
            lv => St.crit += 0.08f,
            new[] { new IconPart(5, 0, 0, 88, 88), new IconPart(2, 0, 0, 30, 76), new IconPart(2, 0, 0, 76, 30), new IconPart(1, 0, 0, 16, 16, 0, true) }));
        l.Add(Passive("thorns", "Giáp Gai Điện", "Static Thorns",
            () => Loc.T("Quái chạm vào robot bị " + P("phản 15 sát thương") + " bằng tia điện.", "Enemies that touch the robot take " + P("15 damage") + " back."),
            lv => St.thorns += 15f,
            new[] { new IconPart(1, 0, 0, 50, 50), new IconPart(3, 0, 38, 18, 20), new IconPart(3, 0, -38, 18, 20, 180), new IconPart(3, 38, 0, 18, 20, -90), new IconPart(3, -38, 0, 18, 20, 90), new IconPart(0, 4, 4, 8, 26, 25, true) }));
        l.Add(Passive("barrier", "Lá Chắn Tái Tạo", "Regen Barrier",
            () => Loc.T(H("Chặn hoàn toàn 1 đòn") + ", nạp lại sau " + Sp("20 giây") + " (mỗi cấp " + Sp("-2.5 giây") + ").", H("Blocks 1 hit") + " completely, recharges in " + Sp("20s") + " (" + Sp("-2.5s") + " per level)."),
            lv => St.barrier = lv,
            new[] { new IconPart(4, 0, 0, 86, 86), new IconPart(2, 0, 0, 44, 52), new IconPart(2, 0, 0, 22, 26, 0, true) }));
        l.Add(Passive("salvager", "Bộ Thu Hồi Sinh Học", "Bio Salvager",
            () => Loc.T("Mỗi quái bị hạ có " + H("+4% cơ hội hồi 2 máu") + ".", "Each kill has a " + H("+4% chance to heal 2 HP") + "."),
            lv => St.killHeal += 0.04f,
            new[] { new IconPart(1, -12, 6, 40, 40), new IconPart(1, 12, 6, 40, 40), new IconPart(3, 0, -18, 56, 38, 180), new IconPart(0, 0, 4, 8, 22), new IconPart(0, 0, 4, 22, 8) }));

        // ------------------------------ THẺ THƯỞNG ------------------------------
        l.Add(new UpgradeDef
        {
            id = "repair", kind = UpKind.Bonus, maxLevel = 999,
            name = () => Loc.T("Sửa Chữa Khẩn Cấp", "Emergency Repair"),
            desc = lv => Loc.T("Hồi ngay " + H("25% máu tối đa") + ".", "Instantly restore " + H("25% max HP") + "."),
            apply = lv => Player.Instance.Heal(Player.Instance.S.maxHp * 0.25f),
            icon = new[] { new IconPart(4, 0, 0, 80, 80), new IconPart(0, 0, 0, 16, 50), new IconPart(0, 0, 0, 50, 16) }
        });
        l.Add(new UpgradeDef
        {
            id = "energypack", kind = UpKind.Bonus, maxLevel = 999,
            name = () => Loc.T("Gói Năng Lượng", "Energy Pack"),
            desc = lv => Loc.T("Nạp ngay " + N("50% thanh năng lượng") + ".", "Instantly fill " + N("50% of the energy bar") + "."),
            apply = lv => Run.AddEnergy(Run.EnergyNeeded * 0.5f),
            icon = new[] { new IconPart(6, 0, 0, 90, 90, 0, false, 0.4f), new IconPart(2, 0, 0, 44, 66), new IconPart(2, 0, 0, 20, 30, 0, true) }
        });
        l.Add(new UpgradeDef
        {
            id = "limitbreak", kind = UpKind.Bonus, maxLevel = 999,
            name = () => Loc.T("Phá Vỡ Giới Hạn", "Limit Break"),
            desc = lv => Loc.T("Vĩnh viễn trong trận: " + P("+6% sát thương") + ", " + Sp("-3% hồi chiêu") + ". Cộng dồn không giới hạn.",
                               "For this run: " + P("+6% damage") + ", " + Sp("-3% cooldown") + ". Stacks without limit."),
            apply = lv => { St.damage += 0.06f; St.cooldown *= 0.97f; },
            icon = new[] { new IconPart(6, 0, 0, 96, 96, 0, false, 0.35f), new IconPart(3, 0, 18, 46, 40), new IconPart(3, 0, -10, 46, 40), new IconPart(0, 0, -36, 50, 8) }
        });
        l.Add(new UpgradeDef
        {
            id = "scrapcache", kind = UpKind.Bonus, maxLevel = 999,
            name = () => Loc.T("Thùng Phế Liệu", "Scrap Cache"),
            desc = lv => Loc.T("Nhận " + N("+15 phế liệu") + " để nâng cấp căn cứ.", "Gain " + N("+15 scrap") + " for base upgrades."),
            apply = lv => Run.Scrap += 15,
            icon = new[] { new IconPart(0, 0, -6, 64, 50), new IconPart(0, 0, 6, 64, 8, 0, true), new IconPart(0, 0, 26, 40, 10) }
        });
        AddLegendaries(l);
        return l;
    }

    // ------------------------------ LÕI HUYỀN THOẠI ------------------------------
    static string G(string t) { return "<color=#FFB347>" + t + "</color>"; }

    static void AddLegendaries(List<UpgradeDef> l)
    {
        l.Add(Legend("railgun", "Vệ Tinh Diệt Vong", "Doom Satellite",
            lv => Loc.T("Mỗi " + Sp((7 - lv) + " giây") + ", vệ tinh bắn " + G("tia diệt vong") + " vào " + G("quái mạnh nhất") + " (ưu tiên trùm / tinh anh): " + P((90 + 90 * lv) + " sát thương") + " + nổ lan.",
                        "Every " + Sp((7 - lv) + "s") + " a satellite fires a " + G("doom beam") + " at the " + G("strongest enemy") + " (bosses first): " + P((90 + 90 * lv) + " damage") + " + splash."),
            new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.35f), new IconPart(0, 0, 10, 12, 90), new IconPart(2, 0, 40, 40, 26), new IconPart(0, -26, 40, 22, 8), new IconPart(0, 26, 40, 22, 8), new IconPart(4, 0, -38, 30, 30) }));
        l.Add(Legend("blackhole", "Lỗ Đen", "Black Hole",
            lv => Loc.T("Mỗi " + Sp((11 - 1.5f * lv) + " giây") + " mở " + G("lỗ đen") + " giữa đám quái đông nhất: " + G("hút cả đàn vào giữa") + ", gây sát thương liên tục rồi " + P("sụp đổ thành vụ nổ") + ". Bán kính " + A((3.2f + 0.6f * lv).ToString("0.#")) + ".",
                        "Every " + Sp((11 - 1.5f * lv) + "s") + " opens a " + G("black hole") + " in the densest pack: " + G("pulls enemies in") + ", grinds them, then " + P("collapses into a blast") + ". Radius " + A((3.2f + 0.6f * lv).ToString("0.#")) + "."),
            new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.4f), new IconPart(4, 0, 0, 86, 86), new IconPart(5, 0, 0, 62, 62), new IconPart(1, 0, 0, 40, 40), new IconPart(1, 0, 0, 22, 22, 0, true) }));
        l.Add(Legend("meteor", "Mưa Sao Băng", "Meteor Shower",
            lv => Loc.T("Mỗi " + Sp((9 - lv) + " giây") + ", " + G((2 + 2 * lv) + " thiên thạch") + " rơi xuống đầu quái, mỗi viên " + P((30 + 25 * lv) + " sát thương") + " diện rộng.",
                        "Every " + Sp((9 - lv) + "s") + ", " + G((2 + 2 * lv) + " meteors") + " crash onto enemies for " + P((30 + 25 * lv) + " area damage") + " each."),
            new[] { new IconPart(6, -14, -14, 70, 70, 0, false, 0.5f), new IconPart(1, -16, -16, 40, 40), new IconPart(0, 16, 16, 12, 60, -45, false, 0.8f), new IconPart(0, 32, 4, 8, 34, -45, false, 0.6f), new IconPart(0, 4, 32, 8, 34, -45, false, 0.6f) }));
        l.Add(Legend("chain", "Phản Ứng Dây Chuyền", "Chain Reaction",
            lv => Loc.T("Quái bị hạ có " + G((10 + 10 * lv) + "% phát nổ") + " gây " + P((14 + 12 * lv) + " sát thương") + " xung quanh - " + G("nổ có thể kích nổ tiếp") + " cả đàn.",
                        "Slain enemies have a " + G((10 + 10 * lv) + "% chance to explode") + " for " + P((14 + 12 * lv) + " damage") + " - " + G("blasts can chain") + " through the swarm."),
            new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.3f), new IconPart(4, -22, -14, 38, 38), new IconPart(4, 20, -18, 30, 30), new IconPart(4, 0, 22, 34, 34), new IconPart(1, -22, -14, 14, 14), new IconPart(1, 20, -18, 10, 10), new IconPart(1, 0, 22, 12, 12) }));
        l.Add(Legend("timestop", "Ngưng Đọng Thời Gian", "Time Stop",
            lv => Loc.T("Mỗi " + Sp((32 - 4 * lv) + " giây") + " " + G("đóng băng thời gian") + " " + Sp((2 + 0.5f * lv) + " giây") + ": mọi quái thường đứng im, không gây sát thương.",
                        "Every " + Sp((32 - 4 * lv) + "s") + ", " + G("freezes time") + " for " + Sp((2 + 0.5f * lv) + "s") + ": regular enemies stop and deal no damage."),
            new[] { new IconPart(4, 0, 0, 84, 84), new IconPart(0, 0, 14, 8, 30), new IconPart(0, 12, 0, 26, 8), new IconPart(1, 0, 0, 14, 14), new IconPart(3, 0, 50, 18, 14, 180), new IconPart(3, 0, -50, 18, 14) }));
        l.Add(Legend("phoenix", "Giao Thức Phượng Hoàng", "Phoenix Protocol",
            lv => Loc.T("Nhận " + G("+1 lần hồi sinh") + ": khi bị hạ, robot " + H("sống lại với 50% máu") + ", bất tử 2.5 giây và phát " + P("sóng lửa") + " thổi bay mọi quái xung quanh.",
                        "Gain " + G("+1 revive") + ": when destroyed, the robot " + H("returns with 50% HP") + ", 2.5s of invulnerability and a " + P("fire wave") + " that blasts enemies away."),
            new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.4f), new IconPart(3, 0, 6, 34, 60), new IconPart(3, -30, 10, 30, 46, 35), new IconPart(3, 30, 10, 30, 46, -35), new IconPart(2, 0, -30, 26, 30) }));
        l.Add(Legend("berserk", "Lõi Cuồng Nộ", "Berserk Core",
            lv => Loc.T("Càng mất máu càng mạnh: tới " + P("+" + (25 + 25 * lv) + "% sát thương") + " khi còn " + H("dưới 50% máu") + ". Liều mạng để bùng nổ!",
                        "The lower your HP, the harder you hit: up to " + P("+" + (25 + 25 * lv) + "% damage") + " " + H("below 50% HP") + ". Live dangerously!"),
            new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.4f), new IconPart(2, 0, 0, 56, 76), new IconPart(3, 0, 6, 26, 34, 0, true), new IconPart(0, 0, -22, 8, 12, 0, true) }));
    }

    static UpgradeDef Legend(string id, string vi, string en, System.Func<int, string> desc, IconPart[] icon)
    {
        return new UpgradeDef { id = id, kind = UpKind.Legendary, maxLevel = 3, weight = 0.75f, name = () => Loc.T(vi, en), desc = desc, icon = icon };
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
