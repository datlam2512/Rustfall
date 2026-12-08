using UnityEngine;

// =====================================================================
//  SFX.CS - âm thanh của game (lấy file từ RustfallSkin).
//  - Sfx.Play(Snd.Shoot): phát 1 hiệu ứng, chọn ngẫu nhiên trong danh sách,
//    lệch cao độ nhẹ cho đỡ nhàm, giới hạn tần suất để không bị ồn.
//  - Tiếng nền lặp lại (ambience).
//  - Âm lượng lấy từ Settings (bảng Cài đặt khi bấm ESC).
// =====================================================================
public enum Snd { Shoot, Missile, Explode, Zap, Saw, EnemyDie, EliteDie, Hurt, Pickup, LevelUp, CardPick, Heal, GameOver, Click, Evolve, Beam, Hit, Block, Crate }

public class Sfx : MonoBehaviour
{
    const int Voices = 20;

    //                                   Shoot Missile Explode Zap  Saw   Die   Elite Hurt  Pick  LvUp  Card  Heal  Over  Click
    //                                   ... Evolve Beam
    static readonly float[] Volume =   { 0.20f, 0.35f, 0.45f, 0.35f, 0.22f, 0.28f, 0.75f, 0.55f, 0.16f, 0.6f, 0.5f, 0.5f, 0.75f, 0.4f, 0.8f, 0.55f, 0.16f, 0.5f, 0.55f };
    static readonly float[] MinGap =   { 0.06f, 0.10f, 0.06f, 0.10f, 0.07f, 0.035f, 0f, 0.35f, 0.045f, 0f, 0f, 0.2f, 0f, 0.04f, 0f, 0.12f, 0.05f, 0.1f, 0f };
    static readonly float[] PitchVar = { 0.08f, 0.06f, 0.10f, 0.08f, 0.12f, 0.15f, 0f, 0.05f, 0.10f, 0f, 0.02f, 0f, 0f, 0.03f, 0f, 0.06f, 0.15f, 0.05f, 0.05f };

    static Sfx I;
    AudioSource[] voices;
    AudioSource amb;
    int next;
    readonly float[] last = new float[19];
    float ambBase;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg() { Boot.Register(5, () => Boot.New("Audio").AddComponent<Sfx>()); }

    void Awake()
    {
        I = this;
        if (Object.FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
        AudioListener.volume = Settings.Master;
        voices = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            voices[i] = s;
        }
        var skin = Skin;
        if (skin != null && skin.ambience != null)
        {
            amb = gameObject.AddComponent<AudioSource>();
            amb.clip = skin.ambience;
            amb.loop = true;
            ambBase = skin.ambienceVolume;
            amb.volume = ambBase * Settings.Ambience;
            amb.Play();
        }
    }

    void OnDestroy() { if (I == this) I = null; }

    void Update()
    {
        AudioListener.volume = Settings.Master;
        if (amb != null)
        {
            // ở menu tiếng máy móc nhỏ lại để nghe rõ nhạc
            amb.volume = ambBase * Settings.Ambience * (Run.InMenu ? 0.35f : 1f);
            amb.pitch = (Run.Frozen || Run.Paused) ? 0.85f : 1f;   // lúc chọn thẻ / tạm dừng tiếng nền trầm xuống
        }
    }

    static RustfallSkin Skin
    {
        get
        {
            var w = World.Instance != null ? World.Instance : Object.FindAnyObjectByType<World>();
            return w != null ? w.skin : null;
        }
    }

    static AudioClip[] ClipsFor(Snd s, RustfallSkin k)
    {
        switch (s)
        {
            case Snd.Shoot: return k.sfxShoot;
            case Snd.Missile: return k.sfxMissile;
            case Snd.Explode: return k.sfxExplode;
            case Snd.Zap: return k.sfxZap;
            case Snd.Saw: return k.sfxSaw;
            case Snd.EnemyDie: return k.sfxEnemyDie;
            case Snd.EliteDie: return k.sfxEliteDie;
            case Snd.Hurt: return k.sfxHurt;
            case Snd.Pickup: return k.sfxPickup;
            case Snd.LevelUp: return k.sfxLevelUp;
            case Snd.CardPick: return k.sfxCardPick;
            case Snd.Heal: return k.sfxHeal;
            case Snd.GameOver: return k.sfxGameOver;
            case Snd.Evolve: return k.sfxLevelUp;
            case Snd.Beam: return k.sfxExplode;
            case Snd.Hit: return k.sfxHit;
            case Snd.Block: return k.sfxBlock;
            case Snd.Crate: return k.sfxCrate;
            default: return k.sfxClick;
        }
    }

    public static void Play(Snd s, float volumeScale = 1f)
    {
        if (I == null || Settings.Sfx <= 0.001f) return;
        var skin = Skin;
        if (skin == null) return;
        var clips = ClipsFor(s, skin);
        if (clips == null || clips.Length == 0) return;
        int idx = (int)s;
        float now = Time.unscaledTime;
        if (now - I.last[idx] < MinGap[idx]) return;
        I.last[idx] = now;

        var clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;
        var v = I.voices[I.next];
        I.next = (I.next + 1) % Voices;
        v.clip = clip;
        v.volume = Volume[idx] * volumeScale * Settings.Sfx;
        v.pitch = 1f + Random.Range(-PitchVar[idx], PitchVar[idx]);
        if (s == Snd.Evolve) v.pitch = 0.8f;          // tiến hoá: trầm và vang hơn
        if (s == Snd.Beam) v.pitch = 0.7f;            // pháo kích: nổ trầm
        v.Play();
    }
}
