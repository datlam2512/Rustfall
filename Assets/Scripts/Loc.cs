using UnityEngine;

// =====================================================================
//  LOC.CS - Đa ngôn ngữ Việt / Anh. Lựa chọn được lưu lại (PlayerPrefs).
//  Dùng: Loc.T("Tiếng Việt", "English")
// =====================================================================
public enum Lang { VI = 0, EN = 1 }

public static class Loc
{
    const string Key = "rustfall.lang";
    static bool loaded;
    static Lang current;

    public static event System.Action Changed;

    public static Lang Current
    {
        get
        {
            if (!loaded) { current = (Lang)PlayerPrefs.GetInt(Key, (int)Lang.VI); loaded = true; }
            return current;
        }
    }

    public static void Set(Lang l)
    {
        current = l;
        loaded = true;
        PlayerPrefs.SetInt(Key, (int)l);
        PlayerPrefs.Save();
        if (Changed != null) Changed();
    }

    public static void Toggle() { Set(Current == Lang.VI ? Lang.EN : Lang.VI); }

    public static string T(string vi, string en) { return Current == Lang.VI ? vi : en; }

    // ---- Màu từ khoá trong mô tả thẻ (giống kiểu thẻ nâng cấp của các game MOBA/roguelite) ----
    public const string Dmg = "#FF9F43";   // sát thương
    public const string Spd = "#6FD6FF";   // tốc độ / hồi chiêu
    public const string Hp = "#6BE38A";    // máu / hồi máu
    public const string Nrg = "#F7D774";   // năng lượng / phế liệu
    public const string Area = "#C39BFF";  // phạm vi / số lượng

    public static string C(string hex, string text) { return "<color=" + hex + ">" + text + "</color>"; }
}
