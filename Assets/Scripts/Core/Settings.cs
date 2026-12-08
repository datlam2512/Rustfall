using UnityEngine;

// =====================================================================
//  SETTINGS.CS - cài đặt người chơi + thành tích, lưu bằng PlayerPrefs.
//  Gồm: âm lượng, hiển thị (cửa sổ, độ phân giải, VSync, FPS), tuỳ chọn chơi.
//  (ngôn ngữ nằm ở Loc.cs, giao diện bảng cài đặt nằm ở UI/Menus.cs)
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

    // =====================================================================
    //  HIỂN THỊ & HIỆU NĂNG
    //  - Chế độ cửa sổ + độ phân giải: Unity tự nhớ giữa các lần mở game
    //    (kể cả khi người chơi bấm Alt+Enter), nên ta chỉ ĐỌC trạng thái hiện tại
    //    từ Screen và GHI khi người chơi đổi - không lưu trùng vào PlayerPrefs.
    //  - VSync, giới hạn FPS, hiện FPS, tự tạm dừng: lưu bằng PlayerPrefs.
    // =====================================================================
    public static readonly int[] FpsCaps = { 30, 60, 120, 144, 165, 240, 0 };   // 0 = không giới hạn
    static bool vsync = true, showFps, pauseOnFocus = true;
    static int fpsCap = 1;   // chỉ số trong FpsCaps (mặc định 60)
    static bool frameLoaded;

    static void LoadFrame()
    {
        if (frameLoaded) return;
        frameLoaded = true;
        vsync = PlayerPrefs.GetInt("rf.vsync", 1) == 1;
        fpsCap = Mathf.Clamp(PlayerPrefs.GetInt("rf.fpscap", 1), 0, FpsCaps.Length - 1);
        showFps = PlayerPrefs.GetInt("rf.showfps", 0) == 1;
        pauseOnFocus = PlayerPrefs.GetInt("rf.focuspause", 1) == 1;
    }

    public static bool VSync { get { LoadFrame(); return vsync; } set { LoadFrame(); vsync = value; ApplyFrameRate(); Notify(); } }
    public static int FpsCapIndex { get { LoadFrame(); return fpsCap; } set { LoadFrame(); fpsCap = (value % FpsCaps.Length + FpsCaps.Length) % FpsCaps.Length; ApplyFrameRate(); Notify(); } }
    public static bool ShowFps { get { LoadFrame(); return showFps; } set { LoadFrame(); showFps = value; Notify(); } }
    public static bool PauseOnFocusLost { get { LoadFrame(); return pauseOnFocus; } set { LoadFrame(); pauseOnFocus = value; Notify(); } }

    // VSync bật -> khoá theo tần số màn hình (bỏ qua giới hạn FPS).
    // VSync tắt -> dùng giới hạn FPS đã chọn (0 = chạy hết tốc lực).
    public static void ApplyFrameRate()
    {
        LoadFrame();
        QualitySettings.vSyncCount = vsync ? 1 : 0;
        int cap = FpsCaps[fpsCap];
        Application.targetFrameRate = vsync ? -1 : (cap > 0 ? cap : -1);
    }

    // ---- Chế độ cửa sổ ----
    // Toàn màn hình = cửa sổ không viền phủ kín màn hình, LUÔN dùng độ phân giải gốc
    // của màn hình đang hiển thị game (2K -> 2560x1440, Full HD -> 1920x1080...).
    // Cửa sổ = người chơi chọn kích thước cửa sổ.
    public enum WindowMode { Fullscreen = 0, Windowed = 1 }

    public static WindowMode CurrentWindowMode
    {
        get { return Screen.fullScreenMode == FullScreenMode.Windowed ? WindowMode.Windowed : WindowMode.Fullscreen; }
    }

    // Độ phân giải gốc của màn hình đang chứa cửa sổ game
    public static Vector2Int NativeResolution
    {
        get
        {
            var d = Screen.mainWindowDisplayInfo;
            if (d.width > 0 && d.height > 0) return new Vector2Int(d.width, d.height);
            return new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
        }
    }

    // ---- Kích thước cửa sổ (chỉ dùng ở chế độ Cửa sổ) ----
    static readonly System.Collections.Generic.List<Vector2Int> resList = new System.Collections.Generic.List<Vector2Int>();

    // Các kích thước vừa với màn hình hiện tại (không trùng, nhỏ -> lớn, tối thiểu 800x600)
    public static System.Collections.Generic.List<Vector2Int> WindowSizes()
    {
        resList.Clear();
        var work = Screen.mainWindowDisplayInfo.workArea;
        int maxW = work.width > 0 ? work.width : NativeResolution.x;
        int maxH = work.height > 0 ? work.height : NativeResolution.y;
        foreach (var r in Screen.resolutions)
        {
            var v = new Vector2Int(r.width, r.height);
            if (v.x < 800 || v.y < 600 || v.x > maxW || v.y > maxH || resList.Contains(v)) continue;
            resList.Add(v);
        }
        if (resList.Count == 0) resList.Add(new Vector2Int(Mathf.Min(1280, maxW), Mathf.Min(720, maxH)));
        resList.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return resList;
    }

    public static Vector2Int CurrentResolution { get { return new Vector2Int(Screen.width, Screen.height); } }

    public static void ApplyDisplay(WindowMode mode, Vector2Int windowSize)
    {
        if (mode == WindowMode.Fullscreen)
        {
            var n = NativeResolution;
            Screen.SetResolution(n.x, n.y, FullScreenMode.FullScreenWindow);
        }
        else Screen.SetResolution(windowSize.x, windowSize.y, FullScreenMode.Windowed);
    }

    // "1920 x 1080  (16:9)"
    public static string ResolutionLabel(Vector2Int r)
    {
        return r.x + " x " + r.y + "  (" + AspectName(r.x, r.y) + ")";
    }

    public static string AspectName(int w, int h)
    {
        float a = (float)w / h;
        if (Mathf.Abs(a - 16f / 9f) < 0.02f) return "16:9";
        if (Mathf.Abs(a - 16f / 10f) < 0.02f) return "16:10";
        if (Mathf.Abs(a - 4f / 3f) < 0.02f) return "4:3";
        if (Mathf.Abs(a - 5f / 4f) < 0.02f) return "5:4";
        if (Mathf.Abs(a - 32f / 9f) < 0.03f) return "32:9";
        if (a > 2.3f && a < 2.45f) return "21:9";
        int g = Gcd(w, h);
        return (w / g) + ":" + (h / g);
    }

    static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return a; }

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
        LoadFrame();
        PlayerPrefs.SetInt("rf.vsync", vsync ? 1 : 0);
        PlayerPrefs.SetInt("rf.fpscap", fpsCap);
        PlayerPrefs.SetInt("rf.showfps", showFps ? 1 : 0);
        PlayerPrefs.SetInt("rf.focuspause", pauseOnFocus ? 1 : 0);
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
