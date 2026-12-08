using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  BASEUPGRADES.CS - nâng cấp CĂN CỨ (vĩnh viễn, giữ qua các trận).
//  Phế liệu nhặt được trong trận được cộng vào kho căn cứ khi kết thúc.
//  Mở từ menu chính > CĂN CỨ. Hiệu lực áp vào robot ngay đầu mỗi trận.
// =====================================================================
public static class BaseUpgrades
{
    public class Def
    {
        public string id;
        public int max;
        public int[] cost;                       // giá cho từng cấp
        public System.Func<string> name;
        public System.Func<int, string> effect;   // mô tả tổng hiệu lực ở cấp n
        public IconPart[] icon;
        public Color color;
    }

    static List<Def> all;
    public static List<Def> All { get { if (all == null) all = Build(); return all; } }

    public static int Level(string id) { return PlayerPrefs.GetInt("rf.base." + id, 0); }

    // Giá cấp tiếp theo, -1 nếu đã tối đa
    public static int NextCost(Def d)
    {
        int l = Level(d.id);
        return l >= d.max ? -1 : d.cost[l];
    }

    public static bool Buy(Def d)
    {
        int c = NextCost(d);
        if (c < 0 || Settings.ScrapBank < c) return false;
        Settings.SpendScrap(c);
        PlayerPrefs.SetInt("rf.base." + d.id, Level(d.id) + 1);
        PlayerPrefs.Save();
        return true;
    }

    // Áp toàn bộ nâng cấp căn cứ vào chỉ số robot đầu trận
    public static void ApplyTo(Stats s)
    {
        s.maxHp += 10f * Level("hull");
        s.moveSpeed *= 1f + 0.04f * Level("engine");
        s.damage += 0.05f * Level("core");
        s.cooldown *= 1f - 0.03f * Level("cooling");
        s.energyGain += 0.06f * Level("storage");
        s.regen += 0.2f * Level("repair");
    }

    public static int BonusRerolls { get { return Level("reroll"); } }
    // Ăng-ten Thu Hồi: tăng hiệu quả của thẻ Nam Châm Hút (không tự cho tầm hút)
    public static float MagnetBoost { get { return 1f + 0.15f * Level("magnet"); } }

    static string G(string t) { return "<color=#F7D774>" + t + "</color>"; }

    static List<Def> Build()
    {
        int[] cheap = { 15, 30, 50, 80, 120 };
        int[] mid = { 20, 40, 70, 110, 160 };
        return new List<Def>
        {
            new Def { id = "hull", max = 5, cost = cheap, color = new Color(0.45f, 1f, 0.6f),
                name = () => Loc.T("Vỏ Giáp Cường Hoá", "Reinforced Hull"),
                effect = l => Loc.T("Máu tối đa ", "Max HP ") + G("+" + (10 * l)),
                icon = new[] { new IconPart(2, 0, 0, 70, 84), new IconPart(2, 0, 0, 44, 56, 0, true), new IconPart(0, 0, 0, 10, 30), new IconPart(0, 0, 0, 30, 10) } },
            new Def { id = "engine", max = 5, cost = cheap, color = new Color(0.45f, 0.85f, 1f),
                name = () => Loc.T("Động Cơ Cải Tiến", "Tuned Engine"),
                effect = l => Loc.T("Tốc độ chạy ", "Move speed ") + G("+" + (4 * l) + "%"),
                icon = new[] { new IconPart(3, 18, 0, 40, 44, -90), new IconPart(3, -8, 0, 40, 44, -90, false, 0.55f), new IconPart(3, -34, 0, 40, 44, -90, false, 0.25f) } },
            new Def { id = "core", max = 5, cost = mid, color = new Color(1f, 0.62f, 0.3f),
                name = () => Loc.T("Lõi Vũ Khí", "Weapon Core"),
                effect = l => Loc.T("Sát thương ", "Damage ") + G("+" + (5 * l) + "%"),
                icon = new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.35f), new IconPart(2, 0, 0, 52, 74), new IconPart(2, 0, 0, 24, 36, 0, true) } },
            new Def { id = "cooling", max = 5, cost = mid, color = new Color(0.5f, 0.95f, 0.95f),
                name = () => Loc.T("Hệ Thống Tản Nhiệt", "Cooling System"),
                effect = l => Loc.T("Thời gian hồi ", "Cooldown ") + G("-" + (3 * l) + "%"),
                icon = new[] { new IconPart(0, 0, 0, 10, 80), new IconPart(0, 0, 0, 10, 80, 60), new IconPart(0, 0, 0, 10, 80, -60), new IconPart(1, 0, 0, 22, 22, 0, true) } },
            new Def { id = "magnet", max = 3, cost = new[] { 10, 25, 45 }, color = new Color(1f, 0.45f, 0.45f),
                name = () => Loc.T("Ăng-ten Thu Hồi", "Salvage Antenna"),
                effect = l => Loc.T("Thẻ Nam Châm Hút mạnh hơn ", "Magnet Coil card ") + G("+" + (15 * l) + "%"),
                icon = new[] { new IconPart(4, 0, 6, 70, 70), new IconPart(0, 0, -16, 74, 46, 0, true), new IconPart(0, -26, -14, 16, 26), new IconPart(0, 26, -14, 16, 26) } },
            new Def { id = "storage", max = 5, cost = mid, color = new Color(1f, 0.85f, 0.35f),
                name = () => Loc.T("Pin Dự Trữ", "Reserve Battery"),
                effect = l => Loc.T("Năng lượng nhận ", "Energy gain ") + G("+" + (6 * l) + "%"),
                icon = new[] { new IconPart(0, 0, -4, 44, 72), new IconPart(0, 0, 36, 18, 8), new IconPart(0, 0, -4, 30, 58, 0, true), new IconPart(0, 0, -18, 30, 28) } },
            new Def { id = "repair", max = 3, cost = new[] { 25, 50, 90 }, color = new Color(0.55f, 1f, 0.5f),
                name = () => Loc.T("Nano Bảo Trì", "Maintenance Nanites"),
                effect = l => Loc.T("Hồi máu ", "Regen ") + G("+" + (0.2f * l).ToString("0.0") + "/s"),
                icon = new[] { new IconPart(5, 0, 0, 86, 86), new IconPart(0, 0, 0, 18, 56), new IconPart(0, 0, 0, 56, 18) } },
            new Def { id = "reroll", max = 3, cost = new[] { 30, 60, 100 }, color = new Color(0.78f, 0.6f, 1f),
                name = () => Loc.T("Máy Quét Thẻ", "Card Scanner"),
                effect = l => Loc.T("Lượt đổi thẻ ", "Rerolls ") + G("+" + l),
                icon = new[] { new IconPart(0, -10, 8, 40, 56, 12), new IconPart(0, 10, -6, 40, 56, -8, false, 0.6f), new IconPart(4, 26, 26, 30, 30) } },
        };
    }
}
