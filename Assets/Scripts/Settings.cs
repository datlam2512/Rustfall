using UnityEngine;

// =====================================================================
//  SETTINGS.CS - cài đặt người chơi + thành tích, lưu bằng PlayerPrefs.
//  (ngôn ngữ nằm ở Loc.cs)
// =====================================================================
public static class Settings
{
    static bool loaded;
    static float master = 0.8f, sfx = 1f, music = 0.7f, ambience = 0.6f;
    static bool damageNumbers = true, shake = true;

    public static event System.Action Changed;

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        master = PlayerPrefs.GetFloat("rf.master", 0.8f);
        sfx = PlayerPrefs.GetFloat("rf.sfx", 1f);
        music = PlayerPrefs.GetFloat("rf.music2", 0.7f);
        ambience = PlayerPrefs.GetFloat("rf.ambience", PlayerPrefs.GetFloat("rf.music", 0.6f));   // giá trị cũ của "Nhạc nền" chuyển sang tiếng môi trường
        damageNumbers = PlayerPrefs.GetInt("rf.dmgnum", 1) == 1;
        shake = PlayerPrefs.GetInt("rf.shake", 1) == 1;
    }

    public static float Master { get { Load(); return master; } set { Load(); master = Mathf.Clamp01(value); Notify(); } }
    public static float Sfx { get { Load(); return sfx; } set { Load(); sfx = Mathf.Clamp01(value); Notify(); } }
    public static float Music { get { Load(); return music; } set { Load(); music = Mathf.Clamp01(value); Notify(); } }
    public static float Ambience { get { Load(); return ambience; } set { Load(); ambience = Mathf.Clamp01(value); Notify(); } }
    public static bool DamageNumbers { get { Load(); return damageNumbers; } set { Load(); damageNumbers = value; Notify(); } }
    public static bool Shake { get { Load(); return shake; } set { Load(); shake = value; Notify(); } }

    static void Notify() { if (Changed != null) Changed(); }

    // Ghi xuống đĩa (gọi khi đóng bảng cài đặt)
    public static void Save()
    {
        Load();
        PlayerPrefs.SetFloat("rf.master", master);
        PlayerPrefs.SetFloat("rf.sfx", sfx);
        PlayerPrefs.SetFloat("rf.music2", music);
        PlayerPrefs.SetFloat("rf.ambience", ambience);
        PlayerPrefs.SetInt("rf.dmgnum", damageNumbers ? 1 : 0);
        PlayerPrefs.SetInt("rf.shake", shake ? 1 : 0);
        PlayerPrefs.Save();
    }

    // ---------------- Thành tích ----------------
    public static float BestTime { get { return PlayerPrefs.GetFloat("rf.best", 0f); } }
    public static int BestKills { get { return PlayerPrefs.GetInt("rf.bestkills", 0); } }
    public static int ScrapBank { get { return PlayerPrefs.GetInt("rf.bank", 0); } }
    public static int Runs { get { return PlayerPrefs.GetInt("rf.runs", 0); } }

    public static void SpendScrap(int amount)
    {
        PlayerPrefs.SetInt("rf.bank", Mathf.Max(0, ScrapBank - amount));
        PlayerPrefs.Save();
    }

    // Ghi kết quả 1 trận. Trả về true nếu lập kỷ lục thời gian mới.
    public static bool RecordRun(float time, int kills, int scrap)
    {
        bool record = time > BestTime;
        if (record) PlayerPrefs.SetFloat("rf.best", time);
        if (kills > BestKills) PlayerPrefs.SetInt("rf.bestkills", kills);
        PlayerPrefs.SetInt("rf.bank", ScrapBank + scrap);
        PlayerPrefs.SetInt("rf.runs", Runs + 1);
        PlayerPrefs.Save();
        return record;
    }

    public static string FormatTime(float seconds)
    {
        int t = Mathf.FloorToInt(seconds);
        return (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
    }
}
