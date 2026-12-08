using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  DISPLAYMANAGER.CS - giữ cửa sổ game đúng màn hình, đúng độ phân giải.
//  (Chỉ chạy trong bản build; trong Unity Editor không làm gì.)
//
//  Vấn đề với máy nhiều màn hình:
//   - Unity nhớ màn hình của lần chơi trước -> game có thể mở ở màn phụ.
//   - Kéo / Alt+Enter sang màn khác thì game vẫn giữ độ phân giải của màn cũ
//     (VD mở ở màn Full HD rồi sang màn 2K vẫn chỉ 1920x1080, ảnh bị nhoè/lệch màu).
//
//  Cách xử lý:
//   1. Khi mở game: chuyển cửa sổ sang MÀN HÌNH CHÍNH của Windows.
//   2. Ở chế độ Toàn màn hình: luôn đặt độ phân giải = độ phân giải gốc của màn
//      đang chứa game. Nếu game bị chuyển sang màn khác -> đặt lại (tạo lại
//      swapchain đúng định dạng màu của màn mới).
//   3. Tắt xuất HDR nếu vì lý do nào đó nó đang bật (game được làm cho màn SDR).
// =====================================================================
public class DisplayManager : MonoBehaviour
{
#if !UNITY_EDITOR
    static DisplayManager inst;
#endif
    readonly List<DisplayInfo> displays = new List<DisplayInfo>();
    DisplayInfo lastDisplay;
    FullScreenMode lastMode;
    bool ready;
    float checkT;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
#if !UNITY_EDITOR
        if (inst != null) return;
        var go = new GameObject("Display Manager");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<DisplayManager>();
#endif
    }

    IEnumerator Start()
    {
        DisableHdr();

        // 1. đưa cửa sổ về màn hình chính
        Screen.GetDisplayLayout(displays);
        int primary = PrimaryIndex(displays);
        if (primary >= 0 && !SameDisplay(Screen.mainWindowDisplayInfo, displays[primary]))
        {
            var d = displays[primary];
            var pos = Screen.fullScreenMode == FullScreenMode.Windowed
                ? new Vector2Int(Mathf.Max(0, (d.width - Screen.width) / 2), Mathf.Max(0, (d.height - Screen.height) / 2))
                : Vector2Int.zero;
            yield return Screen.MoveMainWindowTo(d, pos);
            yield return null;
        }

        // 2. toàn màn hình -> độ phân giải gốc của màn đó
        FitFullscreen();
        yield return null;
        Remember();
        ready = true;
    }

    void Update()
    {
        if (!ready) return;
        checkT -= Time.unscaledDeltaTime;
        if (checkT > 0f) return;
        checkT = 0.5f;

        var cur = Screen.mainWindowDisplayInfo;
        bool movedScreen = !SameDisplay(cur, lastDisplay);
        bool becameFullscreen = lastMode == FullScreenMode.Windowed && Screen.fullScreenMode != FullScreenMode.Windowed;
        if (movedScreen || becameFullscreen)
        {
            DisableHdr();
            FitFullscreen();
        }
        Remember();
    }

    void Remember()
    {
        lastDisplay = Screen.mainWindowDisplayInfo;
        lastMode = Screen.fullScreenMode;
    }

    // Đang toàn màn hình mà độ phân giải khác màn hình gốc -> đặt lại cho khớp
    static void FitFullscreen()
    {
        if (Screen.fullScreenMode == FullScreenMode.Windowed) return;
        var n = Settings.NativeResolution;
        if (Screen.width != n.x || Screen.height != n.y || Screen.fullScreenMode != FullScreenMode.FullScreenWindow)
            Screen.SetResolution(n.x, n.y, FullScreenMode.FullScreenWindow);
    }

    static void DisableHdr()
    {
        var hdr = HDROutputSettings.main;
        if (hdr != null && hdr.available && hdr.active) hdr.RequestHDRModeChange(false);
    }

    // Màn hình chính của Windows là màn có góc trên-trái ở toạ độ (0,0).
    // workArea không tính thanh taskbar nên kiểm tra theo kiểu "chứa điểm (0,0)".
    static int PrimaryIndex(List<DisplayInfo> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            var d = list[i];
            int top = d.workArea.y - (d.height - d.workArea.height);
            int left = d.workArea.x - (d.width - d.workArea.width);
            if (left <= 0 && left + d.width > 0 && top <= 0 && top + d.height > 0) return i;
        }
        return list.Count > 0 ? 0 : -1;
    }

    static bool SameDisplay(DisplayInfo a, DisplayInfo b)
    {
        return a.name == b.name && a.width == b.width && a.height == b.height && a.workArea.Equals(b.workArea);
    }
}
