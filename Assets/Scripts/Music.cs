using UnityEngine;

// =====================================================================
//  MUSIC.CS - nhạc nền, lấy file từ RustfallSkin:
//   - Menu chính / màn thua: musicMenu ("Airy")
//   - Trong trận:            musicBattle ("Space Battle")
//  Chuyển bài bằng cách giảm dần bài cũ, tăng dần bài mới (crossfade).
//  Tạm dừng / chọn thẻ: nhạc nhỏ lại và bị "bóp tiếng" (lọc âm cao) cho có chiều sâu.
//  Trình phát sống suốt phiên chơi (không bị huỷ khi Chơi lại) để nhạc không bị ngắt.
// =====================================================================
public class Music : MonoBehaviour
{
    static Music I;

    AudioSource a, b;              // 2 nguồn để crossfade
    AudioLowPassFilter fa, fb;
    AudioSource cur;               // nguồn đang phát bài hiện tại
    AudioClip want;

    const float FadeSpeed = 0.6f;  // ~1.7 giây để chuyển bài

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (I != null) return;
        var go = new GameObject("Music");
        DontDestroyOnLoad(go);
        I = go.AddComponent<Music>();
    }

    void Awake()
    {
        a = MakeSource("Track A", out fa);
        b = MakeSource("Track B", out fb);
        cur = a;
    }

    AudioSource MakeSource(string name, out AudioLowPassFilter filter)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.priority = 0;                       // nhạc không bị hiệu ứng âm thanh chiếm chỗ
        filter = go.AddComponent<AudioLowPassFilter>();
        filter.cutoffFrequency = 22000f;
        return s;
    }

    void Update()
    {
        var skin = UiKit.Skin;
        if (skin == null) return;

        // bài cần phát theo trạng thái game
        AudioClip target = Run.Playing ? skin.musicBattle : skin.musicMenu;
        if (target == null) target = skin.musicMenu != null ? skin.musicMenu : skin.musicBattle;

        if (target != want)
        {
            want = target;
            if (want != null && cur.clip != want)
            {
                // chuyển sang nguồn còn lại và phát bài mới từ đầu
                var next = cur == a ? b : a;
                next.clip = want;
                next.volume = 0f;
                next.Play();
                cur = next;
            }
        }

        float dt = Time.unscaledDeltaTime;
        // nhạc menu (Airy) nhẹ nên dùng hệ số riêng to hơn nhạc chiến đấu
        float gain = Run.Playing ? skin.battleMusicGain : skin.menuMusicGain;
        float full = skin.musicVolume * gain * Settings.Music;
        // thua trận: nhạc menu nhỏ hơn một chút
        if (Run.Over) full *= 0.7f;
        bool muffled = Run.Paused || Run.Frozen;
        if (muffled) full *= 0.55f;

        Step(a, a == cur ? full : 0f, dt);
        Step(b, b == cur ? full : 0f, dt);

        float cutoff = muffled ? 1100f : 22000f;
        fa.cutoffFrequency = Mathf.Lerp(fa.cutoffFrequency, cutoff, dt * 6f);
        fb.cutoffFrequency = fa.cutoffFrequency;
    }

    static void Step(AudioSource s, float target, float dt)
    {
        s.volume = Mathf.MoveTowards(s.volume, target, dt * FadeSpeed);
        if (s.volume <= 0.001f && target <= 0f && s.isPlaying) s.Stop();
    }
}
