using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

// =====================================================================
//  GAMEUI.CS - giao diện dựng bằng code (không cần kéo thả):
//   - HUD: thanh năng lượng, máu, thời gian, số quái hạ, phế liệu, món đang có
//   - Màn LÊN CẤP: 3 thẻ (khung tối viền vàng, icon giữa, tên, mô tả tô màu)
//   - Màn THUA: thống kê + chơi lại
//   - Nút VI | EN đổi ngôn ngữ (lưu lại cho lần sau)
// =====================================================================
public class GameUI : MonoBehaviour
{
    static readonly Color Gold = new Color(0.86f, 0.70f, 0.40f);
    static readonly Color Cream = new Color(0.95f, 0.88f, 0.72f);
    static readonly Color Ink = new Color(0.07f, 0.09f, 0.12f);
    static readonly Color TextDim = new Color(0.80f, 0.83f, 0.88f);

    Font font;
    RectTransform root;

    // HUD
    Image xpFill, hpFill;
    Text levelText, timeText, killText, hpText, formText, scrapText, zoneText, langText;
    RectTransform slotRow;

    // Lên cấp
    GameObject levelPanel;
    Text levelTitle, levelHint;
    readonly List<Card> cards = new List<Card>();
    List<UpgradeDef> offer;
    int pending;
    float shownAt;

    // Thua
    GameObject overPanel;
    Text overTitle, overStats, overButton;

    class Card
    {
        public RectTransform rt;
        public CanvasGroup group;
        public Image glow;
        public RectTransform iconBox;
        public Text tag, title, desc, kind, key;
        public float hover;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg() { Boot.Register(50, () => Boot.New("UI").AddComponent<GameUI>()); }

    void Awake()
    {
        font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Helvetica", "Roboto" }, 32);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        EnsureEventSystem();
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        root = gameObject.GetComponent<RectTransform>();
        if (root == null) root = gameObject.AddComponent<RectTransform>();

        BuildHud();
        BuildLevelPanel();
        BuildOverPanel();

        Run.OnLevelUp += OnLevelUp;
        Run.OnEnd += OnEnd;
        Loc.Changed += Relabel;
        Upgrades.Changed += RebuildSlots;
        Relabel();
        RebuildSlots();
    }

    void OnDestroy()
    {
        Loc.Changed -= Relabel;
        Upgrades.Changed -= RebuildSlots;
    }

    void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = Boot.New("EventSystem");
        es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    // =====================================================================
    //  HUD
    // =====================================================================
    void BuildHud()
    {
        // Thanh năng lượng trên cùng
        var xpBack = Img(root, "XP Back", UiArt.White, new Color(0f, 0f, 0f, 0.55f));
        Anchor(xpBack.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 18));
        xpFill = Img(xpBack.rectTransform, "XP Fill", UiArt.White, new Color(0.35f, 0.85f, 1f));
        Stretch(xpFill.rectTransform, 2);
        xpFill.type = Image.Type.Filled;
        xpFill.fillMethod = Image.FillMethod.Horizontal;

        levelText = Txt(root, "Level", 30, Cream, TextAnchor.UpperLeft, true);
        Anchor(levelText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -26), new Vector2(300, 40));

        timeText = Txt(root, "Time", 46, Color.white, TextAnchor.UpperCenter, true);
        Anchor(timeText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(300, 56));
        zoneText = Txt(root, "Zone", 20, TextDim, TextAnchor.UpperCenter, false);
        Anchor(zoneText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(500, 30));

        killText = Txt(root, "Kills", 26, Cream, TextAnchor.UpperRight, true);
        Anchor(killText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -28), new Vector2(300, 36));
        scrapText = Txt(root, "Scrap", 22, new Color(0.97f, 0.84f, 0.45f), TextAnchor.UpperRight, false);
        Anchor(scrapText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -64), new Vector2(300, 30));

        // Thanh máu
        var hpBack = Img(root, "HP Back", UiArt.Panel, new Color(0.08f, 0.1f, 0.13f, 0.9f));
        hpBack.type = Image.Type.Sliced;
        Anchor(hpBack.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -70), new Vector2(340, 30));
        hpFill = Img(hpBack.rectTransform, "HP Fill", UiArt.White, new Color(0.9f, 0.27f, 0.32f));
        Stretch(hpFill.rectTransform, 4);
        hpFill.type = Image.Type.Filled;
        hpFill.fillMethod = Image.FillMethod.Horizontal;
        hpText = Txt(hpBack.rectTransform, "HP Text", 19, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(hpText.rectTransform, 0);

        formText = Txt(root, "Form", 20, new Color(0.55f, 0.88f, 1f), TextAnchor.UpperLeft, false);
        Anchor(formText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -104), new Vector2(500, 30));

        slotRow = NewRect(root, "Slots");
        Anchor(slotRow, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -140), new Vector2(600, 110));

        // Nút ngôn ngữ
        var langBtn = Img(root, "Lang", UiArt.Panel, new Color(0.1f, 0.12f, 0.16f, 0.95f));
        langBtn.type = Image.Type.Sliced;
        Anchor(langBtn.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -104), new Vector2(130, 44));
        var b = langBtn.gameObject.AddComponent<Button>();
        b.onClick.AddListener(Loc.Toggle);
        langText = Txt(langBtn.rectTransform, "Text", 22, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(langText.rectTransform, 0);
    }

    void RebuildSlots()
    {
        if (slotRow == null) return;
        for (int i = slotRow.childCount - 1; i >= 0; i--) Destroy(slotRow.GetChild(i).gameObject);
        int w = 0, p = 0;
        foreach (var id in Upgrades.Owned)
        {
            var d = Upgrades.Get(id);
            if (d == null) continue;
            bool weapon = d.kind == UpKind.Weapon;
            int col = weapon ? w++ : p++;
            float y = weapon ? 0f : -56f;
            var box = Img(slotRow, d.id, UiArt.Frame, Color.white);
            box.type = Image.Type.Sliced;
            Anchor(box.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(col * 56f, y), new Vector2(50, 50));
            var icon = NewRect(box.rectTransform, "Icon");
            Anchor(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36, 36));
            DrawIcon(icon, d.icon, 36f, weapon ? Cream : new Color(0.75f, 0.88f, 1f));
            var lv = Txt(box.rectTransform, "Lv", 15, Gold, TextAnchor.LowerRight, true);
            Stretch(lv.rectTransform, 3);
            lv.text = Upgrades.Level(id) >= d.maxLevel ? "MAX" : Upgrades.Level(id).ToString();
        }
    }

    void Relabel()
    {
        langText.text = Loc.Current == Lang.VI
            ? "<color=#F7D774>VI</color> <color=#777777>|</color> <color=#888888>EN</color>"
            : "<color=#888888>VI</color> <color=#777777>|</color> <color=#F7D774>EN</color>";
        levelTitle.text = Loc.T("LÊN CẤP!", "LEVEL UP!");
        levelHint.text = Loc.T("Chọn 1 nâng cấp  •  phím 1 / 2 / 3 hoặc bấm vào thẻ",
                               "Choose 1 upgrade  •  press 1 / 2 / 3 or click a card");
        overTitle.text = Loc.T("ROBOT ĐÃ GỤC NGÃ", "ROBOT DESTROYED");
        overButton.text = Loc.T("CHƠI LẠI  (R)", "PLAY AGAIN  (R)");
        if (offer != null && levelPanel.activeSelf) FillCards();
        if (overPanel.activeSelf) FillOver();
        RebuildSlots();
    }

    void Update()
    {
        UpdateHud();

        if (levelPanel.activeSelf) UpdateCards();
        else if (pending > 0 && Run.Playing) ShowLevelUp();

        if (Run.Over && (Inp.Restart() || Inp.Confirm())) Run.WantRestart = true;
    }

    void UpdateHud()
    {
        var pl = Player.Instance;
        xpFill.fillAmount = Mathf.Clamp01(Run.Energy / Run.EnergyNeeded);
        levelText.text = Loc.T("Cấp ", "Lv ") + Run.Level;
        int t = Mathf.FloorToInt(Run.Clock);
        timeText.text = (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
        killText.text = Loc.T("Hạ gục  ", "Kills  ") + Run.Kills;
        scrapText.text = Loc.T("Phế liệu  ", "Scrap  ") + Run.Scrap;
        if (pl != null)
        {
            hpFill.fillAmount = Mathf.Clamp01(pl.Hp / pl.S.maxHp);
            hpText.text = Mathf.CeilToInt(pl.Hp) + " / " + Mathf.RoundToInt(pl.S.maxHp);
            string title = Upgrades.TierName(Upgrades.Tier);
            formText.text = pl.BaseName + (title == "" ? "" : "  •  " + title);
            zoneText.text = World.BiomeNameLocalized(pl.CurrentBiome) + (pl.InHazard ? Loc.T("  •  <color=#9BE36B>NGUY HIỂM</color>", "  •  <color=#9BE36B>HAZARD</color>") : "");
        }
    }

    // =====================================================================
    //  LÊN CẤP - 3 thẻ
    // =====================================================================
    void BuildLevelPanel()
    {
        var dim = Img(root, "Level Up", UiArt.White, new Color(0.01f, 0.02f, 0.04f, 0.9f));
        Stretch(dim.rectTransform, 0);
        levelPanel = dim.gameObject;

        levelTitle = Txt(dim.rectTransform, "Title", 64, Gold, TextAnchor.MiddleCenter, true);
        Anchor(levelTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 345), new Vector2(900, 90));
        var shadow = levelTitle.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.8f);
        shadow.effectDistance = new Vector2(3, -3);

        levelHint = Txt(dim.rectTransform, "Hint", 22, TextDim, TextAnchor.MiddleCenter, false);
        Anchor(levelHint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -330), new Vector2(1000, 40));

        for (int i = 0; i < 3; i++) cards.Add(BuildCard(dim.rectTransform, i));
        levelPanel.SetActive(false);
    }

    Card BuildCard(RectTransform parent, int index)
    {
        var c = new Card();
        c.rt = NewRect(parent, "Card " + (index + 1));
        Anchor(c.rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((index - 1) * 380f, -10f), new Vector2(340, 480));
        c.group = c.rt.gameObject.AddComponent<CanvasGroup>();

        c.glow = Img(c.rt, "Glow", Art.Glow, new Color(1f, 0.78f, 0.35f, 0f));
        Anchor(c.glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560, 720));
        c.glow.raycastTarget = false;

        var frame = Img(c.rt, "Frame", UiArt.Frame, Color.white);
        frame.type = Image.Type.Sliced;
        Stretch(frame.rectTransform, 0);
        var btn = frame.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        int captured = index;
        btn.onClick.AddListener(() => Pick(captured));

        // viền trong mảnh + hoạ tiết góc
        var inner = Img(c.rt, "Inner", UiArt.FrameThin, new Color(Gold.r, Gold.g, Gold.b, 0.45f));
        inner.type = Image.Type.Sliced;
        Stretch(inner.rectTransform, 12);
        inner.raycastTarget = false;
        var gem = Img(c.rt, "Top Gem", Art.Diamond, Gold);
        Anchor(gem.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(26, 26));
        gem.raycastTarget = false;

        // huy hiệu chứa icon
        var emblemGlow = Img(c.rt, "Emblem Glow", Art.Glow, new Color(1f, 0.85f, 0.55f, 0.06f));
        Anchor(emblemGlow.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(230, 230));
        emblemGlow.raycastTarget = false;
        var ring = Img(c.rt, "Emblem Ring", Art.Ring, new Color(Gold.r, Gold.g, Gold.b, 0.7f));
        Anchor(ring.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(150, 150));
        ring.raycastTarget = false;
        c.iconBox = NewRect(c.rt, "Icon");
        Anchor(c.iconBox, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(100, 100));

        c.tag = Txt(c.rt, "Tag", 19, Gold, TextAnchor.MiddleCenter, true);
        Anchor(c.tag.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -218), new Vector2(300, 28));

        c.title = Txt(c.rt, "Title", 29, Color.white, TextAnchor.MiddleCenter, true);
        Anchor(c.title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -248), new Vector2(310, 44));

        var line = Img(c.rt, "Divider", UiArt.White, new Color(Gold.r, Gold.g, Gold.b, 0.5f));
        Anchor(line.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -298), new Vector2(170, 2));
        line.raycastTarget = false;

        c.desc = Txt(c.rt, "Desc", 21, TextDim, TextAnchor.UpperCenter, false);
        Anchor(c.desc.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -314), new Vector2(286, 110));
        c.desc.lineSpacing = 1.1f;

        c.kind = Txt(c.rt, "Kind", 16, new Color(0.6f, 0.63f, 0.7f), TextAnchor.LowerCenter, true);
        Anchor(c.kind.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(300, 24));

        var keyBg = Img(c.rt, "Key", Art.Circle, new Color(0.05f, 0.06f, 0.09f));
        Anchor(keyBg.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(40, 40));
        keyBg.raycastTarget = false;
        var keyRing = Img(keyBg.rectTransform, "Ring", Art.ThinRing, Gold);
        Stretch(keyRing.rectTransform, 0);
        keyRing.raycastTarget = false;
        c.key = Txt(keyBg.rectTransform, "Num", 20, Cream, TextAnchor.MiddleCenter, true);
        Stretch(c.key.rectTransform, 0);
        c.key.text = (index + 1).ToString();
        return c;
    }

    void OnLevelUp() { pending++; }

    void ShowLevelUp()
    {
        offer = Upgrades.Roll(3);
        Run.Frozen = true;
        levelPanel.SetActive(true);
        shownAt = Time.unscaledTime;
        FillCards();
    }

    void FillCards()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            bool has = i < offer.Count;
            c.rt.gameObject.SetActive(has);
            if (!has) continue;
            var d = offer[i];
            int cur = Upgrades.Level(d.id), next = cur + 1;
            c.title.text = d.name();
            c.desc.text = d.desc(next);
            if (d.kind == UpKind.Bonus) c.tag.text = Loc.T("THƯỞNG", "BONUS");
            else if (cur == 0) c.tag.text = Loc.T("— MỚI —", "— NEW —");
            else c.tag.text = Loc.T("Cấp ", "Lv ") + cur + "  ›  " + next + (next >= d.maxLevel ? "  (MAX)" : "");
            c.kind.text = d.kind == UpKind.Weapon
                ? Loc.T("VŨ KHÍ", "WEAPON") + "  " + Upgrades.Count(UpKind.Weapon) + "/" + Upgrades.MaxWeapons
                : d.kind == UpKind.Passive
                    ? Loc.T("NÂNG CẤP PHỤ", "UPGRADE") + "  " + Upgrades.Count(UpKind.Passive) + "/" + Upgrades.MaxPassives
                    : Loc.T("TIÊU HAO", "CONSUMABLE");
            for (int k = c.iconBox.childCount - 1; k >= 0; k--) Destroy(c.iconBox.GetChild(k).gameObject);
            DrawIcon(c.iconBox, d.icon, 100f, Cream);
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
            // trượt lên + hiện dần, lần lượt từng thẻ
            float k = Mathf.Clamp01((t - i * 0.07f) / 0.25f);
            float ease = 1f - (1f - k) * (1f - k) * (1f - k);
            c.group.alpha = ease;
            bool over = RectTransformUtility.RectangleContainsScreenPoint(c.rt, mouse, null);
            c.hover = Mathf.MoveTowards(c.hover, over ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            c.rt.anchoredPosition = new Vector2((i - 1) * 380f, -10f - (1f - ease) * 60f + c.hover * 12f);
            c.rt.localScale = Vector3.one * (1f + c.hover * 0.04f);
            c.glow.color = new Color(1f, 0.78f, 0.35f, 0.03f + c.hover * 0.2f);
        }
        if (t > 0.3f)
        {
            int key = Inp.PickKey();
            if (key >= 0 && key < offer.Count) Pick(key);
        }
    }

    void Pick(int index)
    {
        if (offer == null || index >= offer.Count || Time.unscaledTime - shownAt < 0.3f) return;
        Upgrades.Take(offer[index]);
        pending = Mathf.Max(0, pending - 1);
        if (pending > 0 && Run.Playing) { ShowLevelUp(); return; }
        levelPanel.SetActive(false);
        offer = null;
        Run.Frozen = false;
    }

    // Vẽ icon từ các mảnh hình cơ bản
    void DrawIcon(RectTransform box, IconPart[] parts, float size, Color color)
    {
        if (parts == null) return;
        float k = size / 100f;
        foreach (var p in parts)
        {
            Color c = p.cut ? Ink : color;
            c.a *= p.alpha;
            var img = Img(box, "Part", IconPart.SpriteOf(p.shape), c);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            Anchor(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), p.pos * k, p.size * k);
            rt.localRotation = Quaternion.Euler(0f, 0f, p.rot);
        }
    }

    // =====================================================================
    //  THUA
    // =====================================================================
    void BuildOverPanel()
    {
        var dim = Img(root, "Game Over", UiArt.White, new Color(0.02f, 0.01f, 0.02f, 0.9f));
        Stretch(dim.rectTransform, 0);
        overPanel = dim.gameObject;

        var box = Img(dim.rectTransform, "Box", UiArt.Frame, Color.white);
        box.type = Image.Type.Sliced;
        Anchor(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 500));

        overTitle = Txt(box.rectTransform, "Title", 46, new Color(1f, 0.45f, 0.4f), TextAnchor.MiddleCenter, true);
        Anchor(overTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(640, 64));

        overStats = Txt(box.rectTransform, "Stats", 26, TextDim, TextAnchor.UpperCenter, false);
        Anchor(overStats.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(600, 240));
        overStats.lineSpacing = 1.25f;

        var btnImg = Img(box.rectTransform, "Again", UiArt.Panel, new Color(0.75f, 0.58f, 0.3f));
        btnImg.type = Image.Type.Sliced;
        Anchor(btnImg.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(320, 66));
        var btn = btnImg.gameObject.AddComponent<Button>();
        btn.onClick.AddListener(() => Run.WantRestart = true);
        overButton = Txt(btnImg.rectTransform, "Text", 26, Ink, TextAnchor.MiddleCenter, true);
        Stretch(overButton.rectTransform, 0);

        overPanel.SetActive(false);
    }

    void OnEnd()
    {
        levelPanel.SetActive(false);
        pending = 0;
        overPanel.SetActive(true);
        FillOver();
    }

    void FillOver()
    {
        int t = Mathf.FloorToInt(Run.Clock);
        string time = (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
        var pl = Player.Instance;
        string form = pl != null ? pl.BaseName + (Upgrades.Tier > 0 ? " • " + Upgrades.TierName(Upgrades.Tier) : "") : "";
        overStats.text =
            Loc.T("Sống sót", "Survived") + ":  <b><color=#FFFFFF>" + time + "</color></b>\n" +
            Loc.T("Cấp đạt được", "Level reached") + ":  <b><color=#FFFFFF>" + Run.Level + "</color></b>\n" +
            Loc.T("Quái đã hạ", "Enemies defeated") + ":  <b><color=#FFFFFF>" + Run.Kills + "</color></b>\n" +
            Loc.T("Hình dạng", "Form") + ":  <color=#8FDCFF>" + form + "</color>\n" +
            Loc.T("Phế liệu mang về căn cứ", "Scrap brought to base") + ":  <b><color=#F7D774>" + Run.Reward + "</color></b>";
    }

    // =====================================================================
    //  Tiện ích UI
    // =====================================================================
    static RectTransform NewRect(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image Img(Transform parent, string name, Sprite sprite, Color color)
    {
        var rt = NewRect(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        return img;
    }

    Text Txt(Transform parent, string name, int size, Color color, TextAnchor anchor, bool bold)
    {
        var rt = NewRect(parent, name);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }
}

// =====================================================================
//  UiArt - khung thẻ (nền tối dần, viền vàng, bo góc) vẽ bằng code, cắt 9 mảnh
// =====================================================================
public static class UiArt
{
    static Sprite white, frame, frameThin, panel;

    public static Sprite White { get { if (white == null) white = Make(8, 0, 0, Color.white, Color.white, Color.white, 0); return white; } }

    // Khung thẻ: nền xanh đen tối dần, viền vàng 3px, góc bo 10px
    public static Sprite Frame
    {
        get
        {
            if (frame == null)
                frame = Make(64, 10, 3, new Color(0.11f, 0.15f, 0.2f), new Color(0.04f, 0.06f, 0.09f), new Color(0.84f, 0.67f, 0.36f), 16);
            return frame;
        }
    }

    // Chỉ có viền mảnh (lớp trang trí bên trong thẻ)
    public static Sprite FrameThin
    {
        get
        {
            if (frameThin == null)
                frameThin = Make(64, 8, 1.5f, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Color.white, 14);
            return frameThin;
        }
    }

    // Ô bo góc không viền (thanh máu, nút)
    public static Sprite Panel
    {
        get
        {
            if (panel == null) panel = Make(32, 8, 0, Color.white, Color.white, Color.white, 10);
            return panel;
        }
    }

    static Sprite Make(int n, float radius, float border, Color top, Color bottom, Color edge, int slice)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[n * n];
        float h = n / 2f;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                // khoảng cách có dấu tới hình chữ nhật bo góc
                float qx = Mathf.Abs(x + 0.5f - h) - (h - radius);
                float qy = Mathf.Abs(y + 0.5f - h) - (h - radius);
                float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float a = Mathf.Clamp01(0.5f - outside);
                Color fill = Color.Lerp(bottom, top, (float)y / (n - 1));
                Color c = fill;
                if (border > 0f)
                {
                    float e = Mathf.Clamp01(outside + border + 0.5f);   // 1 = trong viền
                    c = Color.Lerp(fill, edge, e);
                }
                c.a *= a;
                if (border > 0f && fill.a == 0f) c.a = a * Mathf.Clamp01(outside + border + 0.5f) * edge.a;
                px[y * n + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                              new Vector4(slice, slice, slice, slice));
        s.hideFlags = HideFlags.HideAndDontSave;
        return s;
    }
}
