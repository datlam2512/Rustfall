using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// =====================================================================
//  RUSTFALLSKIN - "bộ áo" của game: nơi gắn ảnh thật (Kenney...) vào map.
//  - Ô nào có ảnh -> dùng ảnh. Ô nào để trống -> vẽ hình bằng code như cũ.
//  - Gắn file này vào ô "Skin" của World. Sửa xong là Scene tự vẽ lại.
// =====================================================================
[CreateAssetMenu(menuName = "Rustfall/Skin", fileName = "RustfallSkin")]
public class RustfallSkin : ScriptableObject
{
    [System.Serializable]
    public class BiomeArt
    {
        [Tooltip("Ô gạch mặt đất (chọn ngẫu nhiên). Để trống = tự tạo ô màu")]
        public Sprite[] groundTiles;
        [Tooltip("Nhuộm màu ô gạch để phân biệt vùng")]
        public Color groundTint = Color.white;
        [Tooltip("Vật cản (đá, pha lê, nấm, sắt vụn...)")]
        public Sprite[] obstacles;
        public Color obstacleTint = Color.white;
        [Tooltip("Trang trí nhỏ, không chặn đường")]
        public Sprite[] decor;
        public Color decorTint = Color.white;
    }

    [Header("Mặt đất")]
    [Tooltip("Bật: mặt đất ghép từ ô gạch bên dưới. Tắt: mặt đất vẽ bằng code (mép vùng tự nhiên, có hố)")]
    public bool useTileGround = false;
    [Tooltip("Kích thước 1 ô gạch, tính bằng ô bản đồ")]
    [Range(1f, 4f)] public float tileWorldSize = 2f;

    [Header("Theo từng vùng")]
    public BiomeArt crashSite = new BiomeArt();
    public BiomeArt rustDunes = new BiomeArt();
    public BiomeArt crystalField = new BiomeArt();
    public BiomeArt toxicMarsh = new BiomeArt();
    public BiomeArt scrapYard = new BiomeArt();

    [Header("Công trình")]
    [Tooltip("Nhuộm tàu rơi + trạm phát sóng")]
    public Color structureTint = Color.white;
    public Sprite crashPod;
    public Sprite relayTower;
    public Sprite monsterNest;
    public Sprite toxicPool;
    public Sprite tarPit;
    [Tooltip("Thùng tiếp tế (để trống = vẽ bằng code)")]
    public Sprite supplyCrate;
    public Sprite[] borderRocks;
    public Color borderTint = new Color(0.55f, 0.5f, 0.55f);

    [Header("Robot người chơi")]
    public Sprite robot;
    public Color robotTint = Color.white;
    [Tooltip("Ảnh robot vẽ đầu hướng lên trên -> xoay theo hướng chạy")]
    public bool robotFacesUp = true;
    public bool rotateRobot = true;
    [Range(0.6f, 2f)] public float robotSize = 1f;

    [Header("Giao diện (Kenney UI Pack) - để trống = vẽ bằng code")]
    [Tooltip("Font chữ Latin (chỉ dùng khi chơi tiếng Anh vì font Kenney không có dấu tiếng Việt)")]
    public Font uiFontLatin;
    public Sprite uiBarBack;        // nền thanh máu / năng lượng
    public Sprite uiHpFill;
    public Sprite uiXpFill;
    public Sprite uiButton;         // nút sáng (chữ tối)
    public Sprite uiSlot;           // ô vũ khí / nâng cấp trên HUD
    public Sprite uiPanelHeader;    // bảng có tab màu đỏ (màn thua)
    public Sprite uiPanelHeaderAlt; // bảng có tab màu xanh (cài đặt, hướng dẫn)
    [Tooltip("Chiều cao tab màu của uiPanelHeader (px ảnh gốc)")]
    public float uiPanelHeaderBand = 24f;

    [Header("Âm thanh - mỗi ô có thể gắn nhiều file, game chọn ngẫu nhiên")]
    public AudioClip[] sfxShoot;
    public AudioClip[] sfxMissile;
    public AudioClip[] sfxExplode;
    public AudioClip[] sfxZap;
    public AudioClip[] sfxSaw;
    public AudioClip[] sfxEnemyDie;
    public AudioClip[] sfxEliteDie;
    public AudioClip[] sfxHurt;
    public AudioClip[] sfxPickup;
    public AudioClip[] sfxLevelUp;
    public AudioClip[] sfxCardPick;
    public AudioClip[] sfxHeal;
    public AudioClip[] sfxGameOver;
    public AudioClip[] sfxClick;
    [Header("Nhạc nền")]
    [Tooltip("Nhạc ở menu chính và màn thua")]
    public AudioClip musicMenu;
    [Tooltip("Nhạc trong trận chiến đấu")]
    public AudioClip musicBattle;
    [Range(0f, 1f)] public float musicVolume = 0.9f;
    [Tooltip("Hệ số riêng cho nhạc menu (bài nhẹ nên cần to hơn)")]
    [Range(0f, 1f)] public float menuMusicGain = 1f;
    [Tooltip("Hệ số riêng cho nhạc chiến đấu")]
    [Range(0f, 1f)] public float battleMusicGain = 0.75f;

    [Tooltip("Tiếng nền lặp lại (gió / máy móc hành tinh)")]
    public AudioClip ambience;
    [Range(0f, 1f)] public float ambienceVolume = 0.12f;

    // ---- Quái lắp ráp từ bộ phận (Kenney Monster Builder) ----
    [System.Serializable]
    public class MonsterLook
    {
        public Sprite body;
        public Sprite arm;          // để trống = không có tay
        public Sprite leg;
        public Sprite eye;
        [Range(1, 3)] public int eyes = 2;
        public Sprite mouth;
        public Sprite detail;       // sừng / ăng-ten / tai trên đầu
        [Range(0.6f, 1.6f)] public float size = 1f;
        [Tooltip("Cỡ mắt so với thân (nhỏ hơn = bớt hoạt hình)")]
        [Range(0.5f, 1.3f)] public float eyeScale = 1f;
        [Tooltip("Nhuộm thân + tay chân (dùng bộ phận màu trắng để màu lên chuẩn)")]
        public Color tint = Color.white;
        [Tooltip("Viền tối bao quanh cho hợp phong cách bản đồ")]
        public bool outline = true;
    }

    [HideInInspector] public int monsterPresetVersion;   // để tự cập nhật preset quái khi đổi phong cách

    [Header("Quái vật")]
    [Tooltip("TẮT (mặc định): quái nhìn từ trên xuống vẽ bằng code, hợp phong cách bản đồ.\nBẬT: dùng quái lắp ráp Kenney Monster Builder (kiểu hoạt hình nhìn thẳng).")]
    public bool useMonsterBuilder = false;
    public MonsterLook crawlerLook = new MonsterLook();
    public MonsterLook runnerLook = new MonsterLook();
    public MonsterLook bruteLook = new MonsterLook();

    public MonsterLook LookFor(string enemyId)
    {
        switch (enemyId)
        {
            case "crawler": return crawlerLook;
            case "runner": return runnerLook;
            default: return bruteLook;
        }
    }

    [Header("Âm thanh va chạm (Kenney Impact Sounds)")]
    public AudioClip[] sfxHit;      // đạn / vũ khí trúng quái
    public AudioClip[] sfxBlock;    // khiên / lá chắn chặn đòn
    public AudioClip[] sfxCrate;    // mở thùng tiếp tế

    public BiomeArt For(Biome b)
    {
        switch (b)
        {
            case Biome.RustDunes: return rustDunes;
            case Biome.CrystalField: return crystalField;
            case Biome.ToxicMarsh: return toxicMarsh;
            case Biome.ScrapYard: return scrapYard;
            default: return crashSite;
        }
    }

    // Có ít nhất 1 vùng gắn ô gạch -> dùng Tilemap cho mặt đất
    public bool HasGroundTiles
    {
        get
        {
            if (!useTileGround) return false;
            for (int i = 0; i < 5; i++)
            {
                var t = For((Biome)i).groundTiles;
                if (t != null && t.Length > 0) return true;
            }
            return false;
        }
    }

    public static Sprite Pick(Sprite[] list, System.Random rng)
    {
        if (list == null || list.Length == 0) return null;
        int start = rng.Next(list.Length);
        for (int i = 0; i < list.Length; i++)
        {
            var s = list[(start + i) % list.Length];
            if (s != null) return s;
        }
        return null;
    }

#if UNITY_EDITOR
    // Sửa skin -> map và robot trong Scene vẽ lại ngay
    void OnValidate()
    {
        EditorApplication.delayCall -= Refresh;
        EditorApplication.delayCall += Refresh;
    }

    void Refresh()
    {
        if (this == null || Application.isPlaying) return;
        var w = Object.FindAnyObjectByType<World>();
        if (w != null && w.skin == this) w.Build();
    }
#endif
}
