using UnityEngine;

// Các chỉ số của robot. Nâng cấp = thay đổi các con số này.
[System.Serializable]
public class Stats
{
    public float maxHp = 100f;        // máu tối đa
    public float moveSpeed = 5f;      // tốc độ chạy
    public float damage = 1f;         // hệ số sát thương (1 = 100%)
    public float cooldown = 1f;       // hệ số hồi chiêu (nhỏ hơn = bắn nhanh hơn)
    public float magnet = 0f;         // tầm hút năng lượng (0 = chỉ nhặt khi chạm; thẻ Nam Châm Hút tăng tầm này)
    public int extraProjectiles = 0;  // số đạn cộng thêm
    public float regen = 0f;          // hồi máu mỗi giây
    public float energyGain = 1f;     // hệ số nhận năng lượng
    public float area = 1f;           // hệ số tầm đánh
    public float crit = 0f;           // tỉ lệ chí mạng (x2 sát thương)
    public float thorns = 0f;         // sát thương phản lại quái chạm vào robot
    public int barrier = 0;           // cấp Lá Chắn Tái Tạo (0 = không có)
    public float killHeal = 0f;       // tỉ lệ hồi 2 máu mỗi khi hạ quái

    public Stats Clone() { return (Stats)MemberwiseClone(); }
}

// =====================================================================
//  PLAYER.CS - con robot của bạn.
//  - Đặt sẵn trong Scene (menu Rustfall > Dựng map) để thấy ngay ở chế độ Edit.
//  - Va chạm với vật cản của map, bị chậm / mất máu khi lội ao độc.
// =====================================================================
[ExecuteAlways]
[DisallowMultipleComponent]
public class Player : MonoBehaviour
{
    public static Player Instance;

    [Tooltip("Chỉ số gốc mỗi lượt chơi (chỉnh trong Inspector)")]
    public Stats BaseStats = new Stats();
    [System.NonSerialized] public Stats S = new Stats();   // chỉ số hiện tại (sau nâng cấp)

    public float Hp = 100f;
    public float Radius = 0.45f;
    public string BaseName = "R-01 Mini";
    public string Title = "";
    public Color BodyColor = new Color(0.35f, 0.8f, 1f);

    [System.NonSerialized] public SpriteRenderer Body;
    public Biome CurrentBiome { get; private set; }
    public bool InHazard { get; private set; }

    const string VisualName = "__Visual";
    Transform eye;
    Vector2 eyeDir = Vector2.up;
    float invuln;
    bool skinSprite;        // đang dùng ảnh robot từ skin
    bool rotateBody;
    float faceOffset;
    Color skinTint = Color.white;

    public string Form { get { return Title == "" ? BaseName : BaseName + " - " + Title; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg()
    {
        Boot.Register(10, () =>
        {
            if (Instance == null) Boot.New("Player").AddComponent<Player>();   // scene chưa có -> tự tạo
            Instance.ResetForRun();
            Run.OnLevelUp += () => { if (Instance != null) Instance.LevelUpHealNow(); };
        });
    }

    void OnEnable()
    {
        Instance = this;
        BuildVisual();
        if (Application.isPlaying) World.Target = transform;
    }

    void OnDisable()
    {
        if (!Application.isPlaying) ClearVisual();
        if (Instance == this) Instance = null;
    }

    // Về lại điểm xuất phát với chỉ số gốc (gọi mỗi lượt chơi)
    public void ResetForRun()
    {
        S = BaseStats.Clone();
        S.magnet = 0f;                    // không có tầm hút sẵn: phải chạm vào mới nhặt, muốn hút thì chọn thẻ Nam Châm Hút
        BaseUpgrades.ApplyTo(S);          // nâng cấp căn cứ (vĩnh viễn)
        Hp = S.maxHp;
        invuln = 0f;
        ShieldT = 0f;
        OverdriveT = 0f;
        barrierCd = 0f;
        transform.position = World.PlayerSpawn;
        World.Target = transform;
        if (Body == null) BuildVisual();
        Body.color = skinSprite ? skinTint : BodyColor;
        SetTier(0);
    }

    // ---------------- Hình robot (vẽ bằng code) ----------------
    void ClearVisual()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var c = transform.GetChild(i);
            if (c.name == VisualName) Art.Kill(c.gameObject);
        }
    }

    // Lấy skin từ World (World có thể chưa bật khi Player bật trước)
    static RustfallSkin CurrentSkin()
    {
        var w = World.Instance != null ? World.Instance : Object.FindAnyObjectByType<World>();
        return w != null ? w.skin : null;
    }

    public void RebuildVisual() { BuildVisual(); }

    void BuildVisual()
    {
        ClearVisual();
        eye = null;
        skinSprite = false;
        var v = Boot.New(VisualName, transform).transform;
        var skin = CurrentSkin();
        if (skin != null && skin.robot != null)
        {
            // Robot dùng ảnh thật (Kenney...)
            skinSprite = true;
            faceOffset = skin.robotFacesUp ? -90f : 0f;
            rotateBody = skin.rotateRobot;
            Art.Put(v, "Shadow", Art.Circle, new Color(0, 0, 0, 0.35f), new Vector2(0.05f, -0.12f), new Vector2(0.9f, 0.9f) * skin.robotSize, 9);
            skinTint = skin.robotTint;
            Body = Art.Put(v, "Body", skin.robot, skinTint, Vector2.zero, Vector2.one, 10);
            Art.Fit(Body, skin.robotSize);
            return;
        }

        Art.Put(v, "Shadow", Art.Circle, new Color(0, 0, 0, 0.35f), new Vector2(0f, -0.45f), new Vector2(0.95f, 0.4f), 9);
        Art.Put(v, "Tread L", Art.Square, new Color(0.15f, 0.16f, 0.2f), new Vector2(-0.43f, -0.02f), new Vector2(0.22f, 0.85f), 9);
        Art.Put(v, "Tread R", Art.Square, new Color(0.15f, 0.16f, 0.2f), new Vector2(0.43f, -0.02f), new Vector2(0.22f, 0.85f), 9);
        Art.Put(v, "Antenna", Art.Square, new Color(0.7f, 0.7f, 0.75f), new Vector2(0f, 0.55f), new Vector2(0.06f, 0.3f), 9);
        Art.Put(v, "Antenna Tip", Art.Circle, new Color(1f, 0.45f, 0.3f), new Vector2(0f, 0.72f), new Vector2(0.15f, 0.15f), 10);
        Body = Art.Put(v, "Body", Art.Square, BodyColor, Vector2.zero, new Vector2(0.8f, 0.8f), 10);
        eye = Art.Put(v, "Eye", Art.Circle, Color.white, Vector2.zero, new Vector2(0.32f, 0.32f), 11).transform;
        Art.Put(eye, "Pupil", Art.Circle, new Color(0.08f, 0.1f, 0.15f), Vector2.zero, new Vector2(0.45f, 0.45f), 12);
    }

    void Update()
    {
        if (!Application.isPlaying || !Run.Active) return;
        float dt = Time.deltaTime;

        // Di chuyển + va chạm với map
        Vector2 move = Inp.Move();
        float dps;
        float slow = World.HazardAt(transform.position, out dps);
        float boost = OverdriveT > 0f ? 1.4f : 1f;           // Quá tải: chạy nhanh hơn
        Vector2 p = (Vector2)transform.position + move * S.moveSpeed * slow * boost * dt;
        p = World.Resolve(p, Radius);
        transform.position = new Vector3(p.x, p.y, 0f);
        CurrentBiome = World.BiomeAt(p);
        InHazard = slow < 1f || dps > 0f;
        if (dps > 0f) Drain(dps * dt);

        // con mắt nhìn theo hướng đi
        if (move.sqrMagnitude > 0.01f) eyeDir = move.normalized;
        if (eye != null)
            eye.localPosition = Vector3.Lerp(eye.localPosition, (Vector3)(eyeDir * 0.2f), 12f * dt);
        if (skinSprite && rotateBody)   // ảnh robot quay theo hướng chạy
        {
            float ang = Mathf.Atan2(eyeDir.y, eyeDir.x) * Mathf.Rad2Deg + faceOffset;
            Body.transform.localRotation = Quaternion.Slerp(Body.transform.localRotation, Quaternion.Euler(0f, 0f, ang), 14f * dt);
        }

        if (S.regen > 0f) Heal(S.regen * dt);

        invuln -= dt;
        bool flashing = invuln > 0f && ((int)(invuln * 20f) % 2 == 0);
        Color normal = skinSprite ? skinTint : BodyColor;
        Color baseCol = dps > 0f ? Color.Lerp(normal, new Color(0.5f, 1f, 0.3f), 0.5f) : normal;
        if (OverdriveT > 0f) baseCol = Color.Lerp(baseCol, new Color(1f, 0.65f, 0.3f), 0.35f + 0.25f * Mathf.Sin(Time.time * 14f));
        Body.color = flashing ? Color.white : baseCol;

        UpdateBuffs(dt);
        UpdateBarrier(dt);
    }

    // =====================================================================
    //  Hiệu ứng tạm thời từ thùng tiếp tế
    // =====================================================================
    public float ShieldT { get; private set; }      // khiên năng lượng: miễn sát thương
    public float OverdriveT { get; private set; }   // quá tải: chạy + bắn nhanh hơn
    Transform bubble;
    SpriteRenderer bubbleRing, bubbleGlow;

    public void GiveShield(float seconds) { ShieldT = Mathf.Max(ShieldT, seconds); }
    public void GiveOverdrive(float seconds) { OverdriveT = Mathf.Max(OverdriveT, seconds); }

    void UpdateBuffs(float dt)
    {
        if (ShieldT > 0f) ShieldT -= dt;
        if (OverdriveT > 0f) OverdriveT -= dt;

        if (ShieldT > 0f && bubble == null)
        {
            bubble = Boot.New("Shield Bubble", transform).transform;
            bubbleGlow = Art.Put(bubble, "Glow", Art.Glow, new Color(0.4f, 0.8f, 1f, 0.35f), Vector2.zero, Vector2.one * 2.4f, 13);
            bubbleRing = Art.Put(bubble, "Ring", Art.ThinRing, new Color(0.6f, 0.9f, 1f, 0.9f), Vector2.zero, Vector2.one * 1.7f, 14);
        }
        if (bubble != null)
        {
            bool on = ShieldT > 0f;
            bubble.gameObject.SetActive(on);
            if (on)
            {
                // nhấp nháy khi sắp hết
                float a = ShieldT < 1.5f ? 0.4f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 12f)) : 0.9f;
                bubbleRing.color = new Color(0.6f, 0.9f, 1f, a);
                bubbleGlow.color = new Color(0.4f, 0.8f, 1f, a * 0.35f);
                bubble.localRotation = Quaternion.Euler(0f, 0f, Time.time * 60f);
                bubble.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 5f) * 0.04f);
            }
        }
    }

    // Robot "lớn lên" theo tổng cấp nâng cấp: Mini -> Trinh sát -> Chiến binh -> Cỗ máy chiến tranh
    public int Tier { get; private set; }

    public void SetTier(int tier)
    {
        Tier = tier;
        Title = Upgrades.TierName(tier);
        var v = transform.Find(VisualName);
        if (v != null) v.localScale = Vector3.one * (1f + 0.09f * tier);
        Radius = 0.45f * (1f + 0.06f * tier);
    }

    // Trả về true nếu robot thực sự bị đánh trúng (để tính phản sát thương)
    public bool Hurt(float dmg)
    {
        if (!Run.Active || invuln > 0f) return false;
        if (ShieldT > 0f)
        {
            // khiên chặn đòn
            invuln = 0.4f;
            Fx.Ring(transform.position, 0.6f, 1.3f, new Color(0.6f, 0.9f, 1f, 0.8f), 0.2f);
            Sfx.Play(Snd.Block);
            return false;
        }
        if (S.barrier > 0 && barrierCd <= 0f)
        {
            // Lá Chắn Tái Tạo chặn 1 đòn rồi nạp lại
            barrierCd = BarrierCooldown;
            invuln = 0.5f;
            Fx.Ring(transform.position, 0.5f, 1.8f, new Color(1f, 0.85f, 0.4f, 0.9f), 0.3f);
            Fx.Sparks(transform.position, new Color(1f, 0.85f, 0.4f), 6);
            Sfx.Play(Snd.Block);
            return true;
        }
        // chống "chết oan": 1 đòn không bao giờ lấy quá 28% máu tối đa,
        // và sau khi trúng có 0.7s bất tử để kịp chạy thoát khỏi đám đông
        Hp -= Mathf.Min(dmg, S.maxHp * 0.28f);
        invuln = 0.7f;
        Sfx.Play(Snd.Hurt);
        World.Shake(0.12f);
        if (Hp <= 0f)
        {
            Hp = 0f;
            if (!Legendary.TryRevive(this)) Run.End();     // Giao Thức Phượng Hoàng: hồi sinh
        }
        return true;
    }

    // Mất máu liên tục (ao độc...) - không kích hoạt bất tử ngắn
    public void Drain(float amount)
    {
        if (!Run.Active) return;
        Hp -= amount;
        if (Hp <= 0f)
        {
            Hp = 0f;
            if (!Legendary.TryRevive(this)) Run.End();
        }
    }

    public void Heal(float amount) { Hp = Mathf.Min(S.maxHp, Hp + amount); }

    // ---- Lá Chắn Tái Tạo: chặn 1 đòn, nạp lại sau 20s (cấp 5: 10s) ----
    float barrierCd;
    SpriteRenderer barrierRing;
    float BarrierCooldown { get { return 20f - (S.barrier - 1) * 2.5f; } }

    void UpdateBarrier(float dt)
    {
        if (S.barrier <= 0) { if (barrierRing != null) barrierRing.gameObject.SetActive(false); return; }
        if (barrierCd > 0f) barrierCd -= dt;
        if (barrierRing == null)
        {
            barrierRing = Art.Put(transform, "Barrier", Art.ThinRing, new Color(1f, 0.85f, 0.4f, 0.7f), Vector2.zero, Vector2.one * 1.35f, 13);
        }
        bool ready = barrierCd <= 0f;
        barrierRing.gameObject.SetActive(ready);
        if (ready) barrierRing.transform.localRotation = Quaternion.Euler(0f, 0f, -Time.time * 90f);
    }

    [Tooltip("Lên cấp hồi bao nhiêu % máu tối đa (1 = hồi đầy)")]
    [Range(0f, 1f)] public float LevelUpHeal = 0.3f;   // đã có trạm sửa chữa + thùng tiếp tế nên không hồi đầy

    public void LevelUpHealNow()
    {
        // chỉ 5 cấp đầu được hồi máu (khởi động trận). Về sau phải tự tìm trạm sửa chữa / pin / thùng tiếp tế
        if (LevelUpHeal <= 0f || Hp <= 0f || Run.Level > 5) return;
        Heal(S.maxHp * LevelUpHeal * 0.66f);
        Fx.Burst(transform.position, new Color(0.4f, 1f, 0.55f), 2.4f);
    }

    public void AddMaxHp(float amount) { S.maxHp += amount; Hp += amount; }
    public void Invulnerable(float seconds) { invuln = Mathf.Max(invuln, seconds); }
}
