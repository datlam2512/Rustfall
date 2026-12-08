using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  BOOT.CS - điểm khởi động của cả game (thư mục Core/ là "bộ khung": Boot, Run, Ticker, Art, Inp).
//  - Bấm Play: Boot tự dựng lượt chơi. Nếu trong Scene đã có World / Player
//    (do menu Rustfall > Dựng map tạo ra) thì dùng lại, chưa có thì tự tạo.
//  - Ở chế độ Edit: World và Player tự vẽ ra để bạn NHÌN THẤY map trong Scene.
// =====================================================================

// ---- Boot: tự khởi động game và tạo lại game khi chơi lại ----
public static class Boot
{
    class Entry { public int order; public System.Action action; }
    static readonly List<Entry> entries = new List<Entry>();

    // true = chơi lại thẳng vào trận (bỏ qua menu chính)
    public static bool SkipMenu;

    // Gốc chứa các vật thể sinh ra trong lượt chơi (quái, đạn, năng lượng...).
    // Chơi lại = xoá gốc rồi dựng lại. World/Player đặt sẵn trong Scene KHÔNG nằm ở đây.
    public static Transform Root;

    // Các file khác gọi hàm này để "đăng ký" việc cần làm khi game bắt đầu.
    // Số order nhỏ chạy trước. (World = 0, Player = 10)
    public static void Register(int order, System.Action action)
    {
        entries.Add(new Entry { order = order, action = action });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearOld() { entries.Clear(); Root = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartGame()
    {
        // Bản export: khoá theo tần số màn hình (VSync) -> mượt, không chạy 500+ FPS làm nóng máy
        QualitySettings.vSyncCount = 1;
        Application.targetFrameRate = -1;
        Rebuild();
    }

    static void Rebuild()
    {
        Run.Reset();
        Root = new GameObject("Game (runtime)").transform;
        Root.gameObject.AddComponent<Ticker>();
        entries.Sort((a, b) => a.order.CompareTo(b.order));
        foreach (var e in entries) e.action();
        if (!Run.HoldStart) Run.Begin();
    }

    public static void Restart()
    {
        if (Root != null) Object.Destroy(Root.gameObject);
        Rebuild();
    }

    // Tạo một vật thể mới. parent = null -> nằm dưới Root (nếu đang chơi).
    public static GameObject New(string name, Transform parent = null)
    {
        var go = new GameObject(name);
        Transform p = parent != null ? parent : Root;
        if (p != null) go.transform.SetParent(p, false);
        Art.MarkGenerated(go);
        return go;
    }
}
