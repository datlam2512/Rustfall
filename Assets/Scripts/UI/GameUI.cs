using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
//  GAMEUI.CS - giao diện TRONG TRẬN:
//   - HUD: thanh năng lượng, máu, thời gian, quái hạ, phế liệu, vùng, món đang có
//   - Màn LÊN CẤP: 3 thẻ (khung tối viền vàng; thẻ TIẾN HOÁ màu tím)
//   - Chớp màn hình (tiến hoá, sự kiện lớn)
//  Menu chính / Cài đặt (ESC) / Màn thua nằm ở Menus.cs.
// =====================================================================
public class GameUI : MonoBehaviour
{
    RustfallSkin skin;
    RectTransform root, hud;
    CanvasGroup hudGroup;
    Image flash;
    float flashA;

    // HUD
    Image xpFill, hpFill;
    Text levelText, timeText, killText, hpText, formText, scrapText, zoneText, escHint, buffText;
    RectTransform slotRow, crateArrow;

    // Lên cấp
    GameObject levelPanel;
    Text levelTitle, levelHint, btnReroll, btnSkip;
    readonly List<Card> cards = new List<Card>();
    List<UpgradeDef> offer;
    int pending;
    float shownAt;

    class Card
    {
        public RectTransform rt;
        public CanvasGroup group;
        public Image glow, frame, gem, ring;
        public RectTransform iconBox;
        public Text tag, title, desc, hint, kind, key;
        public float hover;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg() { Boot.Register(50, () => Boot.New("Game UI").AddComponent<GameUI>()); }

    void Awake()
    {
        skin = UiKit.Skin;
        UiKit.EnsureEventSystem();
        root = UiKit.MakeCanvas(gameObject, 100);
        hud = UiKit.NewRect(root, "HUD");
        UiKit.Stretch(hud, 0);
        hudGroup = hud.gameObject.AddComponent<CanvasGroup>();
        hudGroup.alpha = 0f;

        BuildHud();
        BuildLevelPanel();
        flash = UiKit.Img(root, "Flash", UiArt.White, new Color(1, 1, 1, 0));
        UiKit.Stretch(flash.rectTransform, 0);
        flash.raycastTarget = false;

        Run.OnLevelUp += OnLevelUp;
        Run.OnBonusPick += OnBonusPick;
        Director.Announced += OnAnnounce;
        Run.OnEnd += OnEnd;
        Loc.Changed += Relabel;
        Upgrades.Changed += RebuildSlots;
        Fx.Flash += OnFlash;
        Relabel();
    }

    void OnDestroy()
    {
        Loc.Changed -= Relabel;
        Upgrades.Changed -= RebuildSlots;
        Fx.Flash -= OnFlash;
        Director.Announced -= OnAnnounce;
    }

    void OnFlash(Color c, float strength)
    {
        flash.color = new Color(c.r, c.g, c.b, 0f);
        flashA = Mathf.Max(flashA, strength);
    }

    // =====================================================================
    //  HUD
    // =====================================================================
    void BuildHud()
    {
        var xpBack = UiKit.Img(hud, "XP Back", UiKit.Sk(skin != null ? skin.uiBarBack : null, UiArt.White), new Color(0f, 0f, 0f, 0.6f));
        UiKit.Slice(xpBack, 1f);
        UiKit.Anchor(xpBack.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(-16, 22));
        xpFill = UiKit.Img(xpBack.rectTransform, "XP Fill", UiKit.Sk(skin != null ? skin.uiXpFill : null, UiArt.White), new Color(0.35f, 0.85f, 1f));
        if (skin != null && skin.uiXpFill != null) xpFill.color = Color.white;
        UiKit.Slice(xpFill, 1f);
        UiKit.FillRect(xpFill.rectTransform, 0f, 3f);

        levelText = UiKit.Txt(hud, "Level", 30, UiKit.Cream, TextAnchor.UpperLeft, true);
        UiKit.Anchor(levelText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -30), new Vector2(300, 40));

        timeText = UiKit.Txt(hud, "Time", 46, Color.white, TextAnchor.UpperCenter, true);
        UiKit.Anchor(timeText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(300, 56));
        zoneText = UiKit.Txt(hud, "Zone", 20, UiKit.TextDim, TextAnchor.UpperCenter, false);
        UiKit.Anchor(zoneText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -84), new Vector2(500, 30));
        BuildBanner();
        BuildBossBar();

        killText = UiKit.Txt(hud, "Kills", 26, UiKit.Cream, TextAnchor.UpperRight, true);
        UiKit.Anchor(killText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -32), new Vector2(300, 36));
        scrapText = UiKit.Txt(hud, "Scrap", 22, new Color(0.97f, 0.84f, 0.45f), TextAnchor.UpperRight, false);
        UiKit.Anchor(scrapText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -68), new Vector2(300, 30));
        escHint = UiKit.Txt(hud, "Esc", 18, new Color(0.7f, 0.74f, 0.82f, 0.8f), TextAnchor.UpperRight, false);
        UiKit.Anchor(escHint.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -100), new Vector2(360, 28));

        bool kenneyBars = skin != null && skin.uiHpFill != null;
        var hpBack = UiKit.Img(hud, "HP Back", UiKit.Sk(skin != null ? skin.uiBarBack : null, UiArt.Panel), kenneyBars ? new Color(1f, 1f, 1f, 0.9f) : new Color(0.08f, 0.1f, 0.13f, 0.9f));
        UiKit.Slice(hpBack, 1f);
        if (hpBack.type != Image.Type.Sliced) hpBack.type = Image.Type.Sliced;
        UiKit.Anchor(hpBack.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -74), new Vector2(360, 34));
        hpFill = UiKit.Img(hpBack.rectTransform, "HP Fill", UiKit.Sk(skin != null ? skin.uiHpFill : null, UiArt.White), kenneyBars ? Color.white : new Color(0.9f, 0.27f, 0.32f));
        UiKit.Slice(hpFill, 1f);
        UiKit.FillRect(hpFill.rectTransform, 1f, 3f);
        hpText = UiKit.Txt(hpBack.rectTransform, "HP Text", 19, Color.white, TextAnchor.MiddleCenter, true);
        UiKit.Stretch(hpText.rectTransform, 0);
        hpText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);

        formText = UiKit.Txt(hud, "Form", 20, new Color(0.55f, 0.88f, 1f), TextAnchor.UpperLeft, false);
        UiKit.Anchor(formText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -112), new Vector2(500, 30));

        buffText = UiKit.Txt(hud, "Buffs", 20, Color.white, TextAnchor.MiddleLeft, true);
        UiKit.Anchor(buffText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(396, -74), new Vector2(520, 34));
        buffText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.7f);

        // mũi tên chỉ tới thùng tiếp tế gần nhất (khi thùng ở ngoài màn hình)
        crateArrow = UiKit.NewRect(hud, "Crate Arrow");
        UiKit.Center(crateArrow, Vector2.zero, new Vector2(64, 64));
        var ag = UiKit.Img(crateArrow, "Glow", Art.Glow, new Color(1f, 0.8f, 0.3f, 0.5f));
        UiKit.Center(ag.rectTransform, Vector2.zero, new Vector2(80, 80));
        var tri = UiKit.Img(crateArrow, "Tip", Art.Triangle, new Color(1f, 0.85f, 0.35f));
        UiKit.Center(tri.rectTransform, new Vector2(0, 22), new Vector2(26, 22));
        var box = UiKit.Img(crateArrow, "Box", Art.Square, new Color(0.62f, 0.42f, 0.22f));
        UiKit.Center(box.rectTransform, new Vector2(0, -4), new Vector2(26, 22));
        var band = UiKit.Img(box.rectTransform, "Band", Art.Square, new Color(0.3f, 0.32f, 0.38f));
        UiKit.Center(band.rectTransform, Vector2.zero, new Vector2(26, 5));
        foreach (var g in crateArrow.GetComponentsInChildren<Image>()) g.raycastTarget = false;
        crateArrow.gameObject.SetActive(false);

        slotRow = UiKit.NewRect(hud, "Slots");
        UiKit.Anchor(slotRow, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -148), new Vector2(600, 120));
    }

    void RebuildSlots()
    {
        if (slotRow == null) return;
        UiKit.Clear(slotRow);
        int w = 0, p = 0, g = 0;
        foreach (var id in Upgrades.Owned)
        {
            var d = Upgrades.Get(id);
            if (d == null) continue;
            bool weapon = d.kind == UpKind.Weapon;
            bool legend = d.kind == UpKind.Legendary;
            bool evo = Upgrades.IsEvolved(id);
            int col = weapon ? w++ : legend ? g++ : p++;
            float y = weapon ? 0f : legend ? -120f : -60f;
            bool kenney = skin != null && skin.uiSlot != null;
            Color tint = evo ? new Color(0.5f, 0.32f, 0.7f) : legend ? new Color(0.7f, 0.42f, 0.15f) : new Color(0.32f, 0.36f, 0.44f);
            var box = UiKit.Img(slotRow, d.id, UiKit.Sk(kenney ? skin.uiSlot : null, UiArt.Frame), kenney ? tint : Color.white);
            UiKit.Slice(box, kenney ? 2f : 1f);
            if (!kenney) box.type = Image.Type.Sliced;
            UiKit.Anchor(box.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(col * 60f, y), new Vector2(54, 54));
            var icon = UiKit.NewRect(box.rectTransform, "Icon");
            UiKit.Center(icon, Vector2.zero, new Vector2(36, 36));
            UiKit.DrawIcon(icon, d.icon, 36f, evo ? new Color(1f, 0.85f, 1f) : legend ? LegendCol : weapon ? UiKit.Cream : new Color(0.75f, 0.88f, 1f), UiKit.Ink);
            var lv = UiKit.Txt(box.rectTransform, "Lv", 15, evo ? new Color(1f, 0.8f, 1f) : UiKit.Gold, TextAnchor.LowerRight, true);
            UiKit.Stretch(lv.rectTransform, 3);
            lv.text = evo ? "EVO" : Upgrades.Level(id) >= d.maxLevel ? "MAX" : Upgrades.Level(id).ToString();
        }
    }

    void Relabel()
    {
        UiKit.RefreshFonts();
        levelTitle.text = Loc.T("LÊN CẤP!", "LEVEL UP!");
        levelHint.text = Loc.T("Chọn 1 nâng cấp  •  phím 1 / 2 / 3 hoặc bấm vào thẻ",
                               "Choose 1 upgrade  •  press 1 / 2 / 3 or click a card");
        if (btnReroll != null && offer != null) FillCards();
        escHint.text = Loc.T("ESC  Tạm dừng / Cài đặt", "ESC  Pause / Settings");
        if (offer != null && levelPanel.activeSelf) FillCards();
        RebuildSlots();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float want = Run.InMenu ? 0f : Run.Over ? 0.25f : 1f;
        hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, want, dt * 3f);
        if (!Run.InMenu) UpdateHud();
        UpdateBanner(dt);

        if (levelPanel.activeSelf) { if (!Run.Paused) UpdateCards(); }
        else if (pending > 0 && Run.Playing && !Run.Paused) ShowLevelUp();

        if (flashA > 0f)
        {
            flashA = Mathf.MoveTowards(flashA, 0f, dt * 1.8f);
            var c = flash.color; c.a = flashA * 0.6f; flash.color = c;
        }
    }

    // ---- HUD: chỉ tạo lại chữ khi con số thay đổi (tránh tạo rác bộ nhớ 60 lần/giây) ----
    int shownLevel = -1, shownSec = -1, shownKills = -1, shownScrap = -1, shownHp = -1, shownMaxHp = -1;
    int shownTier = -1, shownBuff = -1, shownZone = -1;
    Lang shownLang;

    void UpdateHud()
    {
        var pl = Player.Instance;
        UiKit.FillRect(xpFill.rectTransform, Run.Energy / Run.EnergyNeeded, 3f);
        if (shownLang != Loc.Current)       // đổi ngôn ngữ -> vẽ lại hết
        {
            shownLang = Loc.Current;
            shownLevel = shownSec = shownKills = shownScrap = shownHp = shownTier = shownBuff = shownZone = -1;
        }
        if (Changed(ref shownLevel, Run.Level)) levelText.text = Loc.T("Cấp ", "Lv ") + Run.Level;
        // đồng hồ + mục tiêu sơ tán
        if (Changed(ref shownSec, Mathf.FloorToInt(Run.Clock)))
            timeText.text = Settings.FormatTime(Run.Clock) + "<size=26><color=#8C93A3>  / " + Settings.FormatTime(Run.WinTime) + "</color></size>";
        UpdateBossBar();
        if (Changed(ref shownKills, Run.Kills)) killText.text = Loc.T("Hạ gục  ", "Kills  ") + Run.Kills;
        if (Changed(ref shownScrap, Run.Scrap)) scrapText.text = Loc.T("Phế liệu  ", "Scrap  ") + Run.Scrap;
        if (pl == null) return;

        UiKit.FillRect(hpFill.rectTransform, pl.Hp / pl.S.maxHp, 3f);
        bool hpChanged = Changed(ref shownHp, Mathf.CeilToInt(pl.Hp));
        if (Changed(ref shownMaxHp, Mathf.RoundToInt(pl.S.maxHp)) || hpChanged)
            hpText.text = shownHp + " / " + shownMaxHp;
        if (Changed(ref shownTier, Upgrades.Tier))
        {
            string title = Upgrades.TierName(Upgrades.Tier);
            formText.text = pl.BaseName + (title == "" ? "" : "  •  " + title);
        }
        // khiên / quá tải: số giây còn lại (mã hoá 2 số vào 1 khoá để so sánh)
        int shield = Mathf.CeilToInt(Mathf.Max(0f, pl.ShieldT)), over = Mathf.CeilToInt(Mathf.Max(0f, pl.OverdriveT));
        if (Changed(ref shownBuff, shield * 1000 + over))
        {
            string buffs = "";
            if (shield > 0) buffs += "<color=#7FD6FF>" + Loc.T("KHIÊN ", "SHIELD ") + shield + "s</color>   ";
            if (over > 0) buffs += "<color=#FFA64D>" + Loc.T("QUÁ TẢI ", "OVERDRIVE ") + over + "s</color>";
            buffText.text = buffs;
        }
        UpdateCrateArrow(pl.transform.position);
        if (Changed(ref shownZone, (int)pl.CurrentBiome * 2 + (pl.InHazard ? 1 : 0)))
            zoneText.text = World.BiomeNameLocalized(pl.CurrentBiome) + (pl.InHazard ? Loc.T("  •  <color=#9BE36B>NGUY HIỂM</color>", "  •  <color=#9BE36B>HAZARD</color>") : "");
    }

    // true nếu giá trị mới khác giá trị đang hiển thị (và ghi nhớ giá trị mới)
    static bool Changed(ref int shown, int value)
    {
        if (shown == value) return false;
        shown = value;
        return true;
    }

    void UpdateCrateArrow(Vector2 from)
    {
        Vector2 target;
        var cam = Camera.main;
        if (cam == null || !Run.Playing || !Supports.NearestCrate(from, out target)) { crateArrow.gameObject.SetActive(false); return; }
        Vector3 vp = cam.WorldToViewportPoint(target);
        bool onScreen = vp.x > 0.04f && vp.x < 0.96f && vp.y > 0.04f && vp.y < 0.96f;
        crateArrow.gameObject.SetActive(!onScreen);
        if (onScreen) return;
        // kẹp vào mép màn hình theo hướng tới thùng
        Vector2 d = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
        float k = 0.44f / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y));
        Vector2 edge = d * k;
        Vector2 size = root.rect.size;
        crateArrow.anchoredPosition = new Vector2(edge.x * size.x, edge.y * size.y);
        crateArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
        crateArrow.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.08f);
    }

    // =====================================================================
    //  LÊN CẤP - 3 thẻ
    // =====================================================================
    void BuildLevelPanel()
    {
        var dim = UiKit.Img(root, "Level Up", UiArt.White, new Color(0.01f, 0.02f, 0.04f, 0.9f));
        UiKit.Stretch(dim.rectTransform, 0);
        levelPanel = dim.gameObject;

        levelTitle = UiKit.Txt(dim.rectTransform, "Title", 64, UiKit.Gold, TextAnchor.MiddleCenter, true);
        UiKit.Center(levelTitle.rectTransform, new Vector2(0, 345), new Vector2(900, 90));
        var shadow = levelTitle.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.8f);
        shadow.effectDistance = new Vector2(3, -3);

        levelHint = UiKit.Txt(dim.rectTransform, "Hint", 22, UiKit.TextDim, TextAnchor.MiddleCenter, false);
        UiKit.Center(levelHint.rectTransform, new Vector2(0, -420), new Vector2(1000, 40));

        // Đổi thẻ (giới hạn mỗi trận) / Bỏ qua (nhận phế liệu)
        btnReroll = UiKit.DarkButton(dim.rectTransform, "Reroll", new Vector2(-170, -340), new Vector2(300, 60), false, Reroll, 21);
        btnSkip = UiKit.DarkButton(dim.rectTransform, "Skip", new Vector2(170, -340), new Vector2(300, 60), false, Skip, 21);
        btnReroll.transform.parent.parent.gameObject.AddComponent<CanvasGroup>();

        for (int i = 0; i < 3; i++) cards.Add(BuildCard(dim.rectTransform, i));
        levelPanel.SetActive(false);
    }

    Card BuildCard(RectTransform parent, int index)
    {
        var c = new Card();
        c.rt = UiKit.NewRect(parent, "Card " + (index + 1));
        UiKit.Center(c.rt, new Vector2((index - 1) * 380f, -10f), new Vector2(340, 500));
        c.group = c.rt.gameObject.AddComponent<CanvasGroup>();

        c.glow = UiKit.Img(c.rt, "Glow", Art.Glow, new Color(1f, 0.78f, 0.35f, 0f));
        UiKit.Center(c.glow.rectTransform, Vector2.zero, new Vector2(560, 740));
        c.glow.raycastTarget = false;

        c.frame = UiKit.Img(c.rt, "Frame", UiArt.Frame, Color.white);
        c.frame.type = Image.Type.Sliced;
        UiKit.Stretch(c.frame.rectTransform, 0);
        var btn = c.frame.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        int captured = index;
        btn.onClick.AddListener(() => Pick(captured));

        var inner = UiKit.Img(c.rt, "Inner", UiArt.FrameThin, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.45f));
        inner.type = Image.Type.Sliced;
        UiKit.Stretch(inner.rectTransform, 12);
        inner.raycastTarget = false;
        c.gem = UiKit.Img(c.rt, "Top Gem", Art.Diamond, UiKit.Gold);
        UiKit.Anchor(c.gem.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(26, 26));
        c.gem.raycastTarget = false;

        var emblemGlow = UiKit.Img(c.rt, "Emblem Glow", Art.Glow, new Color(1f, 0.85f, 0.55f, 0.06f));
        UiKit.Anchor(emblemGlow.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(230, 230));
        emblemGlow.raycastTarget = false;
        c.ring = UiKit.Img(c.rt, "Emblem Ring", Art.Ring, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.7f));
        UiKit.Anchor(c.ring.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(150, 150));
        c.ring.raycastTarget = false;
        c.iconBox = UiKit.NewRect(c.rt, "Icon");
        UiKit.Anchor(c.iconBox, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(100, 100));

        c.tag = UiKit.Txt(c.rt, "Tag", 19, UiKit.Gold, TextAnchor.MiddleCenter, true);
        UiKit.Anchor(c.tag.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -218), new Vector2(300, 28));

        c.title = UiKit.Txt(c.rt, "Title", 29, Color.white, TextAnchor.MiddleCenter, true);
        UiKit.Anchor(c.title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -248), new Vector2(310, 44));

        var line = UiKit.Img(c.rt, "Divider", UiArt.White, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.5f));
        UiKit.Anchor(line.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -298), new Vector2(170, 2));
        line.raycastTarget = false;

        c.desc = UiKit.Txt(c.rt, "Desc", 21, UiKit.TextDim, TextAnchor.UpperCenter, false);
        UiKit.Anchor(c.desc.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -314), new Vector2(290, 110));
        c.desc.lineSpacing = 1.1f;

        c.hint = UiKit.Txt(c.rt, "Evo Hint", 16, new Color(0.6f, 0.63f, 0.7f), TextAnchor.LowerCenter, false);
        UiKit.Anchor(c.hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(300, 24));

        c.kind = UiKit.Txt(c.rt, "Kind", 16, new Color(0.6f, 0.63f, 0.7f), TextAnchor.LowerCenter, true);
        UiKit.Anchor(c.kind.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(300, 24));

        var keyBg = UiKit.Img(c.rt, "Key", Art.Circle, new Color(0.05f, 0.06f, 0.09f));
        UiKit.Anchor(keyBg.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(40, 40));
        keyBg.raycastTarget = false;
        var keyRing = UiKit.Img(keyBg.rectTransform, "Ring", Art.ThinRing, UiKit.Gold);
        UiKit.Stretch(keyRing.rectTransform, 0);
        keyRing.raycastTarget = false;
        c.key = UiKit.Txt(keyBg.rectTransform, "Num", 20, UiKit.Cream, TextAnchor.MiddleCenter, true);
        UiKit.Stretch(c.key.rectTransform, 0);
        c.key.text = (index + 1).ToString();
        return c;
    }

    void OnLevelUp() { pending++; }

    // Rương: thêm 1 lượt chọn thẻ (tiêu đề khác để người chơi biết đây là phần thưởng)
    bool bonusPick;
    void OnBonusPick() { pending++; bonusPick = true; }

    // =====================================================================
    //  BIỂU NGỮ SỰ KIỆN (bầy quái, tinh anh, trùm...)
    // =====================================================================
    RectTransform banner;
    CanvasGroup bannerGroup;
    Text bannerText;
    Image bannerLine;
    float bannerT;

    void BuildBanner()
    {
        banner = UiKit.NewRect(hud, "Banner");
        UiKit.Anchor(banner, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(1100, 70));
        bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.blocksRaycasts = false;
        var back = UiKit.Img(banner, "Back", UiArt.White, new Color(0.02f, 0.03f, 0.05f, 0.75f));
        UiKit.Stretch(back.rectTransform, 0);
        back.raycastTarget = false;
        bannerLine = UiKit.Img(banner, "Line", UiArt.White, UiKit.Gold);
        UiKit.Anchor(bannerLine.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 3));
        bannerLine.raycastTarget = false;
        var top = UiKit.Img(banner, "Line Top", UiArt.White, UiKit.Gold);
        UiKit.Anchor(top.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 3));
        top.raycastTarget = false;
        bannerLine.gameObject.AddComponent<BannerLineSync>().other = top;
        bannerText = UiKit.Txt(banner, "Text", 34, Color.white, TextAnchor.MiddleCenter, true);
        UiKit.Stretch(bannerText.rectTransform, 0);
        bannerText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f);
    }

    void OnAnnounce(string text, Color c)
    {
        bannerText.text = text;
        bannerText.color = c;
        bannerLine.color = c;
        bannerT = 3f;
    }

    void UpdateBanner(float dt)
    {
        if (bannerT <= 0f) { bannerGroup.alpha = 0f; return; }
        if (!Run.Paused && !Run.Frozen) bannerT -= dt;
        float a = Mathf.Clamp01(Mathf.Min((3f - bannerT) / 0.2f, bannerT / 0.5f));
        bannerGroup.alpha = a;
        float s = 1f + Mathf.Max(0f, 0.2f - (3f - bannerT)) * 1.5f;     // bật vào
        banner.localScale = new Vector3(s, s, 1f);
    }

    // =====================================================================
    //  THANH MÁU TRÙM
    // =====================================================================
    RectTransform bossBar;
    Image bossFill;
    Text bossName;

    void BuildBossBar()
    {
        bossBar = UiKit.NewRect(hud, "Boss Bar");
        UiKit.Anchor(bossBar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(760, 64));
        bossName = UiKit.Txt(bossBar, "Name", 24, new Color(1f, 0.55f, 0.75f), TextAnchor.UpperCenter, true);
        UiKit.Anchor(bossName.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 30));
        bossName.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f);
        var back = UiKit.Img(bossBar, "Back", UiKit.Sk(skin != null ? skin.uiBarBack : null, UiArt.Panel), new Color(0.1f, 0.05f, 0.08f, 0.9f));
        UiKit.Slice(back, 1f);
        if (back.type != Image.Type.Sliced) back.type = Image.Type.Sliced;
        UiKit.Anchor(back.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 28));
        bossFill = UiKit.Img(back.rectTransform, "Fill", UiKit.Sk(skin != null ? skin.uiHpFill : null, UiArt.White), new Color(0.95f, 0.35f, 0.6f));
        UiKit.Slice(bossFill, 1f);
        UiKit.FillRect(bossFill.rectTransform, 1f, 3f);
        bossBar.gameObject.SetActive(false);
    }

    int shownBossHp = -1;

    void UpdateBossBar()
    {
        var b = Director.Boss;
        bool on = b != null && b.alive;
        if (bossBar.gameObject.activeSelf != on) bossBar.gameObject.SetActive(on);
        if (!on) return;
        if (Changed(ref shownBossHp, Mathf.CeilToInt(b.hp)))
            bossName.text = Director.BossName + "  <size=18><color=#C9A0B8>" + shownBossHp + " / " + Mathf.CeilToInt(b.maxHp) + "</color></size>";
        UiKit.FillRect(bossFill.rectTransform, b.hp / b.maxHp, 3f);
    }

    void OnEnd()
    {
        levelPanel.SetActive(false);
        pending = 0;
        offer = null;
        Run.Frozen = false;
    }

    void ShowLevelUp()
    {
        offer = Upgrades.Roll(3);
        Run.Frozen = true;
        levelPanel.SetActive(true);
        shownAt = Time.unscaledTime;
        bool evo = offer.Exists(d => d.kind == UpKind.Evolution);
        bool legend = offer.Exists(d => d.kind == UpKind.Legendary);
        levelTitle.text = legend ? Loc.T("★ LÕI HUYỀN THOẠI! ★", "★ LEGENDARY CORE! ★")
                        : evo ? Loc.T("TIẾN HOÁ SẴN SÀNG!", "EVOLUTION READY!")
                        : bonusPick ? Loc.T("RƯƠNG TIẾP TẾ!", "SUPPLY CHEST!")
                        : Loc.T("LÊN CẤP!", "LEVEL UP!");
        bonusPick = false;
        levelTitle.color = legend ? LegendCol : evo ? UiKit.Purple : UiKit.Gold;
        Sfx.Play(evo || legend ? Snd.Evolve : Snd.LevelUp);
        if (legend)
        {
            // khoảnh khắc hiếm: loé sáng vàng cam, rung màn hình, tiếng chuông kép
            Fx.ScreenFlash(new Color(1f, 0.65f, 0.2f), 0.75f);
            World.Shake(0.35f);
            Sfx.Play(Snd.LevelUp);
            if (Player.Instance != null)
                Fx.Ring(Player.Instance.transform.position, 0.3f, 9f, new Color(1f, 0.7f, 0.25f, 0.95f), 0.9f);
        }
        FillCards();
    }

    void FillCards()
    {
        btnReroll.text = Loc.T("ĐỔI THẺ", "REROLL") + "  (" + Upgrades.Rerolls + ")";
        btnReroll.transform.parent.parent.GetComponent<CanvasGroup>().alpha = Upgrades.Rerolls > 0 ? 1f : 0.4f;
        btnSkip.text = Loc.T("BỎ QUA  +", "SKIP  +") + SkipScrap + Loc.T(" PHẾ LIỆU", " SCRAP");
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            bool has = i < offer.Count;
            c.rt.gameObject.SetActive(has);
            if (!has) continue;
            var d = offer[i];
            bool evo = d.kind == UpKind.Evolution;
            bool legend = d.kind == UpKind.Legendary;
            int cur = Upgrades.Level(d.id), next = cur + 1;
            c.title.text = d.name();
            c.title.color = evo ? new Color(1f, 0.85f, 1f) : legend ? new Color(1f, 0.85f, 0.6f) : Color.white;
            c.desc.text = d.desc(next);
            c.frame.color = evo ? new Color(0.85f, 0.65f, 1f) : legend ? new Color(1f, 0.7f, 0.35f) : Color.white;
            c.gem.color = evo ? UiKit.Purple : legend ? LegendCol : UiKit.Gold;
            c.ring.color = evo ? new Color(0.8f, 0.55f, 1f, 0.9f) : legend ? new Color(1f, 0.6f, 0.2f, 0.95f) : new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.7f);
            c.tag.color = evo ? UiKit.Purple : legend ? LegendCol : UiKit.Gold;
            if (evo) c.tag.text = Loc.T("— TIẾN HOÁ —", "— EVOLUTION —");
            else if (legend && cur == 0) c.tag.text = Loc.T("— HUYỀN THOẠI —", "— LEGENDARY —");
            else if (d.kind == UpKind.Bonus) c.tag.text = Loc.T("THƯỞNG", "BONUS");
            else if (cur == 0) c.tag.text = Loc.T("— MỚI —", "— NEW —");
            else c.tag.text = Loc.T("Cấp ", "Lv ") + cur + "  ›  " + next + (next >= d.maxLevel ? "  (MAX)" : "");
            c.hint.text = evo ? "" : Upgrades.EvoHint(d);
            c.kind.text = evo
                ? Loc.T("VŨ KHÍ TIẾN HOÁ", "EVOLVED WEAPON")
                : d.kind == UpKind.Weapon
                    ? Loc.T("VŨ KHÍ", "WEAPON") + "  " + Upgrades.Count(UpKind.Weapon) + "/" + Upgrades.MaxWeapons
                    : d.kind == UpKind.Passive
                        ? Loc.T("NÂNG CẤP PHỤ", "UPGRADE") + "  " + Upgrades.Count(UpKind.Passive) + "/" + Upgrades.MaxPassives
                        : legend
                            ? Loc.T("LÕI HUYỀN THOẠI", "LEGENDARY CORE") + "  " + Upgrades.Count(UpKind.Legendary) + "/" + Legendary.MaxOwned
                            : Loc.T("TIÊU HAO", "CONSUMABLE");
            UiKit.Clear(c.iconBox);
            UiKit.DrawIcon(c.iconBox, d.icon, 100f, evo ? new Color(1f, 0.85f, 1f) : legend ? LegendCol : UiKit.Cream, UiKit.Ink);
        }
    }

    void UpdateCards()
    {
        float t = Time.unscaledTime - shownAt;
        Vector2 mouse = Inp.PointerPos();
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            if (!c.rt.gameObject.activeSelf) continue;
            bool evo = offer != null && i < offer.Count && offer[i].kind == UpKind.Evolution;
            bool legend = offer != null && i < offer.Count && offer[i].kind == UpKind.Legendary;
            float delay = legend ? 0.45f : i * 0.07f;               // thẻ vàng lật ra sau cùng
            float k = Mathf.Clamp01((t - delay) / (legend ? 0.4f : 0.25f));
            float ease = 1f - (1f - k) * (1f - k) * (1f - k);
            c.group.alpha = ease;
            bool over = RectTransformUtility.RectangleContainsScreenPoint(c.rt, mouse, null);
            c.hover = Mathf.MoveTowards(c.hover, over ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            c.rt.anchoredPosition = new Vector2((i - 1) * 380f, -10f - (1f - ease) * 60f + c.hover * 12f);
            float pop = legend ? Mathf.Sin(Mathf.Clamp01((t - 0.45f) / 0.4f) * Mathf.PI) * 0.12f : 0f;   // nảy lên khi lật
            c.rt.localScale = Vector3.one * (1f + c.hover * 0.04f + pop);
            float pulse = legend ? 0.4f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f)
                        : evo ? 0.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 4f) : 0.03f;
            Color g = evo ? new Color(0.75f, 0.45f, 1f) : legend ? new Color(1f, 0.55f, 0.15f) : new Color(1f, 0.78f, 0.35f);
            c.glow.color = new Color(g.r, g.g, g.b, pulse + c.hover * 0.2f);
        }
        if (t > 0.3f)
        {
            int key = Inp.PickKey();
            if (key >= 0 && key < offer.Count) Pick(key);
        }
    }

    void Reroll()
    {
        if (offer == null || Run.Paused || Upgrades.Rerolls <= 0) return;
        Upgrades.Rerolls--;
        offer = Upgrades.Roll(3, true);
        shownAt = Time.unscaledTime;
        foreach (var c in cards) c.hover = 0f;
        FillCards();
    }

    void Skip()
    {
        if (offer == null || Run.Paused) return;
        Run.Scrap += SkipScrap;
        if (Player.Instance != null) Fx.Label((Vector2)Player.Instance.transform.position + Vector2.up, "+" + SkipScrap + Loc.T(" phế liệu", " scrap"), new Color(1f, 0.85f, 0.4f));
        pending = Mathf.Max(0, pending - 1);
        if (pending > 0 && Run.Playing) { ShowLevelUp(); return; }
        levelPanel.SetActive(false);
        offer = null;
        Run.Frozen = false;
    }

    const int SkipScrap = 5;
    static readonly Color LegendCol = new Color(1f, 0.62f, 0.22f);

    void Pick(int index)
    {
        if (offer == null || index >= offer.Count || Time.unscaledTime - shownAt < 0.3f || Run.Paused) return;
        if (offer[index].kind != UpKind.Evolution && offer[index].kind != UpKind.Legendary) Sfx.Play(Snd.CardPick);
        Upgrades.Take(offer[index]);
        pending = Mathf.Max(0, pending - 1);
        if (pending > 0 && Run.Playing) { ShowLevelUp(); return; }
        levelPanel.SetActive(false);
        offer = null;
        Run.Frozen = false;
    }
}
