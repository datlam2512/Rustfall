using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
//  MENUS.CS - các màn hình ngoài trận, cùng phong cách "tối viền vàng"
//  với thẻ nâng cấp:
//   - MENU CHÍNH (camera lượn quanh hành tinh phía sau)
//   - HƯỚNG DẪN: 8 ô minh hoạ có icon
//   - CÀI ĐẶT / TẠM DỪNG (ESC): 3 tab Âm thanh / Hiển thị / Trò chơi
//     (âm lượng, chế độ cửa sổ, độ phân giải, VSync, giới hạn FPS, ngôn ngữ...)
//   - MÀN THUA "TÍN HIỆU ĐÃ MẤT": nhật ký hộp đen chạy chữ, con dấu đánh giá,
//     thẻ trang bị cuối trận
// =====================================================================
public class Menus : MonoBehaviour
{
    RectTransform root;

    // ---------------- Menu chính ----------------
    GameObject mainMenu;
    Text tagline, subtitle, records, tip, version;
    readonly List<CanvasGroup> mainButtons = new List<CanvasGroup>();
    Text btnStart, btnBase, btnSettings, btnHowTo, btnQuit;

    // ---------------- Căn cứ ----------------
    GameObject basePanel;
    Text baseTitle, baseSub, baseBank, baseBack;
    class BaseTile { public BaseUpgrades.Def d; public Text name, effect, next, btn; public RectTransform pips; public Image glow; public CanvasGroup btnGroup; public float flash; }
    readonly List<BaseTile> baseTiles = new List<BaseTile>();
    RectTransform titleRt;
    float menuT, tipT;
    int tipIndex;

    // ---------------- Hướng dẫn ----------------
    GameObject howTo;
    Text howTitle, howKeys, howBack;
    readonly Text[] howHead = new Text[8];
    readonly Text[] howText = new Text[8];

    // ---------------- Cài đặt / tạm dừng ----------------
    GameObject settings;
    bool settingsFromMenu;
    Text setTitle, setSub;
    // 3 tab: 0 = Âm thanh, 1 = Hiển thị, 2 = Trò chơi
    int tab;
    readonly Text[] tabLabel = new Text[3];
    readonly Image[] tabImg = new Image[3];
    readonly GameObject[] pages = new GameObject[3];
    // tab Âm thanh
    Text lblMaster, lblSfx, lblMusic, lblAmb, valMaster, valSfx, valMusic, valAmb;
    Slider sMaster, sSfx, sMusic, sAmb;
    // tab Hiển thị (chế độ cửa sổ + độ phân giải chỉ áp dụng khi bấm ÁP DỤNG)
    Text lblMode, lblRes, lblVsync, lblFpsCap, lblShowFps, valMode, valRes, valFpsCap, stVsync, stShowFps, btnApply, displayHint;
    UiSwitch swVsync, swShowFps;
    CanvasGroup fpsCapGroup, applyGroup, resGroup;
    Settings.WindowMode pendMode;
    int pendRes;
    List<Vector2Int> resolutions;
    // tab Trò chơi
    Text lblDmg, lblShake, lblFocus, lblLangRow, stDmg, stShake, stFocus;
    UiSwitch swDmg, swShake, swFocus;
    Text btnVi, btnEn;
    Image segVi, segEn;
    // nút cuối bảng
    Text btnResume, btnRestart, btnMenu, btnBack;
    GameObject pauseRow, backRow;
    // bộ đếm FPS (bật trong tab Hiển thị)
    Text fpsText;
    float fpsT;
    int fpsFrames;

    // ---------------- Màn thua ----------------
    GameObject gameOver;
    Text goTitle, goTitleR, goTitleC, goSub, goLogHead, goGradeLabel, goGrade, goRecord, goLoadoutTitle, btnAgain, btnOverMenu, goCursor;
    RectTransform goTitleRt, goStamp, goLoadout;
    Image goStampRing, goStampInner;
    readonly Text[] logLabel = new Text[5];
    readonly Text[] logValue = new Text[5];
    float overT;
    bool newRecord;
    int reward, evolvedCount;
    string grade;
    Color gradeColor;
    Biome deathBiome;
    float glitchT;
    Image goVig;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg()
    {
        Boot.Register(51, () =>
        {
            Run.HoldStart = !Boot.SkipMenu;   // lần đầu / "Menu chính" -> chờ ở menu; "Chơi lại" -> vào thẳng
            Boot.SkipMenu = false;
            Boot.New("Menus").AddComponent<Menus>();
        });
    }

    void Awake()
    {
        UiKit.EnsureEventSystem();
        root = UiKit.MakeCanvas(gameObject, 110);

        BuildMainMenu();
        BuildHowTo();
        BuildBase();
        BuildSettings();
        BuildGameOver();

        mainMenu.SetActive(Run.HoldStart);
        Run.OnEnd += OnEnd;
        Loc.Changed += Relabel;
        Relabel();
    }

    void OnDestroy() { Loc.Changed -= Relabel; }

    static Image Dim(Transform parent, string name, float alpha)
    {
        var d = UiKit.Img(parent, name, UiArt.White, new Color(0.01f, 0.015f, 0.03f, alpha));
        UiKit.Stretch(d.rectTransform, 0);
        var v = UiKit.Img(d.rectTransform, "Vignette", UiArt.Vignette, new Color(0f, 0f, 0f, 0.8f));
        UiKit.Stretch(v.rectTransform, 0);
        v.raycastTarget = false;
        return d;
    }

    // =====================================================================
    //  MENU CHÍNH
    // =====================================================================
    void BuildMainMenu()
    {
        var m = UiKit.NewRect(root, "Main Menu");
        UiKit.Stretch(m, 0);
        mainMenu = m.gameObject;

        var vig = UiKit.Img(m, "Vignette", UiArt.Vignette, new Color(0f, 0f, 0.02f, 0.9f));
        UiKit.Stretch(vig.rectTransform, 0);
        vig.raycastTarget = false;
        var side = UiKit.Img(m, "Side", UiArt.White, new Color(0.02f, 0.03f, 0.05f, 0.78f));
        UiKit.Anchor(side.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(820, 0));
        var edge = UiKit.Img(m, "Edge", UiArt.White, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.5f));
        UiKit.Anchor(edge.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(820, 0), new Vector2(3, 0));

        tagline = UiKit.Txt(m, "Tagline", 22, new Color(0.55f, 0.88f, 1f), TextAnchor.MiddleLeft, true);
        UiKit.Anchor(tagline.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -120), new Vector2(640, 34));

        // Tiêu đề: cỡ chữ vừa trong khung bên trái, không tràn qua vạch
        var title = UiKit.Txt(m, "Title", 92, UiKit.Gold, TextAnchor.MiddleLeft, true, true);
        title.text = "RUSTFALL";
        title.horizontalOverflow = HorizontalWrapMode.Overflow;
        title.resizeTextForBestFit = true;
        title.resizeTextMinSize = 60;
        title.resizeTextMaxSize = 92;
        title.horizontalOverflow = HorizontalWrapMode.Wrap;
        title.verticalOverflow = VerticalWrapMode.Truncate;     // bắt buộc để tự co chữ vừa khung
        titleRt = title.rectTransform;
        UiKit.Anchor(titleRt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(104, -150), new Vector2(660, 130));
        var outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.25f, 0.12f, 0.05f, 0.9f);
        outline.effectDistance = new Vector2(3, -3);
        var sh = title.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.7f);
        sh.effectDistance = new Vector2(6, -8);

        subtitle = UiKit.Txt(m, "Subtitle", 25, UiKit.TextDim, TextAnchor.UpperLeft, false);
        UiKit.Anchor(subtitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(112, -290), new Vector2(640, 90));

        var col = UiKit.NewRect(m, "Buttons");
        UiKit.Anchor(col, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(340, -110), new Vector2(460, 420));
        btnStart = UiKit.DarkButton(col, "Start", new Vector2(0, 160), new Vector2(460, 80), true, StartGame, 30);
        btnBase = UiKit.DarkButton(col, "Base", new Vector2(0, 74), new Vector2(460, 66), false, OpenBase, 24);
        btnSettings = UiKit.DarkButton(col, "Settings", new Vector2(0, 0), new Vector2(460, 66), false, () => OpenSettings(true), 24);
        btnHowTo = UiKit.DarkButton(col, "HowTo", new Vector2(0, -74), new Vector2(460, 66), false, OpenHowTo, 24);
        btnQuit = UiKit.DarkButton(col, "Quit", new Vector2(0, -148), new Vector2(460, 66), false, Quit, 24);
        foreach (var b in new[] { btnStart, btnBase, btnSettings, btnHowTo, btnQuit })
            mainButtons.Add(b.transform.parent.parent.gameObject.AddComponent<CanvasGroup>());

        records = UiKit.Txt(m, "Records", 21, UiKit.Cream, TextAnchor.LowerLeft, false);
        UiKit.Anchor(records.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(112, 92), new Vector2(660, 90));
        records.lineSpacing = 1.2f;
        version = UiKit.Txt(m, "Version", 16, new Color(0.55f, 0.58f, 0.66f), TextAnchor.LowerLeft, false);
        UiKit.Anchor(version.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(112, 34), new Vector2(660, 26));

        var tipBox = UiKit.Img(m, "Tip Box", UiArt.Frame, new Color(1f, 1f, 1f, 0.92f));
        tipBox.type = Image.Type.Sliced;
        UiKit.Anchor(tipBox.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 40), new Vector2(580, 100));
        tip = UiKit.Txt(tipBox.rectTransform, "Tip", 19, UiKit.TextDim, TextAnchor.MiddleLeft, false);
        UiKit.Stretch(tip.rectTransform, 22);
    }

    static readonly string[] TipsVi =
    {
        "Vũ khí đạt <color=#C79BFF>cấp 5</color> + đúng nâng cấp phụ sẽ <color=#C79BFF>TIẾN HOÁ</color>. Xem gợi ý dưới mỗi thẻ!",
        "Ao độc ở <color=#9BE36B>Đầm lầy</color> làm bạn chậm và mất máu - quái cũng bị chậm theo.",
        "Quái <color=#F7D774>tinh anh</color> viền vàng rơi pin hồi máu, phế liệu và nam châm.",
        "Không ưng 3 thẻ? Bấm <color=#F7D774>Đổi thẻ</color> (3 lần mỗi trận) hoặc <color=#F7D774>Bỏ qua</color> để lấy phế liệu.",
        "Chỉ có <color=#C39BFF>4 ô vũ khí</color> và 4 ô nâng cấp phụ. Chọn kỹ!",
        "<color=#6BE38A>Trạm sửa chữa</color> hồi 35% máu rồi khoá 60 giây - để dành lúc nguy cấp.",
        "<color=#F7D774>Thùng tiếp tế</color> rơi định kỳ - theo mũi tên vàng để nhặt Khiên, Quá tải, Bom EMP...",
    };
    static readonly string[] TipsEn =
    {
        "A weapon at <color=#C79BFF>Lv 5</color> plus the right upgrade will <color=#C79BFF>EVOLVE</color>. Check the hint under each card!",
        "Toxic pools in the <color=#9BE36B>Marsh</color> slow and hurt you - enemies get slowed too.",
        "Gold-ringed <color=#F7D774>elites</color> drop batteries, scrap and magnets.",
        "Don't like the cards? Use <color=#F7D774>Reroll</color> (3 per run) or <color=#F7D774>Skip</color> for scrap.",
        "Only <color=#C39BFF>4 weapon slots</color> and 4 upgrade slots. Choose wisely!",
        "<color=#6BE38A>Repair Stations</color> heal 35% HP then lock for 60s - save them for emergencies.",
        "<color=#F7D774>Supply crates</color> drop regularly - follow the yellow arrow for Shields, Overdrive, EMP...",
    };

    void StartGame()
    {
        if (!Run.InMenu) return;
        mainMenu.SetActive(false);
        Run.HoldStart = false;
        // tính lại chỉ số: có thể vừa mua nâng cấp căn cứ ở menu
        if (Player.Instance != null) Player.Instance.ResetForRun();
        Upgrades.Rerolls = Upgrades.RerollsPerRun + BaseUpgrades.BonusRerolls;
        Run.Begin();
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // =====================================================================
    //  HƯỚNG DẪN - 8 ô minh hoạ
    // =====================================================================
    void BuildHowTo()
    {
        var dim = Dim(root, "How To", 0.9f);
        howTo = dim.gameObject;
        var box = UiKit.DarkPanel(dim.rectTransform, "Box", new Vector2(0, 10), new Vector2(1260, 800));
        howTitle = UiKit.Title(box, new Vector2(0, 340), 40, 230);

        // icon minh hoạ cho từng ô (vẽ bằng hình cơ bản)
        var icons = new IconPart[8][];
        icons[0] = new[] { new IconPart(3, 0, 34, 28, 22), new IconPart(3, 0, -34, 28, 22, 180), new IconPart(3, 34, 0, 28, 22, -90), new IconPart(3, -34, 0, 28, 22, 90), new IconPart(1, 0, 0, 26, 26) };
        icons[1] = Upgrades.Get("blaster").icon;
        icons[2] = new[] { new IconPart(6, 0, 0, 90, 90, 0, false, 0.35f), new IconPart(2, 0, 0, 46, 66), new IconPart(3, 0, 44, 24, 18) };
        icons[3] = new[] { new IconPart(6, 0, 0, 100, 100, 0, false, 0.4f), new IconPart(4, 0, 0, 80, 80), new IconPart(2, 0, 0, 30, 60), new IconPart(2, 0, 0, 60, 30) };
        icons[4] = new[] { new IconPart(0, -22, 22, 36, 36), new IconPart(0, 22, 22, 36, 36), new IconPart(0, -22, -22, 36, 36), new IconPart(0, 22, -22, 36, 36, 0, false, 0.4f) };
        icons[5] = new[] { new IconPart(3, 0, 6, 84, 74), new IconPart(0, 0, 12, 10, 30, 0, true), new IconPart(1, 0, -16, 10, 10, 0, true) };
        icons[6] = new[] { new IconPart(5, 0, 0, 86, 86), new IconPart(0, 0, 0, 20, 60), new IconPart(0, 0, 0, 60, 20) };
        icons[7] = new[] { new IconPart(0, 0, -6, 66, 54), new IconPart(0, 0, -6, 66, 10, 0, true), new IconPart(0, 0, -6, 10, 54, 0, true), new IconPart(1, 0, 38, 14, 14) };
        Color[] tint =
        {
            new Color(0.55f, 0.88f, 1f), UiKit.Cream, new Color(0.45f, 0.9f, 1f), UiKit.Purple,
            new Color(0.78f, 0.6f, 1f), new Color(0.6f, 1f, 0.35f), new Color(0.45f, 1f, 0.6f), new Color(1f, 0.82f, 0.35f)
        };

        for (int i = 0; i < 8; i++)
        {
            int col = i % 4, row = i / 4;
            Vector2 pos = new Vector2(-445 + col * 297, 145 - row * 285);
            var tile = UiKit.Img(box, "Tile " + i, UiArt.Frame, new Color(0.85f, 0.9f, 1f, 1f));
            tile.type = Image.Type.Sliced;
            UiKit.Center(tile.rectTransform, pos, new Vector2(275, 268));
            var glow = UiKit.Img(tile.rectTransform, "Glow", Art.Glow, new Color(tint[i].r, tint[i].g, tint[i].b, 0.12f));
            UiKit.Center(glow.rectTransform, new Vector2(0, 70), new Vector2(190, 190));
            var ring = UiKit.Img(tile.rectTransform, "Ring", Art.Ring, new Color(tint[i].r, tint[i].g, tint[i].b, 0.75f));
            UiKit.Center(ring.rectTransform, new Vector2(0, 70), new Vector2(104, 104));
            var iconBox = UiKit.NewRect(tile.rectTransform, "Icon");
            UiKit.Center(iconBox, new Vector2(0, 70), new Vector2(66, 66));
            UiKit.DrawIcon(iconBox, icons[i], 66f, tint[i], UiKit.Ink);
            howHead[i] = UiKit.Txt(tile.rectTransform, "Head", 22, UiKit.Gold, TextAnchor.MiddleCenter, true);
            UiKit.Center(howHead[i].rectTransform, new Vector2(0, -6), new Vector2(255, 32));
            howText[i] = UiKit.Txt(tile.rectTransform, "Text", 17, UiKit.TextDim, TextAnchor.UpperCenter, false);
            UiKit.Center(howText[i].rectTransform, new Vector2(0, -72), new Vector2(245, 96));
            howText[i].lineSpacing = 1.05f;
        }

        howKeys = UiKit.Txt(box, "Keys", 19, UiKit.TextDim, TextAnchor.MiddleCenter, false);
        UiKit.Center(howKeys.rectTransform, new Vector2(0, -298), new Vector2(1100, 30));
        howBack = UiKit.DarkButton(box, "Back", new Vector2(0, -352), new Vector2(300, 58), true, CloseHowTo, 24);
        howTo.SetActive(false);
    }

    void OpenHowTo() { howTo.SetActive(true); }
    void CloseHowTo() { howTo.SetActive(false); }

    // =====================================================================
    //  CĂN CỨ - dùng phế liệu mua nâng cấp vĩnh viễn
    // =====================================================================
    void BuildBase()
    {
        var dim = Dim(root, "Base", 0.9f);
        basePanel = dim.gameObject;
        var box = UiKit.DarkPanel(dim.rectTransform, "Box", new Vector2(0, 10), new Vector2(1300, 820));
        baseTitle = UiKit.Title(box, new Vector2(0, 350), 40, 200);
        baseSub = UiKit.Txt(box, "Sub", 19, new Color(0.62f, 0.66f, 0.74f), TextAnchor.MiddleCenter, false);
        UiKit.Center(baseSub.rectTransform, new Vector2(0, 306), new Vector2(1000, 28));

        // kho phế liệu (góc phải trên)
        var bank = UiKit.Img(box, "Bank", UiArt.Panel, new Color(0.03f, 0.05f, 0.07f));
        bank.type = Image.Type.Sliced;
        UiKit.Center(bank.rectTransform, new Vector2(470, 350), new Vector2(240, 50));
        var bankEdge = UiKit.Img(bank.rectTransform, "Edge", UiArt.FrameThin, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.6f));
        bankEdge.type = Image.Type.Sliced;
        UiKit.Stretch(bankEdge.rectTransform, 0);
        var bolt = UiKit.Img(bank.rectTransform, "Bolt", Art.Square, new Color(1f, 0.8f, 0.35f));
        UiKit.Anchor(bolt.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30, 0), new Vector2(20, 20));
        bolt.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        var hole = UiKit.Img(bolt.rectTransform, "Hole", Art.Circle, UiKit.Ink);
        UiKit.Center(hole.rectTransform, Vector2.zero, new Vector2(8, 8));
        baseBank = UiKit.Txt(bank.rectTransform, "Amount", 24, UiKit.Gold, TextAnchor.MiddleRight, true);
        UiKit.Stretch(baseBank.rectTransform, 0);
        baseBank.rectTransform.offsetMax = new Vector2(-18, 0);

        var defs = BaseUpgrades.All;
        for (int i = 0; i < defs.Count; i++)
        {
            var d = defs[i];
            int col = i % 4, row = i / 4;
            Vector2 pos = new Vector2(-465 + col * 310, 140 - row * 305);
            var t = new BaseTile { d = d };
            t.glow = UiKit.Img(box, "Flash", Art.Glow, new Color(d.color.r, d.color.g, d.color.b, 0f));
            UiKit.Center(t.glow.rectTransform, pos, new Vector2(420, 460));
            t.glow.raycastTarget = false;
            var tile = UiKit.Img(box, d.id, UiArt.Frame, Color.white);
            tile.type = Image.Type.Sliced;
            UiKit.Center(tile.rectTransform, pos, new Vector2(290, 290));
            var ring = UiKit.Img(tile.rectTransform, "Ring", Art.Ring, new Color(d.color.r, d.color.g, d.color.b, 0.75f));
            UiKit.Center(ring.rectTransform, new Vector2(0, 84), new Vector2(92, 92));
            var iconBox = UiKit.NewRect(tile.rectTransform, "Icon");
            UiKit.Center(iconBox, new Vector2(0, 84), new Vector2(58, 58));
            UiKit.DrawIcon(iconBox, d.icon, 60f, d.color, UiKit.Ink);
            t.name = UiKit.Txt(tile.rectTransform, "Name", 21, Color.white, TextAnchor.MiddleCenter, true);
            UiKit.Center(t.name.rectTransform, new Vector2(0, 22), new Vector2(270, 30));
            t.effect = UiKit.Txt(tile.rectTransform, "Effect", 18, UiKit.TextDim, TextAnchor.MiddleCenter, false);
            UiKit.Center(t.effect.rectTransform, new Vector2(0, -10), new Vector2(270, 26));
            t.next = UiKit.Txt(tile.rectTransform, "Next", 16, new Color(0.58f, 0.62f, 0.7f), TextAnchor.MiddleCenter, false);
            UiKit.Center(t.next.rectTransform, new Vector2(0, -36), new Vector2(270, 24));
            t.pips = UiKit.NewRect(tile.rectTransform, "Pips");
            UiKit.Center(t.pips, new Vector2(0, -66), new Vector2(200, 16));
            var captured = t;
            t.btn = UiKit.DarkButton(tile.rectTransform, "Buy", new Vector2(0, -106), new Vector2(230, 52), true, () => BuyBase(captured), 19);
            t.btnGroup = t.btn.transform.parent.parent.gameObject.AddComponent<CanvasGroup>();
            baseTiles.Add(t);
        }
        baseBack = UiKit.DarkButton(box, "Back", new Vector2(0, -360), new Vector2(300, 58), false, CloseBase, 22);
        basePanel.SetActive(false);
    }

    void OpenBase() { basePanel.SetActive(true); RefreshBase(); }
    void CloseBase() { basePanel.SetActive(false); Relabel(); }

    void BuyBase(BaseTile t)
    {
        if (!BaseUpgrades.Buy(t.d)) { Sfx.Play(Snd.Block); return; }
        t.flash = 1f;
        Sfx.Play(Snd.CardPick);
        RefreshBase();
    }

    void RefreshBase()
    {
        baseBank.text = Settings.ScrapBank.ToString();
        foreach (var t in baseTiles)
        {
            int lv = BaseUpgrades.Level(t.d.id);
            int cost = BaseUpgrades.NextCost(t.d);
            t.name.text = t.d.name();
            t.effect.text = lv > 0 ? t.d.effect(lv) : Loc.T("Chưa nâng cấp", "Not upgraded");
            t.next.text = cost >= 0 ? Loc.T("Cấp sau: ", "Next: ") + t.d.effect(lv + 1).Replace("#F7D774", "#B9C0CC") : "";
            UiKit.Clear(t.pips);
            for (int k = 0; k < t.d.max; k++)
            {
                var pip = UiKit.Img(t.pips, "Pip", Art.Diamond, k < lv ? t.d.color : new Color(0.25f, 0.28f, 0.33f));
                UiKit.Center(pip.rectTransform, new Vector2((k - (t.d.max - 1) * 0.5f) * 22f, 0), new Vector2(14, 14));
            }
            bool max = cost < 0;
            bool afford = !max && Settings.ScrapBank >= cost;
            t.btn.text = max ? Loc.T("TỐI ĐA", "MAXED") : Loc.T("NÂNG CẤP  •  ", "UPGRADE  •  ") + cost;
            t.btnGroup.alpha = afford ? 1f : 0.45f;
            t.btnGroup.interactable = afford;
        }
    }

    // =====================================================================
    //  CÀI ĐẶT / TẠM DỪNG
    // =====================================================================
    void BuildSettings()
    {
        var dim = Dim(root, "Settings", 0.88f);
        settings = dim.gameObject;
        var box = UiKit.DarkPanel(dim.rectTransform, "Box", Vector2.zero, new Vector2(860, 740));
        setTitle = UiKit.Title(box, new Vector2(0, 318), 40, 190);
        setSub = UiKit.Txt(box, "Sub", 19, new Color(0.62f, 0.66f, 0.74f), TextAnchor.MiddleCenter, false);
        UiKit.Center(setSub.rectTransform, new Vector2(0, 274), new Vector2(700, 28));
        Color lc = UiKit.Cream;

        // ---- thanh tab ----
        var tabs = SegGroup(box, new Vector2(0, 218), new Vector2(660, 54));
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            tabImg[i] = SegPart(tabs, i, 3, () => ShowTab(k), out tabLabel[i]);
            var page = UiKit.NewRect(box, "Page " + i);
            UiKit.Stretch(page, 0);
            pages[i] = page.gameObject;
        }

        // ---- tab 0: ÂM THANH ----
        var p = (RectTransform)pages[0].transform;
        lblMaster = Row(p, 140, lc); sMaster = UiKit.DarkSlider(p, new Vector2(120, 140), 330, Settings.Master, v => { Settings.Master = v; RefreshValues(); }); valMaster = Val(p, 140);
        lblSfx = Row(p, 80, lc); sSfx = UiKit.DarkSlider(p, new Vector2(120, 80), 330, Settings.Sfx, v => { Settings.Sfx = v; RefreshValues(); }); valSfx = Val(p, 80);
        lblMusic = Row(p, 20, lc); sMusic = UiKit.DarkSlider(p, new Vector2(120, 20), 330, Settings.Music, v => { Settings.Music = v; RefreshValues(); }); valMusic = Val(p, 20);
        lblAmb = Row(p, -40, lc); sAmb = UiKit.DarkSlider(p, new Vector2(120, -40), 330, Settings.Ambience, v => { Settings.Ambience = v; RefreshValues(); }); valAmb = Val(p, -40);

        // ---- tab 1: HIỂN THỊ ----
        p = (RectTransform)pages[1].transform;
        lblMode = Row(p, 140, lc); valMode = Picker(p, 140, () => StepMode(-1), () => StepMode(1));
        lblRes = Row(p, 84, lc); valRes = Picker(p, 84, () => StepRes(-1), () => StepRes(1));
        resGroup = valRes.transform.parent.gameObject.AddComponent<CanvasGroup>();
        var ar = UiKit.NewRect(p, "Apply");
        UiKit.Center(ar, new Vector2(120, 30), new Vector2(220, 46));
        applyGroup = ar.gameObject.AddComponent<CanvasGroup>();
        btnApply = UiKit.DarkButton(ar, "Apply Button", Vector2.zero, new Vector2(220, 46), true, ApplyDisplay, 19);
        lblVsync = Row(p, -34, lc); swVsync = UiKit.Switch(p, new Vector2(0, -34), Settings.VSync, v => { Settings.VSync = v; RefreshValues(); }); stVsync = State(p, -34);
        lblFpsCap = Row(p, -90, lc); valFpsCap = Picker(p, -90, () => { Settings.FpsCapIndex--; RefreshValues(); }, () => { Settings.FpsCapIndex++; RefreshValues(); });
        fpsCapGroup = valFpsCap.transform.parent.gameObject.AddComponent<CanvasGroup>();
        lblShowFps = Row(p, -146, lc); swShowFps = UiKit.Switch(p, new Vector2(0, -146), Settings.ShowFps, v => { Settings.ShowFps = v; RefreshValues(); }); stShowFps = State(p, -146);
        displayHint = UiKit.Txt(p, "Hint", 16, new Color(0.62f, 0.66f, 0.74f), TextAnchor.MiddleCenter, false);
        UiKit.Center(displayHint.rectTransform, new Vector2(0, -200), new Vector2(720, 26));

        // ---- tab 2: TRÒ CHƠI ----
        p = (RectTransform)pages[2].transform;
        lblDmg = Row(p, 140, lc); swDmg = UiKit.Switch(p, new Vector2(0, 140), Settings.DamageNumbers, v => { Settings.DamageNumbers = v; RefreshValues(); }); stDmg = State(p, 140);
        lblShake = Row(p, 84, lc); swShake = UiKit.Switch(p, new Vector2(0, 84), Settings.Shake, v => { Settings.Shake = v; RefreshValues(); }); stShake = State(p, 84);
        lblFocus = Row(p, 28, lc); swFocus = UiKit.Switch(p, new Vector2(0, 28), Settings.PauseOnFocusLost, v => { Settings.PauseOnFocusLost = v; RefreshValues(); }); stFocus = State(p, 28);
        lblLangRow = Row(p, -40, lc);
        var lang = SegGroup(p, new Vector2(120, -40), new Vector2(420, 52));
        segVi = SegPart(lang, 0, 2, () => Loc.Set(Lang.VI), out btnVi);
        segEn = SegPart(lang, 1, 2, () => Loc.Set(Lang.EN), out btnEn);

        // ---- nút cuối bảng ----
        var pr = UiKit.NewRect(box, "Pause Buttons");
        UiKit.Center(pr, new Vector2(0, -292), new Vector2(780, 80));
        pauseRow = pr.gameObject;
        btnResume = UiKit.DarkButton(pr, "Resume", new Vector2(-255, 0), new Vector2(240, 64), true, Resume, 22);
        btnRestart = UiKit.DarkButton(pr, "Restart", new Vector2(0, 0), new Vector2(240, 64), false, () => { Settings.Save(); Run.WantRestart = true; }, 22);
        btnMenu = UiKit.DarkButton(pr, "Menu", new Vector2(255, 0), new Vector2(240, 64), false, GoMenu, 22);
        var br = UiKit.NewRect(box, "Back Buttons");
        UiKit.Center(br, new Vector2(0, -292), new Vector2(780, 80));
        backRow = br.gameObject;
        btnBack = UiKit.DarkButton(br, "Back", Vector2.zero, new Vector2(300, 64), true, CloseSettings, 22);

        // ---- bộ đếm FPS góc phải trên (dưới số quái hạ / phế liệu của HUD) ----
        fpsText = UiKit.Txt(root, "FPS", 16, new Color(0.6f, 1f, 0.7f), TextAnchor.MiddleRight, true, true);
        UiKit.Anchor(fpsText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -128), new Vector2(200, 26));
        fpsText.raycastTarget = false;

        ShowTab(0);
        settings.SetActive(false);
    }

    static Text Row(RectTransform box, float y, Color c)
    {
        var t = UiKit.Txt(box, "Label", 22, c, TextAnchor.MiddleLeft, false);
        UiKit.Anchor(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-340, y), new Vector2(300, 40));
        return t;
    }

    static Text Val(RectTransform box, float y)
    {
        var t = UiKit.Txt(box, "Value", 20, UiKit.Gold, TextAnchor.MiddleRight, true);
        UiKit.Center(t.rectTransform, new Vector2(340, y), new Vector2(80, 36));
        return t;
    }

    static Text State(RectTransform box, float y)
    {
        var t = UiKit.Txt(box, "State", 19, UiKit.TextDim, TextAnchor.MiddleLeft, true);
        UiKit.Anchor(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(60, y), new Vector2(160, 36));
        return t;
    }

    // Nền tối viền vàng cho một nhóm nút liền nhau (tab, chọn ngôn ngữ)
    static RectTransform SegGroup(RectTransform parent, Vector2 pos, Vector2 size)
    {
        var r = UiKit.NewRect(parent, "Segments");
        UiKit.Center(r, pos, size);
        var bg = UiKit.Img(r, "Back", UiArt.Panel, new Color(0.03f, 0.05f, 0.07f));
        bg.type = Image.Type.Sliced;
        UiKit.Stretch(bg.rectTransform, 0);
        var edge = UiKit.Img(r, "Edge", UiArt.FrameThin, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.5f));
        edge.type = Image.Type.Sliced;
        UiKit.Stretch(edge.rectTransform, 0);
        edge.raycastTarget = false;
        return r;
    }

    // Ô thứ index trong count ô của nhóm; ô đang chọn = nền vàng (đổi màu trong RefreshValues)
    static Image SegPart(RectTransform parent, int index, int count, System.Action onClick, out Text label)
    {
        var img = UiKit.Img(parent, "Segment " + index, UiArt.GoldButton, Color.white);
        img.type = Image.Type.Sliced;
        UiKit.Anchor(img.rectTransform, new Vector2((float)index / count, 0f), new Vector2((float)(index + 1) / count, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        img.rectTransform.offsetMin = new Vector2(4, 4); img.rectTransform.offsetMax = new Vector2(-4, -4);
        var b = img.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { Sfx.Play(Snd.Click); onClick(); });
        label = UiKit.Txt(img.rectTransform, "Text", 21, UiKit.Ink, TextAnchor.MiddleCenter, true);
        UiKit.Stretch(label.rectTransform, 0);
        return img;
    }

    static void PaintSeg(Image img, Text label, bool on)
    {
        img.color = on ? Color.white : new Color(1f, 1f, 1f, 0f);
        label.color = on ? UiKit.Ink : UiKit.TextDim;
    }

    // Ô chọn "<  giá trị  >" - trả về chữ hiển thị giá trị
    static Text Picker(RectTransform parent, float y, System.Action prev, System.Action next)
    {
        var r = SegGroup(parent, new Vector2(120, y), new Vector2(330, 46));
        r.name = "Picker";
        UiKit.DarkButton(r, "Prev", new Vector2(-142, 0), new Vector2(42, 40), false, prev, 22).text = "<";
        UiKit.DarkButton(r, "Next", new Vector2(142, 0), new Vector2(42, 40), false, next, 22).text = ">";
        var t = UiKit.Txt(r, "Value", 19, UiKit.Cream, TextAnchor.MiddleCenter, true);
        UiKit.Center(t.rectTransform, Vector2.zero, new Vector2(236, 40));
        return t;
    }

    void ShowTab(int i)
    {
        tab = i;
        for (int k = 0; k < 3; k++) pages[k].SetActive(k == i);
        if (tabImg[0] != null && tabLabel[0] != null) RefreshValues();
    }

    // ---- Hiển thị: chọn trước, bấm ÁP DỤNG mới đổi (tránh màn hình nháy liên tục) ----
    // Toàn màn hình luôn dùng độ phân giải gốc của màn hình -> ô kích thước chỉ dùng khi chọn Cửa sổ.
    void StepMode(int dir)
    {
        pendMode = pendMode == Settings.WindowMode.Fullscreen ? Settings.WindowMode.Windowed : Settings.WindowMode.Fullscreen;
        RefreshValues();
    }

    void StepRes(int dir)
    {
        if (pendMode != Settings.WindowMode.Windowed || resolutions == null || resolutions.Count == 0) return;
        pendRes = Mathf.Clamp(pendRes + dir, 0, resolutions.Count - 1);
        RefreshValues();
    }

    Vector2Int PendingSize()
    {
        return pendMode == Settings.WindowMode.Fullscreen ? Settings.NativeResolution : resolutions[pendRes];
    }

    bool DisplayDirty()
    {
        return resolutions != null && resolutions.Count > 0 &&
               (pendMode != Settings.CurrentWindowMode || PendingSize() != Settings.CurrentResolution);
    }

    void ApplyDisplay()
    {
        if (!DisplayDirty()) return;
        Settings.ApplyDisplay(pendMode, PendingSize());
        resyncT = 0.4f;   // Unity đổi màn hình ở khung hình sau -> đọc lại sau một chút
        RefreshValues();
    }

    // Đọc lại trạng thái màn hình thật (người chơi có thể đã bấm Alt+Enter)
    void SyncDisplay()
    {
        pendMode = Settings.CurrentWindowMode;
        resolutions = new List<Vector2Int>(Settings.WindowSizes());
        pendRes = resolutions.IndexOf(Settings.CurrentResolution);
        if (pendRes < 0)
        {
            // đang toàn màn hình: gợi ý cửa sổ lớn nhất không quá 80% chiều cao màn hình
            pendRes = 0;
            int maxH = Mathf.RoundToInt(Settings.NativeResolution.y * 0.8f);
            for (int i = 0; i < resolutions.Count; i++) if (resolutions[i].y <= maxH) pendRes = i;
        }
    }

    float resyncT;

    string ModeName(Settings.WindowMode m)
    {
        return m == Settings.WindowMode.Windowed ? Loc.T("Cửa sổ", "Windowed") : Loc.T("Toàn màn hình", "Fullscreen");
    }

    void OpenSettings(bool fromMenu)
    {
        settingsFromMenu = fromMenu;
        pauseRow.SetActive(!fromMenu);
        backRow.SetActive(fromMenu);
        sMaster.SetValueWithoutNotify(Settings.Master);
        sSfx.SetValueWithoutNotify(Settings.Sfx);
        sMusic.SetValueWithoutNotify(Settings.Music);
        sAmb.SetValueWithoutNotify(Settings.Ambience);
        swDmg.Set(Settings.DamageNumbers, true);
        swShake.Set(Settings.Shake, true);
        swFocus.Set(Settings.PauseOnFocusLost, true);
        swVsync.Set(Settings.VSync, true);
        swShowFps.Set(Settings.ShowFps, true);
        SyncDisplay();
        settings.SetActive(true);
        Relabel();
    }

    void CloseSettings()
    {
        Settings.Save();
        settings.SetActive(false);
    }

    void OpenPause()
    {
        Run.Paused = true;
        OpenSettings(false);
    }

    void Resume()
    {
        Settings.Save();
        settings.SetActive(false);
        Run.Paused = false;
    }

    void GoMenu()
    {
        Settings.Save();
        Run.WantRestart = true;
        Run.WantMenu = true;
    }

    // Rời cửa sổ game (Alt+Tab...) giữa trận -> tự mở bảng tạm dừng
    void OnApplicationFocus(bool focused)
    {
        if (!focused && Settings.PauseOnFocusLost && Run.Playing && !Run.Paused && settings != null && !settings.activeSelf)
            OpenPause();
    }

    void UpdateFps(float dt)
    {
        fpsText.gameObject.SetActive(Settings.ShowFps);
        if (!Settings.ShowFps) return;
        fpsFrames++;
        fpsT += dt;
        if (fpsT < 0.5f) return;
        fpsText.text = Mathf.RoundToInt(fpsFrames / fpsT) + " FPS";
        fpsFrames = 0;
        fpsT = 0f;
    }

    void RefreshValues()
    {
        string on = Loc.T("BẬT", "ON"), off = Loc.T("TẮT", "OFF");
        System.Action<Text, bool> St = (t, v) => { t.text = v ? on : off; t.color = v ? UiKit.Gold : UiKit.TextDim; };

        for (int k = 0; k < 3; k++) PaintSeg(tabImg[k], tabLabel[k], k == tab);

        // âm thanh
        valMaster.text = Mathf.RoundToInt(Settings.Master * 100f) + "%";
        valSfx.text = Mathf.RoundToInt(Settings.Sfx * 100f) + "%";
        valMusic.text = Mathf.RoundToInt(Settings.Music * 100f) + "%";
        valAmb.text = Mathf.RoundToInt(Settings.Ambience * 100f) + "%";

        // hiển thị
        valMode.text = ModeName(pendMode);
        bool windowed = pendMode == Settings.WindowMode.Windowed;
        valRes.text = resolutions != null && resolutions.Count > 0 ? Settings.ResolutionLabel(PendingSize()) : "-";
        resGroup.alpha = windowed ? 1f : 0.55f;          // toàn màn hình: tự theo màn hình, không chọn được
        resGroup.interactable = windowed;
        lblRes.text = windowed ? Loc.T("Kích thước cửa sổ", "Window size") : Loc.T("Độ phân giải (gốc)", "Resolution (native)");
        bool dirty = DisplayDirty();
        applyGroup.alpha = dirty ? 1f : 0.35f;
        applyGroup.interactable = dirty;
        St(stVsync, Settings.VSync);
        int cap = Settings.FpsCaps[Settings.FpsCapIndex];
        valFpsCap.text = cap > 0 ? cap + " FPS" : Loc.T("Không giới hạn", "Unlimited");
        fpsCapGroup.alpha = Settings.VSync ? 0.4f : 1f;           // VSync bật thì giới hạn FPS không có tác dụng
        fpsCapGroup.interactable = !Settings.VSync;
        St(stShowFps, Settings.ShowFps);

        // trò chơi
        St(stDmg, Settings.DamageNumbers);
        St(stShake, Settings.Shake);
        St(stFocus, Settings.PauseOnFocusLost);
        bool vi = Loc.Current == Lang.VI;
        PaintSeg(segVi, btnVi, vi);
        PaintSeg(segEn, btnEn, !vi);
    }

    // =====================================================================
    //  MÀN THUA - "TÍN HIỆU ĐÃ MẤT"
    // =====================================================================
    static readonly Color Term = new Color(0.55f, 1f, 0.72f);       // màu chữ terminal

    void BuildGameOver()
    {
        var g = UiKit.NewRect(root, "Game Over");
        UiKit.Stretch(g, 0);
        gameOver = g.gameObject;
        var dim = UiKit.Img(g, "Dim", UiArt.White, new Color(0.02f, 0.01f, 0.02f, 0.86f));
        UiKit.Stretch(dim.rectTransform, 0);
        var vig = UiKit.Img(g, "Red Vignette", UiArt.Vignette, new Color(0.55f, 0.03f, 0.06f, 0.5f));
        goVig = vig;
        UiKit.Stretch(vig.rectTransform, 0);
        vig.raycastTarget = false;
        var scan = UiKit.Img(g, "Scanlines", UiArt.Scanlines, new Color(0f, 0f, 0f, 0.18f));
        scan.type = Image.Type.Tiled;
        scan.pixelsPerUnitMultiplier = 0.5f;
        UiKit.Stretch(scan.rectTransform, 0);
        scan.raycastTarget = false;

        // sọc cảnh báo trên / dưới
        for (int s = -1; s <= 1; s += 2)
        {
            var st = UiKit.Img(g, "Stripes", UiArt.Stripes, new Color(1f, 1f, 1f, 0.85f));
            st.type = Image.Type.Tiled;
            st.pixelsPerUnitMultiplier = 0.6f;
            UiKit.Anchor(st.rectTransform, new Vector2(0, s > 0 ? 1 : 0), new Vector2(1, s > 0 ? 1 : 0), new Vector2(0.5f, s > 0 ? 1 : 0), Vector2.zero, new Vector2(0, 22));
            st.raycastTarget = false;
        }

        // tiêu đề nhiễu sóng (2 lớp màu lệch nhau)
        goTitleRt = UiKit.NewRect(g, "Title");
        UiKit.Center(goTitleRt, new Vector2(0, 380), new Vector2(1500, 110));
        goTitleC = UiKit.Txt(goTitleRt, "Cyan", 84, new Color(0.2f, 0.9f, 1f, 0.6f), TextAnchor.MiddleCenter, true);
        UiKit.Stretch(goTitleC.rectTransform, 0);
        goTitleR = UiKit.Txt(goTitleRt, "Red", 84, new Color(1f, 0.1f, 0.2f, 0.6f), TextAnchor.MiddleCenter, true);
        UiKit.Stretch(goTitleR.rectTransform, 0);
        goTitle = UiKit.Txt(goTitleRt, "Main", 84, new Color(1f, 0.92f, 0.9f), TextAnchor.MiddleCenter, true);
        UiKit.Stretch(goTitle.rectTransform, 0);
        goSub = UiKit.Txt(g, "Sub", 22, new Color(0.85f, 0.75f, 0.75f), TextAnchor.MiddleCenter, false);
        UiKit.Center(goSub.rectTransform, new Vector2(0, 310), new Vector2(1400, 34));

        // ---- Nhật ký hộp đen (bên trái) ----
        var term = UiKit.Img(g, "Terminal", UiArt.Panel, new Color(0.01f, 0.03f, 0.03f, 0.94f));
        term.type = Image.Type.Sliced;
        UiKit.Center(term.rectTransform, new Vector2(-250, 70), new Vector2(820, 360));
        var tEdge = UiKit.Img(term.rectTransform, "Edge", UiArt.FrameThin, new Color(Term.r, Term.g, Term.b, 0.55f));
        tEdge.type = Image.Type.Sliced;
        UiKit.Stretch(tEdge.rectTransform, 0);
        var tScan = UiKit.Img(term.rectTransform, "Scan", UiArt.Scanlines, new Color(Term.r, Term.g, Term.b, 0.05f));
        tScan.type = Image.Type.Tiled;
        tScan.pixelsPerUnitMultiplier = 0.5f;
        UiKit.Stretch(tScan.rectTransform, 4);
        var headBar = UiKit.Img(term.rectTransform, "Head Bar", UiArt.White, new Color(Term.r, Term.g, Term.b, 0.12f));
        UiKit.Anchor(headBar.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(-12, 40));
        goLogHead = UiKit.Txt(term.rectTransform, "Head", 18, Term, TextAnchor.MiddleLeft, true);
        UiKit.Anchor(goLogHead.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(-48, 40));
        for (int i = 0; i < 5; i++)
        {
            float y = -74 - i * 54;
            logLabel[i] = UiKit.Txt(term.rectTransform, "Label", 22, new Color(Term.r, Term.g, Term.b, 0.75f), TextAnchor.MiddleLeft, false);
            UiKit.Anchor(logLabel[i].rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(34, y), new Vector2(520, 40));
            logValue[i] = UiKit.Txt(term.rectTransform, "Value", 30, Term, TextAnchor.MiddleRight, true);
            UiKit.Anchor(logValue[i].rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-34, y), new Vector2(260, 44));
            var dots = UiKit.Img(term.rectTransform, "Leader", UiArt.White, new Color(Term.r, Term.g, Term.b, 0.12f));
            UiKit.Anchor(dots.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, y - 20), new Vector2(-68, 1));
        }
        goCursor = UiKit.Txt(term.rectTransform, "Cursor", 26, Term, TextAnchor.MiddleLeft, true, true);
        UiKit.Anchor(goCursor.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 6), new Vector2(40, 34));
        goCursor.text = "_";

        // ---- Con dấu đánh giá (bên phải) ----
        goGradeLabel = UiKit.Txt(g, "Grade Label", 22, UiKit.Gold, TextAnchor.MiddleCenter, true);
        UiKit.Center(goGradeLabel.rectTransform, new Vector2(470, 225), new Vector2(360, 34));
        goStamp = UiKit.NewRect(g, "Stamp");
        UiKit.Center(goStamp, new Vector2(470, 60), new Vector2(270, 270));
        goStampRing = UiKit.Img(goStamp, "Ring", Art.Ring, Color.white);
        UiKit.Stretch(goStampRing.rectTransform, 0);
        goStampInner = UiKit.Img(goStamp, "Inner", Art.ThinRing, Color.white);
        UiKit.Stretch(goStampInner.rectTransform, 30);
        goGrade = UiKit.Txt(goStamp, "Letter", 150, Color.white, TextAnchor.MiddleCenter, true, true);
        goGrade.font = UiKit.FontVi;      // font Kenney vẽ chữ D như ô vuông -> dùng font thường cho dễ đọc
        UiKit.Stretch(goGrade.rectTransform, 0);
        goGrade.horizontalOverflow = HorizontalWrapMode.Overflow;
        goGrade.verticalOverflow = VerticalWrapMode.Overflow;
        goRecord = UiKit.Txt(g, "Record", 22, UiKit.Cream, TextAnchor.MiddleCenter, true);
        UiKit.Center(goRecord.rectTransform, new Vector2(470, -110), new Vector2(420, 34));

        // ---- Trang bị cuối trận ----
        goLoadoutTitle = UiKit.Section(g, new Vector2(-660, -160), 1320);
        goLoadout = UiKit.NewRect(g, "Loadout");
        UiKit.Center(goLoadout, new Vector2(0, -260), new Vector2(1320, 160));

        btnAgain = UiKit.DarkButton(g, "Again", new Vector2(-190, -420), new Vector2(340, 74), true, () => Run.WantRestart = true, 24);
        btnOverMenu = UiKit.DarkButton(g, "Menu", new Vector2(190, -420), new Vector2(340, 74), false, GoMenu, 24);

        gameOver.SetActive(false);
    }

    void OnEnd()
    {
        reward = Run.Reward;
        newRecord = Settings.RecordRun(Run.Clock, Run.Kills, reward);
        deathBiome = Player.Instance != null ? Player.Instance.CurrentBiome : Biome.CrashSite;
        evolvedCount = 0;
        foreach (var id in Upgrades.Owned) if (Upgrades.IsEvolved(id)) evolvedCount++;

        // Đánh giá trận: thời gian + quái hạ + cấp + tiến hoá
        float score = Run.Clock / 60f * 8f + Run.Kills / 40f + Run.Level * 1.5f + evolvedCount * 6f + (Run.Victory ? 25f : 0f);
        if (score >= 100f) { grade = "S"; gradeColor = new Color(1f, 0.8f, 0.3f); }
        else if (score >= 70f) { grade = "A"; gradeColor = new Color(0.75f, 0.55f, 1f); }
        else if (score >= 45f) { grade = "B"; gradeColor = new Color(0.45f, 0.85f, 1f); }
        else if (score >= 25f) { grade = "C"; gradeColor = new Color(0.5f, 1f, 0.6f); }
        else { grade = "D"; gradeColor = new Color(0.75f, 0.75f, 0.8f); }

        settings.SetActive(false);
        Run.Paused = false;
        overT = 0f;
        gameOver.SetActive(true);
        FillOver();
        Sfx.Play(Run.Victory ? Snd.Evolve : Snd.GameOver);
        if (!Run.Victory) World.Shake(0.5f);
    }

    void FillOver()
    {
        bool win = Run.Victory;
        goTitle.text = goTitleR.text = goTitleC.text = win ? Loc.T("SƠ TÁN THÀNH CÔNG", "EVACUATION COMPLETE") : Loc.T("TÍN HIỆU ĐÃ MẤT", "SIGNAL LOST");
        goVig.color = win ? new Color(0.05f, 0.45f, 0.35f, 0.5f) : new Color(0.55f, 0.03f, 0.06f, 0.5f);
        var pl = Player.Instance;
        string tier = Upgrades.TierName(Upgrades.Tier);
        string who = (pl != null ? pl.BaseName : "R-01") + (tier != "" ? " • " + tier : "");
        goSub.text = win
            ? Loc.T(who + " cầm cự đủ <b>" + Settings.FormatTime(Run.Clock) + "</b> và được tàu sơ tán đưa về căn cứ <color=#F7D774>(+50 phế liệu)</color>",
                    who + " held out for <b>" + Settings.FormatTime(Run.Clock) + "</b> and was evacuated to base <color=#F7D774>(+50 scrap)</color>")
            : Loc.T(who + " ngừng hoạt động tại <b>" + World.BiomeNameLocalized(deathBiome) + "</b> sau <b>" + Settings.FormatTime(Run.Clock) + "</b>",
                    who + " went offline in the <b>" + World.BiomeNameLocalized(deathBiome) + "</b> after <b>" + Settings.FormatTime(Run.Clock) + "</b>");
        goLogHead.text = Loc.T(">  NHẬT KÝ HỘP ĐEN  //  " + (pl != null ? pl.BaseName : "R-01"), ">  BLACK BOX LOG  //  " + (pl != null ? pl.BaseName : "R-01"));
        logLabel[0].text = Loc.T("> Thời gian hoạt động", "> Uptime");
        logLabel[1].text = Loc.T("> Cấp độ đạt được", "> Level reached");
        logLabel[2].text = Loc.T("> Quái tiêu diệt", "> Enemies destroyed");
        logLabel[3].text = Loc.T("> Phế liệu thu hồi", "> Scrap recovered");
        logLabel[4].text = Loc.T("> Vũ khí tiến hoá", "> Weapons evolved");
        goGradeLabel.text = Loc.T("ĐÁNH GIÁ", "RATING");
        goGrade.text = grade;
        goRecord.text = newRecord
            ? Loc.T("<color=#FFD45A>★ KỶ LỤC MỚI ★</color>", "<color=#FFD45A>★ NEW RECORD ★</color>")
            : Loc.T("Kỷ lục: ", "Best: ") + Settings.FormatTime(Settings.BestTime);
        goLoadoutTitle.text = Loc.T("TRANG BỊ CUỐI TRẬN", "FINAL LOADOUT");
        btnAgain.text = Loc.T("CHIẾN TIẾP  (R)", "DEPLOY AGAIN  (R)");
        btnOverMenu.text = Loc.T("VỀ CĂN CỨ  (ESC)", "RETURN TO BASE  (ESC)");
        BuildLoadoutCards();
    }

    // Thẻ nhỏ cho từng món trang bị (cùng kiểu thẻ nâng cấp)
    void BuildLoadoutCards()
    {
        UiKit.Clear(goLoadout);
        var ids = new List<string>(Upgrades.Owned);
        int n = ids.Count;
        float w = 140f, gap = 14f;
        float start = -(n - 1) * (w + gap) * 0.5f;
        for (int i = 0; i < n; i++)
        {
            var d = Upgrades.Get(ids[i]);
            if (d == null) continue;
            bool evo = Upgrades.IsEvolved(d.id);
            var card = UiKit.NewRect(goLoadout, d.id);
            UiKit.Center(card, new Vector2(start + i * (w + gap), 0), new Vector2(w, 160));
            card.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            if (evo)
            {
                var glow = UiKit.Img(card, "Glow", Art.Glow, new Color(0.75f, 0.45f, 1f, 0.45f));
                UiKit.Center(glow.rectTransform, Vector2.zero, new Vector2(230, 260));
            }
            var frame = UiKit.Img(card, "Frame", UiArt.Frame, evo ? new Color(0.85f, 0.65f, 1f) : Color.white);
            frame.type = Image.Type.Sliced;
            UiKit.Stretch(frame.rectTransform, 0);
            var ring = UiKit.Img(card, "Ring", Art.Ring, evo ? new Color(0.8f, 0.55f, 1f, 0.9f) : new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.6f));
            UiKit.Center(ring.rectTransform, new Vector2(0, 32), new Vector2(76, 76));
            var icon = UiKit.NewRect(card, "Icon");
            UiKit.Center(icon, new Vector2(0, 32), new Vector2(48, 48));
            UiKit.DrawIcon(icon, d.icon, 48f, evo ? new Color(1f, 0.85f, 1f) : d.kind == UpKind.Weapon ? UiKit.Cream : new Color(0.75f, 0.88f, 1f), UiKit.Ink);
            var name = UiKit.Txt(card, "Name", 15, evo ? new Color(1f, 0.85f, 1f) : Color.white, TextAnchor.MiddleCenter, true);
            UiKit.Center(name.rectTransform, new Vector2(0, -28), new Vector2(w - 14, 40));
            name.text = evo && d.evoName != null ? d.evoName() : d.name();
            name.lineSpacing = 0.9f;
            // chấm cấp độ
            int lv = Mathf.Min(Upgrades.Level(d.id), d.maxLevel);
            if (evo)
            {
                var tag = UiKit.Txt(card, "Evo", 14, UiKit.Purple, TextAnchor.MiddleCenter, true);
                UiKit.Center(tag.rectTransform, new Vector2(0, -60), new Vector2(w, 22));
                tag.text = Loc.T("TIẾN HOÁ", "EVOLVED");
            }
            else
            {
                for (int k = 0; k < d.maxLevel; k++)
                {
                    var pip = UiKit.Img(card, "Pip", Art.Diamond, k < lv ? UiKit.Gold : new Color(0.3f, 0.32f, 0.38f));
                    UiKit.Center(pip.rectTransform, new Vector2((k - (d.maxLevel - 1) * 0.5f) * 17f, -60), new Vector2(12, 12));
                }
            }
        }
    }

    void UpdateGameOver(float dt)
    {
        overT += dt;

        // tiêu đề: nhiễu sóng mạnh lúc đầu, thỉnh thoảng giật lại
        glitchT -= dt;
        bool glitch = overT < 0.8f || glitchT < 0f;
        if (glitchT < -0.12f) glitchT = Random.Range(1.5f, 3.5f);
        float j = glitch ? 10f : 2f;
        goTitleR.rectTransform.anchoredPosition = new Vector2(Random.Range(-j, j), Random.Range(-j * 0.3f, j * 0.3f));
        goTitleC.rectTransform.anchoredPosition = new Vector2(Random.Range(-j, j), Random.Range(-j * 0.3f, j * 0.3f));
        goTitleRt.anchoredPosition = new Vector2(glitch ? Random.Range(-6f, 6f) : 0f, 380f);
        float k = Mathf.Clamp01(overT / 0.35f);
        goTitle.color = Run.Victory ? new Color(0.85f, 1f, 0.92f, k) : new Color(1f, 0.92f, 0.9f, k);

        // nhật ký chạy từng dòng, số đếm dần
        float[] targets = { Run.Clock, Run.Level, Run.Kills, reward, evolvedCount };
        for (int i = 0; i < 5; i++)
        {
            float start = 0.45f + i * 0.28f;
            float p = Mathf.Clamp01((overT - start) / 0.5f);
            bool on = overT >= start;
            logLabel[i].gameObject.SetActive(on);
            logValue[i].gameObject.SetActive(on);
            if (!on) continue;
            float e = 1f - (1f - p) * (1f - p);
            logValue[i].text = i == 0 ? Settings.FormatTime(targets[0] * e)
                             : i == 3 ? "+" + Mathf.RoundToInt(targets[i] * e)
                             : Mathf.RoundToInt(targets[i] * e).ToString();
        }
        goCursor.color = new Color(Term.r, Term.g, Term.b, Mathf.Repeat(overT, 0.8f) < 0.4f ? 1f : 0f);
        goCursor.rectTransform.anchoredPosition = new Vector2(30, 6);

        // con dấu đóng xuống sau khi nhật ký chạy xong
        float stampAt = 0.45f + 5 * 0.28f + 0.2f;
        float sp = Mathf.Clamp01((overT - stampAt) / 0.22f);
        goStamp.gameObject.SetActive(overT >= stampAt);
        goGradeLabel.gameObject.SetActive(overT >= stampAt);
        goRecord.gameObject.SetActive(overT >= stampAt + 0.3f);
        if (overT >= stampAt)
        {
            float s = Mathf.Lerp(2.2f, 1f, sp * sp);
            goStamp.localScale = Vector3.one * s;
            goStamp.localRotation = Quaternion.Euler(0f, 0f, -12f);
            Color c = gradeColor; c.a = sp;
            goStampRing.color = c;
            goStampInner.color = new Color(c.r, c.g, c.b, sp * 0.6f);
            goGrade.color = c;
            if (sp >= 1f && overT - dt < stampAt + 0.22f) { World.Shake(0.3f); Sfx.Play(Snd.Beam, 0.7f); }
        }

        // thẻ trang bị hiện lần lượt
        for (int i = 0; i < goLoadout.childCount; i++)
        {
            var cg = goLoadout.GetChild(i).GetComponent<CanvasGroup>();
            if (cg == null) continue;
            float a = Mathf.Clamp01((overT - stampAt - 0.3f - i * 0.08f) / 0.25f);
            cg.alpha = a;
            cg.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, a);
        }

        if (overT > 0.6f && (Inp.Restart() || Inp.Confirm())) Run.WantRestart = true;
    }

    // =====================================================================
    //  Cập nhật chung
    // =====================================================================
    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (Inp.Escape())
        {
            if (howTo.activeSelf) CloseHowTo();
            else if (basePanel.activeSelf) CloseBase();
            else if (settings.activeSelf) { if (settingsFromMenu) CloseSettings(); else Resume(); }
            else if (Run.Over) GoMenu();
            else if (Run.Playing) OpenPause();
        }

        if (mainMenu.activeSelf)
        {
            menuT += dt;
            // các nút trượt vào lần lượt
            for (int i = 0; i < mainButtons.Count; i++)
            {
                float k = Mathf.Clamp01((menuT - 0.15f - i * 0.08f) / 0.35f);
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                var cg = mainButtons[i];
                cg.alpha = e;
                var rt = (RectTransform)cg.transform;
                rt.anchoredPosition = new Vector2(Mathf.Lerp(-120f, 0f, e), rt.anchoredPosition.y);
            }
            titleRt.anchoredPosition = new Vector2(104, -150 + Mathf.Sin(menuT * 1.4f) * 6f);
            tipT += dt;
            if (tipT > 6f) { tipT = 0f; tipIndex = (tipIndex + 1) % TipsVi.Length; RelabelTip(); }
            if (!settings.activeSelf && !howTo.activeSelf && !basePanel.activeSelf && Inp.Confirm()) StartGame();
            foreach (var t in baseTiles)
            {
                if (t.flash <= 0f) continue;
                t.flash = Mathf.MoveTowards(t.flash, 0f, dt * 2f);
                t.glow.color = new Color(t.d.color.r, t.d.color.g, t.d.color.b, t.flash * 0.6f);
            }
        }

        if (gameOver.activeSelf) UpdateGameOver(dt);
        UpdateFps(dt);
        if (resyncT > 0f)
        {
            resyncT -= dt;
            if (resyncT <= 0f && settings.activeSelf) { SyncDisplay(); RefreshValues(); }
        }
    }

    void RelabelTip()
    {
        tip.text = Loc.T("<b><color=#F7D774>MẸO</color></b>   ", "<b><color=#F7D774>TIP</color></b>   ") +
                   (Loc.Current == Lang.VI ? TipsVi[tipIndex] : TipsEn[tipIndex]);
    }

    void Relabel()
    {
        UiKit.RefreshFonts();
        // menu chính
        tagline.text = Loc.T("ROGUELITE SINH TỒN  •  ROBOT", "ROBOT SURVIVAL ROGUELITE");
        subtitle.text = Loc.T("Một robot nhỏ. Một hành tinh gỉ sét. Bầy quái vô tận.\nNhặt linh kiện, tiến hoá vũ khí, sống sót lâu nhất có thể.",
                              "One tiny robot. One rust planet. An endless swarm.\nSalvage parts, evolve weapons, survive as long as you can.");
        btnStart.text = Loc.T("BẮT ĐẦU", "START");
        btnBase.text = Loc.T("CĂN CỨ", "BASE");
        baseTitle.text = Loc.T("CĂN CỨ", "BASE");
        baseSub.text = Loc.T("Dùng phế liệu mang về từ các trận để nâng cấp robot vĩnh viễn", "Spend scrap from your runs on permanent robot upgrades");
        baseBack.text = Loc.T("QUAY LẠI", "BACK");
        if (basePanel.activeSelf) RefreshBase();
        btnSettings.text = Loc.T("CÀI ĐẶT", "SETTINGS");
        btnHowTo.text = Loc.T("HƯỚNG DẪN", "HOW TO PLAY");
        btnQuit.text = Loc.T("THOÁT", "QUIT");
        records.text =
            Loc.T("Kỷ lục sống sót", "Best time") + ":  <b><color=#FFFFFF>" + Settings.FormatTime(Settings.BestTime) + "</color></b>     " +
            Loc.T("Hạ nhiều nhất", "Most kills") + ":  <b><color=#FFFFFF>" + Settings.BestKills + "</color></b>\n" +
            Loc.T("Kho phế liệu căn cứ", "Base scrap bank") + ":  <b><color=#F7D774>" + Settings.ScrapBank + "</color></b>     " +
            Loc.T("Số trận", "Runs") + ":  <b><color=#FFFFFF>" + Settings.Runs + "</color></b>";
        version.text = Loc.T("Rustfall v0.5  •  Hình ảnh & âm thanh: Kenney (CC0)", "Rustfall v0.5  •  Art & audio: Kenney (CC0)");
        RelabelTip();

        // hướng dẫn
        howTitle.text = Loc.T("HƯỚNG DẪN", "HOW TO PLAY");
        string[] hv =
        {
            "DI CHUYỂN", "W A S D / phím mũi tên,\nhoặc giữ chuột về hướng muốn đi.",
            "TỰ TẤN CÔNG", "Robot tự bắn kẻ địch gần nhất.\nBạn chỉ cần né và chọn đường.",
            "LÊN CẤP", "Nhặt <color=#6FD6FF>năng lượng</color> → chọn 1/3 thẻ.\nKhông ưng: <color=#F7D774>Đổi thẻ</color> hoặc <color=#F7D774>Bỏ qua</color>.",
            "TIẾN HOÁ", "Vũ khí <color=#C79BFF>cấp 5</color> + đúng nâng cấp phụ\n→ thẻ tím <color=#C79BFF>TIẾN HOÁ</color>.",
            "GIỚI HẠN", "<color=#C39BFF>4 vũ khí</color> + <color=#C39BFF>4 nâng cấp phụ</color>,\nmỗi món tối đa cấp 5.",
            "NGUY HIỂM", "<color=#9BE36B>Ao độc</color> làm chậm & mất máu.\nQuái <color=#F7D774>tinh anh</color> viền vàng rất trâu.",
            "TRẠM SỬA CHỮA", "Đứng vào: hồi <color=#6BE38A>35% máu</color>.\nSau đó trạm khoá <color=#FF9F43>60 giây</color>.",
            "THÙNG TIẾP TẾ", "Theo <color=#F7D774>mũi tên vàng</color>: Khiên,\nQuá tải, Bom EMP, Nam châm...",
        };
        string[] he =
        {
            "MOVE", "W A S D / arrow keys,\nor hold the mouse where you want to go.",
            "AUTO-FIRE", "The robot shoots the nearest enemy.\nYou just dodge and position.",
            "LEVEL UP", "Collect <color=#6FD6FF>energy</color> → pick 1 of 3 cards.\nDon't like them? <color=#F7D774>Reroll</color> or <color=#F7D774>Skip</color>.",
            "EVOLUTION", "<color=#C79BFF>Lv 5</color> weapon + its matching upgrade\n→ a purple <color=#C79BFF>EVOLUTION</color> card.",
            "SLOTS", "<color=#C39BFF>4 weapons</color> + <color=#C39BFF>4 upgrades</color>,\neach up to level 5.",
            "DANGER", "<color=#9BE36B>Toxic pools</color> slow and hurt.\nGold-ringed <color=#F7D774>elites</color> are tough.",
            "REPAIR STATION", "Stand on it: heal <color=#6BE38A>35% HP</color>.\nThen it locks for <color=#FF9F43>60 seconds</color>.",
            "SUPPLY CRATE", "Follow the <color=#F7D774>yellow arrow</color>: Shield,\nOverdrive, EMP bomb, Magnet...",
        };
        var src = Loc.Current == Lang.VI ? hv : he;
        for (int i = 0; i < 8; i++) { howHead[i].text = src[i * 2]; howText[i].text = src[i * 2 + 1]; }
        howKeys.text = Loc.T("<color=#F7D774>ESC</color> Tạm dừng      <color=#F7D774>1 / 2 / 3</color> Chọn thẻ      <color=#F7D774>R</color> Chơi lại khi thua      <color=#F7D774>Enter</color> Bắt đầu",
                             "<color=#F7D774>ESC</color> Pause      <color=#F7D774>1 / 2 / 3</color> Pick card      <color=#F7D774>R</color> Restart after defeat      <color=#F7D774>Enter</color> Start");
        howBack.text = Loc.T("ĐÃ HIỂU", "GOT IT");

        // cài đặt
        setTitle.text = settingsFromMenu ? Loc.T("CÀI ĐẶT", "SETTINGS") : Loc.T("TẠM DỪNG", "PAUSED");
        setSub.text = settingsFromMenu ? "" : Loc.T("Trận đấu đang dừng  •  ", "Run paused  •  ") + Settings.FormatTime(Run.Clock) + "  •  " + Loc.T("Cấp ", "Lv ") + Run.Level;
        tabLabel[0].text = Loc.T("ÂM THANH", "AUDIO");
        tabLabel[1].text = Loc.T("HIỂN THỊ", "DISPLAY");
        tabLabel[2].text = Loc.T("TRÒ CHƠI", "GAMEPLAY");
        lblMaster.text = Loc.T("Âm lượng tổng", "Master volume");
        lblSfx.text = Loc.T("Hiệu ứng", "Sound effects");
        lblMusic.text = Loc.T("Nhạc nền", "Music");
        lblAmb.text = Loc.T("Âm thanh môi trường", "Ambience");
        lblMode.text = Loc.T("Chế độ hiển thị", "Display mode");
        btnApply.text = Loc.T("ÁP DỤNG", "APPLY");
        lblVsync.text = "VSync";
        lblFpsCap.text = Loc.T("Giới hạn FPS", "Frame rate limit");
        lblShowFps.text = Loc.T("Hiện FPS", "Show FPS");
        displayHint.text = Loc.T("<color=#F7D774>Alt + Enter</color>: chuyển nhanh toàn màn hình / cửa sổ",
                                 "<color=#F7D774>Alt + Enter</color>: quick toggle fullscreen / windowed");
        lblDmg.text = Loc.T("Số sát thương", "Damage numbers");
        lblShake.text = Loc.T("Rung màn hình", "Screen shake");
        lblFocus.text = Loc.T("Tạm dừng khi rời cửa sổ", "Pause when unfocused");
        lblLangRow.text = Loc.T("Ngôn ngữ", "Language");
        btnVi.text = "Tiếng Việt";
        btnVi.font = UiKit.FontVi;      // font Kenney không có dấu tiếng Việt
        btnEn.text = "English";
        btnResume.text = Loc.T("TIẾP TỤC", "RESUME");
        btnRestart.text = Loc.T("CHƠI LẠI", "RESTART");
        btnMenu.text = Loc.T("MENU CHÍNH", "MAIN MENU");
        btnBack.text = Loc.T("QUAY LẠI", "BACK");
        RefreshValues();

        if (gameOver.activeSelf) FillOver();
    }
}
