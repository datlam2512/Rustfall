using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================
//  MENUS.CS - các màn hình ngoài trận:
//   - MENU CHÍNH khi vào game (camera lượn quanh hành tinh phía sau)
//   - HƯỚNG DẪN chơi
//   - CÀI ĐẶT / TẠM DỪNG (phím ESC): ngôn ngữ, âm lượng, số sát thương, rung màn hình
//   - MÀN THUA: thống kê đếm số, kỷ lục, trang bị đã dùng
// =====================================================================
public class Menus : MonoBehaviour
{
    RustfallSkin skin;
    RectTransform root;

    // Menu chính
    GameObject mainMenu;
    Text tagline, subtitle, records, tip, version;
    readonly List<RectTransform> mainButtons = new List<RectTransform>();
    Text btnStart, btnSettings, btnHowTo, btnQuit;
    RectTransform titleRt;
    float menuT, tipT;
    int tipIndex;

    // Hướng dẫn
    GameObject howTo;
    Text howTitle, howBody, howBack;

    // Cài đặt / tạm dừng
    GameObject settings;
    bool settingsLight, settingsFromMenu;
    Text setTitle, lblLang, lblMaster, lblSfx, lblMusic, lblDmg, lblShake;
    Text valMaster, valSfx, valMusic, btnVi, btnEn, btnDmg, btnShake;
    Text btnResume, btnRestart, btnMenu, btnBack;
    GameObject pauseRow, backRow;
    Slider sMaster, sSfx, sMusic;

    // Màn thua
    GameObject gameOver;
    bool overLight;
    Text overHeadline, overFlavor, overTab, overForm, overLoadoutTitle, overRecord, btnAgain, btnOverMenu;
    RectTransform overHeadRt, loadout, recordRt;
    readonly Text[] tileLabel = new Text[4];
    readonly Text[] tileValue = new Text[4];
    float overT;
    bool newRecord;
    int reward;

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
        skin = UiKit.Skin;
        UiKit.EnsureEventSystem();
        root = UiKit.MakeCanvas(gameObject, 110);

        BuildMainMenu();
        BuildHowTo();
        BuildSettings();
        BuildGameOver();

        mainMenu.SetActive(Run.HoldStart);
        Run.OnEnd += OnEnd;
        Loc.Changed += Relabel;
        Relabel();
    }

    void OnDestroy() { Loc.Changed -= Relabel; }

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
        var side = UiKit.Img(m, "Side", UiArt.White, new Color(0.02f, 0.03f, 0.05f, 0.72f));
        UiKit.Anchor(side.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(760, 0));
        var edge = UiKit.Img(m, "Edge", UiArt.White, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.5f));
        UiKit.Anchor(edge.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(760, 0), new Vector2(3, 0));

        tagline = UiKit.Txt(m, "Tagline", 22, new Color(0.55f, 0.88f, 1f), TextAnchor.MiddleLeft, true);
        UiKit.Anchor(tagline.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -120), new Vector2(620, 34));

        var title = UiKit.Txt(m, "Title", 108, UiKit.Gold, TextAnchor.MiddleLeft, true, true);
        title.text = "RUSTFALL";
        title.horizontalOverflow = HorizontalWrapMode.Overflow;   // font Kenney rộng -> không cho xuống dòng
        titleRt = title.rectTransform;
        UiKit.Anchor(titleRt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(104, -150), new Vector2(760, 150));
        var outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.25f, 0.12f, 0.05f, 0.9f);
        outline.effectDistance = new Vector2(3, -3);
        var sh = title.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.7f);
        sh.effectDistance = new Vector2(6, -8);

        subtitle = UiKit.Txt(m, "Subtitle", 26, UiKit.TextDim, TextAnchor.UpperLeft, false);
        UiKit.Anchor(subtitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(112, -300), new Vector2(620, 80));

        var col = UiKit.NewRect(m, "Buttons");
        UiKit.Anchor(col, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(330, -110), new Vector2(440, 420));
        btnStart = UiKit.Button(col, "Start", new Vector2(0, 135), new Vector2(440, 78), new Color(1f, 0.84f, 0.5f), StartGame, 30);
        btnSettings = UiKit.Button(col, "Settings", new Vector2(0, 45), new Vector2(440, 70), Color.white, () => OpenSettings(true));
        btnHowTo = UiKit.Button(col, "HowTo", new Vector2(0, -38), new Vector2(440, 70), Color.white, OpenHowTo);
        btnQuit = UiKit.Button(col, "Quit", new Vector2(0, -121), new Vector2(440, 70), new Color(0.85f, 0.86f, 0.9f), Quit);
        foreach (var b in new[] { btnStart, btnSettings, btnHowTo, btnQuit }) mainButtons.Add((RectTransform)b.transform.parent);

        records = UiKit.Txt(m, "Records", 21, UiKit.Cream, TextAnchor.LowerLeft, false);
        UiKit.Anchor(records.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(112, 92), new Vector2(620, 90));
        records.lineSpacing = 1.2f;
        version = UiKit.Txt(m, "Version", 16, new Color(0.55f, 0.58f, 0.66f), TextAnchor.LowerLeft, false);
        UiKit.Anchor(version.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(112, 34), new Vector2(620, 26));

        var tipBox = UiKit.Img(m, "Tip Box", UiArt.Frame, new Color(1f, 1f, 1f, 0.92f));
        tipBox.type = Image.Type.Sliced;
        UiKit.Anchor(tipBox.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 40), new Vector2(560, 96));
        tip = UiKit.Txt(tipBox.rectTransform, "Tip", 19, UiKit.TextDim, TextAnchor.MiddleLeft, false);
        UiKit.Stretch(tip.rectTransform, 22);
    }

    static readonly string[] TipsVi =
    {
        "Vũ khí đạt <color=#C79BFF>cấp 5</color> + đúng nâng cấp phụ sẽ <color=#C79BFF>TIẾN HOÁ</color>. Xem gợi ý dưới mỗi thẻ!",
        "Ao độc ở <color=#9BE36B>Đầm lầy</color> làm bạn chậm và mất máu - quái cũng bị chậm theo.",
        "Quái <color=#F7D774>tinh anh</color> viền vàng xuất hiện mỗi 2 phút, rơi pin hồi máu và nam châm.",
        "Mỗi lần lên cấp robot được <color=#6BE38A>hồi đầy máu</color> - đừng ngại lao vào đám đông.",
        "Chỉ có <color=#C39BFF>4 ô vũ khí</color> và 4 ô nâng cấp phụ. Chọn kỹ!",
        "Đứng vào <color=#6BE38A>Trạm sửa chữa</color> cạnh mỗi trạm phát sóng để hồi máu. Trạm cạn pin sẽ tự nạp lại.",
        "<color=#F7D774>Thùng tiếp tế</color> rơi xuống định kỳ - theo mũi tên vàng trên màn hình để nhặt Khiên, Quá tải, Bom EMP...",
    };
    static readonly string[] TipsEn =
    {
        "A weapon at <color=#C79BFF>Lv 5</color> plus the right upgrade will <color=#C79BFF>EVOLVE</color>. Check the hint under each card!",
        "Toxic pools in the <color=#9BE36B>Marsh</color> slow and hurt you - enemies get slowed too.",
        "Gold-ringed <color=#F7D774>elites</color> appear every 2 minutes and drop batteries and magnets.",
        "Every level up <color=#6BE38A>fully heals</color> the robot - don't be afraid to dive in.",
        "Only <color=#C39BFF>4 weapon slots</color> and 4 upgrade slots. Choose wisely!",
        "Stand on a <color=#6BE38A>Repair Station</color> next to each relay tower to heal. Empty stations recharge over time.",
        "<color=#F7D774>Supply crates</color> drop regularly - follow the yellow arrow for Shields, Overdrive, EMP bombs...",
    };

    void StartGame()
    {
        if (!Run.InMenu) return;
        mainMenu.SetActive(false);
        Run.HoldStart = false;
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
    //  HƯỚNG DẪN
    // =====================================================================
    void BuildHowTo()
    {
        var dim = UiKit.Img(root, "How To", UiArt.White, new Color(0f, 0f, 0.02f, 0.88f));
        UiKit.Stretch(dim.rectTransform, 0);
        howTo = dim.gameObject;
        RectTransform box;
        bool light = UiKit.Panel(dim.rectTransform, "Box", new Vector2(980, 640), true, out box, out howTitle);
        howBody = UiKit.Txt(box, "Body", 23, light ? UiKit.DarkText : UiKit.TextDim, TextAnchor.UpperLeft, false);
        UiKit.Anchor(howBody.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(860, 420));
        howBody.lineSpacing = 1.25f;
        howBack = UiKit.Button(box, "Back", new Vector2(0, -250), new Vector2(300, 66), new Color(1f, 0.84f, 0.5f), CloseHowTo);
        howTo.SetActive(false);
    }

    void OpenHowTo() { howTo.SetActive(true); }
    void CloseHowTo() { howTo.SetActive(false); }

    // =====================================================================
    //  CÀI ĐẶT / TẠM DỪNG
    // =====================================================================
    void BuildSettings()
    {
        var dim = UiKit.Img(root, "Settings", UiArt.White, new Color(0f, 0f, 0.02f, 0.88f));
        UiKit.Stretch(dim.rectTransform, 0);
        settings = dim.gameObject;
        RectTransform box;
        settingsLight = UiKit.Panel(dim.rectTransform, "Box", new Vector2(820, 700), true, out box, out setTitle);
        Color lc = settingsLight ? UiKit.DarkText : UiKit.TextDim;

        float y = 200f;
        lblLang = Label(box, y, lc);
        btnVi = UiKit.Button(box, "VI", new Vector2(95, y), new Vector2(200, 56), Color.white, () => Loc.Set(Lang.VI), 22);
        btnEn = UiKit.Button(box, "EN", new Vector2(305, y), new Vector2(200, 56), Color.white, () => Loc.Set(Lang.EN), 22);

        y -= 82f;
        lblMaster = Label(box, y, lc);
        sMaster = UiKit.Slider(box, new Vector2(170, y), 340, Settings.Master, v => { Settings.Master = v; RefreshValues(); });
        valMaster = Value(box, y, lc);
        y -= 72f;
        lblSfx = Label(box, y, lc);
        sSfx = UiKit.Slider(box, new Vector2(170, y), 340, Settings.Sfx, v => { Settings.Sfx = v; RefreshValues(); });
        valSfx = Value(box, y, lc);
        y -= 72f;
        lblMusic = Label(box, y, lc);
        sMusic = UiKit.Slider(box, new Vector2(170, y), 340, Settings.Music, v => { Settings.Music = v; RefreshValues(); });
        valMusic = Value(box, y, lc);

        y -= 82f;
        lblDmg = Label(box, y, lc);
        btnDmg = UiKit.Button(box, "DmgNum", new Vector2(200, y), new Vector2(200, 56), Color.white, () => { Settings.DamageNumbers = !Settings.DamageNumbers; RefreshValues(); }, 22);
        y -= 72f;
        lblShake = Label(box, y, lc);
        btnShake = UiKit.Button(box, "Shake", new Vector2(200, y), new Vector2(200, 56), Color.white, () => { Settings.Shake = !Settings.Shake; RefreshValues(); }, 22);

        // nút cuối bảng: trong trận (Tiếp tục / Chơi lại / Menu) hoặc ở menu (Quay lại)
        var pr = UiKit.NewRect(box, "Pause Buttons");
        UiKit.Center(pr, new Vector2(0, -280), new Vector2(760, 80));
        pauseRow = pr.gameObject;
        btnResume = UiKit.Button(pr, "Resume", new Vector2(-250, 0), new Vector2(236, 68), new Color(1f, 0.84f, 0.5f), Resume, 23);
        btnRestart = UiKit.Button(pr, "Restart", new Vector2(0, 0), new Vector2(236, 68), Color.white, () => { Settings.Save(); Run.WantRestart = true; }, 23);
        btnMenu = UiKit.Button(pr, "Menu", new Vector2(250, 0), new Vector2(236, 68), Color.white, GoMenu, 23);
        var br = UiKit.NewRect(box, "Back Buttons");
        UiKit.Center(br, new Vector2(0, -280), new Vector2(760, 80));
        backRow = br.gameObject;
        btnBack = UiKit.Button(br, "Back", Vector2.zero, new Vector2(300, 68), new Color(1f, 0.84f, 0.5f), CloseSettings, 23);

        settings.SetActive(false);
    }

    Text Label(RectTransform box, float y, Color c)
    {
        var t = UiKit.Txt(box, "Label", 24, c, TextAnchor.MiddleLeft, true);
        UiKit.Center(t.rectTransform, new Vector2(-225, y), new Vector2(300, 50));
        return t;
    }

    Text Value(RectTransform box, float y, Color c)
    {
        var t = UiKit.Txt(box, "Value", 21, c, TextAnchor.MiddleRight, true);
        UiKit.Center(t.rectTransform, new Vector2(360, y), new Vector2(80, 40));
        return t;
    }

    void OpenSettings(bool fromMenu)
    {
        settingsFromMenu = fromMenu;
        pauseRow.SetActive(!fromMenu);
        backRow.SetActive(fromMenu);
        sMaster.SetValueWithoutNotify(Settings.Master);
        sSfx.SetValueWithoutNotify(Settings.Sfx);
        sMusic.SetValueWithoutNotify(Settings.Music);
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

    void RefreshValues()
    {
        valMaster.text = Mathf.RoundToInt(Settings.Master * 100f) + "%";
        valSfx.text = Mathf.RoundToInt(Settings.Sfx * 100f) + "%";
        valMusic.text = Mathf.RoundToInt(Settings.Music * 100f) + "%";
        btnDmg.text = Settings.DamageNumbers ? Loc.T("BẬT", "ON") : Loc.T("TẮT", "OFF");
        btnShake.text = Settings.Shake ? Loc.T("BẬT", "ON") : Loc.T("TẮT", "OFF");
        SetOn(btnDmg, Settings.DamageNumbers);
        SetOn(btnShake, Settings.Shake);
        SetOn(btnVi, Loc.Current == Lang.VI);
        SetOn(btnEn, Loc.Current == Lang.EN);
    }

    // Nút đang chọn: vàng; không chọn: xám
    static void SetOn(Text label, bool on)
    {
        var img = label.transform.parent.GetComponent<Image>();
        var hover = img.GetComponent<UiHover>();
        Color c = on ? new Color(1f, 0.84f, 0.5f) : new Color(0.78f, 0.8f, 0.85f);
        img.color = c;
        if (hover != null) { hover.normal = c; hover.hover = Color.Lerp(c, Color.white, 0.35f); }
    }

    // =====================================================================
    //  MÀN THUA
    // =====================================================================
    void BuildGameOver()
    {
        var g = UiKit.NewRect(root, "Game Over");
        UiKit.Stretch(g, 0);
        gameOver = g.gameObject;
        var dim = UiKit.Img(g, "Dim", UiArt.White, new Color(0.03f, 0.01f, 0.02f, 0.78f));
        UiKit.Stretch(dim.rectTransform, 0);
        var vig = UiKit.Img(g, "Vignette", UiArt.Vignette, new Color(0.45f, 0.02f, 0.05f, 0.8f));
        UiKit.Stretch(vig.rectTransform, 0);
        vig.raycastTarget = false;

        overHeadline = UiKit.Txt(g, "Headline", 78, new Color(1f, 0.38f, 0.35f), TextAnchor.MiddleCenter, true);
        overHeadRt = overHeadline.rectTransform;
        UiKit.Center(overHeadRt, new Vector2(0, 395), new Vector2(1400, 100));
        var ol = overHeadline.gameObject.AddComponent<Outline>();
        ol.effectColor = new Color(0.2f, 0f, 0f, 0.9f);
        ol.effectDistance = new Vector2(3, -3);
        overFlavor = UiKit.Txt(g, "Flavor", 24, UiKit.TextDim, TextAnchor.MiddleCenter, false);
        UiKit.Center(overFlavor.rectTransform, new Vector2(0, 328), new Vector2(1200, 40));

        RectTransform box;
        overLight = UiKit.Panel(g, "Report", new Vector2(1160, 520), false, out box, out overTab);
        box.anchoredPosition = new Vector2(0, 10);
        Color tc = overLight ? UiKit.DarkText : UiKit.TextDim;

        // 4 ô thống kê
        Vector2[] pos = { new Vector2(-405, 95), new Vector2(-145, 95), new Vector2(-405, -85), new Vector2(-145, -85) };
        Color[] accent = { new Color(0.3f, 0.7f, 1f), new Color(0.95f, 0.7f, 0.25f), new Color(0.95f, 0.35f, 0.35f), new Color(0.95f, 0.8f, 0.3f) };
        for (int i = 0; i < 4; i++)
        {
            bool kenney = skin != null && skin.uiSlot != null;
            var tile = UiKit.Img(box, "Tile " + i, UiKit.Sk(kenney ? skin.uiSlot : null, UiArt.Frame), kenney ? new Color(0.88f, 0.9f, 0.94f) : Color.white);
            UiKit.Slice(tile, kenney ? 1f : 1f);
            if (!kenney) tile.type = Image.Type.Sliced;
            UiKit.Center(tile.rectTransform, pos[i], new Vector2(240, 160));
            var bar = UiKit.Img(tile.rectTransform, "Accent", UiArt.White, accent[i]);
            UiKit.Anchor(bar.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(-40, 5));
            tileLabel[i] = UiKit.Txt(tile.rectTransform, "Label", 19, kenney ? UiKit.DarkText : UiKit.TextDim, TextAnchor.UpperCenter, true);
            UiKit.Anchor(tileLabel[i].rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(220, 30));
            tileValue[i] = UiKit.Txt(tile.rectTransform, "Value", 48, kenney ? new Color(0.1f, 0.12f, 0.18f) : Color.white, TextAnchor.MiddleCenter, true);
            UiKit.Anchor(tileValue[i].rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(230, 70));
        }

        overForm = UiKit.Txt(box, "Form", 22, tc, TextAnchor.MiddleCenter, false);
        UiKit.Center(overForm.rectTransform, new Vector2(-275, -205), new Vector2(520, 36));

        // Trang bị đã dùng
        var divider = UiKit.Img(box, "Divider", UiArt.White, new Color(0.5f, 0.52f, 0.58f, 0.4f));
        UiKit.Center(divider.rectTransform, new Vector2(20, -10), new Vector2(2, 400));
        overLoadoutTitle = UiKit.Txt(box, "Loadout Title", 24, tc, TextAnchor.MiddleLeft, true);
        UiKit.Center(overLoadoutTitle.rectTransform, new Vector2(300, 165), new Vector2(480, 40));
        loadout = UiKit.NewRect(box, "Loadout");
        UiKit.Center(loadout, new Vector2(300, -40), new Vector2(480, 360));

        // Huy hiệu kỷ lục
        var rec = UiKit.Img(g, "Record", UiArt.Frame, new Color(1f, 0.9f, 0.6f));
        rec.type = Image.Type.Sliced;
        recordRt = rec.rectTransform;
        UiKit.Center(recordRt, new Vector2(470, 300), new Vector2(300, 64));
        overRecord = UiKit.Txt(recordRt, "Text", 26, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter, true);
        UiKit.Stretch(overRecord.rectTransform, 0);

        btnAgain = UiKit.Button(g, "Again", new Vector2(-180, -330), new Vector2(330, 78), new Color(1f, 0.84f, 0.5f), () => Run.WantRestart = true, 26);
        btnOverMenu = UiKit.Button(g, "Menu", new Vector2(180, -330), new Vector2(330, 78), Color.white, GoMenu, 26);

        gameOver.SetActive(false);
    }

    static readonly string[] FlavorVi =
    {
        "Hành tinh gỉ sét lại nuốt thêm một cỗ máy...",
        "Linh kiện của bạn sẽ được bầy quái mang về hang.",
        "Lần sau hãy tiến hoá sớm hơn!",
        "Căn cứ vẫn đang chờ phế liệu của bạn.",
    };
    static readonly string[] FlavorEn =
    {
        "The rust planet claims another machine...",
        "The swarm will drag your parts back to their nests.",
        "Next time, evolve sooner!",
        "The base is still waiting for your scrap.",
    };
    int flavorIndex;

    void OnEnd()
    {
        reward = Run.Reward;
        newRecord = Settings.RecordRun(Run.Clock, Run.Kills, reward);
        flavorIndex = Random.Range(0, FlavorVi.Length);
        settings.SetActive(false);
        Run.Paused = false;
        overT = 0f;
        gameOver.SetActive(true);
        FillOver();
        Sfx.Play(Snd.GameOver);
        World.Shake(0.5f);
    }

    void FillOver()
    {
        overHeadline.text = Loc.T("ROBOT ĐÃ GỤC NGÃ", "ROBOT DESTROYED");
        overFlavor.text = Loc.Current == Lang.VI ? FlavorVi[flavorIndex] : FlavorEn[flavorIndex];
        overTab.text = Loc.T("BÁO CÁO TRẬN ĐẤU", "MISSION REPORT");
        tileLabel[0].text = Loc.T("THỜI GIAN SỐNG", "TIME SURVIVED");
        tileLabel[1].text = Loc.T("CẤP ĐẠT ĐƯỢC", "LEVEL REACHED");
        tileLabel[2].text = Loc.T("QUÁI ĐÃ HẠ", "ENEMIES DOWN");
        tileLabel[3].text = Loc.T("PHẾ LIỆU", "SCRAP EARNED");
        var pl = Player.Instance;
        string tier = Upgrades.TierName(Upgrades.Tier);
        overForm.text = Loc.T("Hình dạng cuối: ", "Final form: ") + "<b>" + (pl != null ? pl.BaseName : "R-01") + (tier != "" ? " • " + tier : "") + "</b>";
        overLoadoutTitle.text = Loc.T("TRANG BỊ", "LOADOUT");
        overRecord.text = Loc.T("KỶ LỤC MỚI!", "NEW RECORD!");
        recordRt.gameObject.SetActive(newRecord);
        btnAgain.text = Loc.T("CHƠI LẠI  (R)", "PLAY AGAIN  (R)");
        btnOverMenu.text = Loc.T("MENU CHÍNH  (ESC)", "MAIN MENU  (ESC)");

        // danh sách trang bị
        UiKit.Clear(loadout);
        int i = 0;
        Color tc = overLight ? UiKit.DarkText : UiKit.TextDim;
        foreach (var id in Upgrades.Owned)
        {
            var d = Upgrades.Get(id);
            if (d == null) continue;
            bool evo = Upgrades.IsEvolved(id);
            int col = i % 2, row = i / 2;
            var item = UiKit.NewRect(loadout, id);
            UiKit.Anchor(item, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(col * 245f, -row * 66f), new Vector2(240, 60));
            bool kenney = skin != null && skin.uiSlot != null;
            var box = UiKit.Img(item, "Icon Box", UiKit.Sk(kenney ? skin.uiSlot : null, UiArt.Frame), evo ? new Color(0.5f, 0.32f, 0.7f) : new Color(0.32f, 0.36f, 0.44f));
            UiKit.Slice(box, kenney ? 2f : 1f);
            if (!kenney) box.type = Image.Type.Sliced;
            UiKit.Anchor(box.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(54, 54));
            var icon = UiKit.NewRect(box.rectTransform, "Icon");
            UiKit.Center(icon, Vector2.zero, new Vector2(36, 36));
            UiKit.DrawIcon(icon, d.icon, 36f, evo ? new Color(1f, 0.85f, 1f) : UiKit.Cream, UiKit.Ink);
            var name = UiKit.Txt(item, "Name", 18, tc, TextAnchor.MiddleLeft, true);
            UiKit.Anchor(name.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(64, 9), new Vector2(176, 28));
            name.text = evo && d.evoName != null ? d.evoName() : d.name();
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            var lv = UiKit.Txt(item, "Lv", 16, evo ? new Color(0.6f, 0.35f, 0.85f) : new Color(0.75f, 0.55f, 0.2f), TextAnchor.MiddleLeft, true);
            UiKit.Anchor(lv.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(64, -14), new Vector2(176, 24));
            lv.text = evo ? Loc.T("TIẾN HOÁ", "EVOLVED") : Loc.T("Cấp ", "Lv ") + Upgrades.Level(id) + (Upgrades.Level(id) >= d.maxLevel ? " (MAX)" : "");
            i++;
        }
    }

    void UpdateGameOver(float dt)
    {
        overT += dt;
        // tiêu đề bật vào
        float k = Mathf.Clamp01(overT / 0.35f);
        float s = Mathf.Lerp(1.6f, 1f, 1f - (1f - k) * (1f - k));
        overHeadRt.localScale = Vector3.one * s;
        overHeadline.color = new Color(1f, 0.38f, 0.35f, k);
        // số liệu chạy dần
        float c = Mathf.Clamp01((overT - 0.35f) / 1.2f);
        c = 1f - (1f - c) * (1f - c);
        tileValue[0].text = Settings.FormatTime(Run.Clock * c);
        tileValue[1].text = Mathf.RoundToInt(Run.Level * c).ToString();
        tileValue[2].text = Mathf.RoundToInt(Run.Kills * c).ToString();
        tileValue[3].text = "+" + Mathf.RoundToInt(reward * c);
        if (newRecord)
        {
            recordRt.localRotation = Quaternion.Euler(0f, 0f, -6f + Mathf.Sin(overT * 3f) * 3f);
            recordRt.localScale = Vector3.one * (1f + Mathf.Sin(overT * 6f) * 0.04f);
        }
        if (overT > 0.6f)
        {
            if (Inp.Restart() || Inp.Confirm()) Run.WantRestart = true;
        }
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
                cg.localPosition = new Vector3(Mathf.Lerp(-120f, 0f, e), cg.localPosition.y, 0f);
                var img = cg.GetComponent<Image>();
                var col = img.color; col.a = e; img.color = col;
            }
            titleRt.anchoredPosition = new Vector2(104, -150 + Mathf.Sin(menuT * 1.4f) * 6f);
            tipT += dt;
            if (tipT > 6f) { tipT = 0f; tipIndex = (tipIndex + 1) % TipsVi.Length; RelabelTip(); }
            if (!settings.activeSelf && !howTo.activeSelf && Inp.Confirm()) StartGame();
        }

        if (gameOver.activeSelf) UpdateGameOver(dt);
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
        btnSettings.text = Loc.T("CÀI ĐẶT", "SETTINGS");
        btnHowTo.text = Loc.T("HƯỚNG DẪN", "HOW TO PLAY");
        btnQuit.text = Loc.T("THOÁT", "QUIT");
        records.text =
            Loc.T("Kỷ lục sống sót", "Best time") + ":  <b><color=#FFFFFF>" + Settings.FormatTime(Settings.BestTime) + "</color></b>     " +
            Loc.T("Hạ nhiều nhất", "Most kills") + ":  <b><color=#FFFFFF>" + Settings.BestKills + "</color></b>\n" +
            Loc.T("Kho phế liệu căn cứ", "Base scrap bank") + ":  <b><color=#F7D774>" + Settings.ScrapBank + "</color></b>     " +
            Loc.T("Số trận", "Runs") + ":  <b><color=#FFFFFF>" + Settings.Runs + "</color></b>";
        version.text = Loc.T("Rustfall v0.4  •  Hình ảnh & âm thanh: Kenney (CC0)", "Rustfall v0.4  •  Art & audio: Kenney (CC0)");
        RelabelTip();

        // hướng dẫn
        howTitle.text = Loc.T("HƯỚNG DẪN", "HOW TO PLAY");
        howBody.text = Loc.T(
            "<b>Di chuyển:</b>  W A S D / phím mũi tên, hoặc giữ chuột về hướng muốn đi.\n" +
            "<b>Tấn công:</b>  robot <b>tự động</b> bắn - bạn chỉ cần né và chọn đường.\n" +
            "<b>Lên cấp:</b>  nhặt <color=#2A8FD0>năng lượng</color> từ quái → chọn 1 trong 3 thẻ (phím 1/2/3). Lên cấp hồi đầy máu.\n" +
            "<b>Giới hạn:</b>  4 vũ khí + 4 nâng cấp phụ, mỗi món tối đa cấp 5.\n" +
            "<b>Tiến hoá:</b>  vũ khí cấp 5 + đúng nâng cấp phụ → thẻ <color=#8A4FD0>TIẾN HOÁ</color> tím.\n" +
            "<b>Bản đồ:</b>  ao độc làm chậm và mất máu, hang quái đỏ ở mép map, quái tinh anh mỗi 2 phút.\n" +
            "<b>Hỗ trợ:</b>  <color=#2E9E4F>Trạm sửa chữa</color> (đứng vào để hồi máu) • <color=#A86A00>Thùng tiếp tế</color>: Sửa chữa, Khiên, Quá tải, Bom EMP, Nam châm, Năng lượng.\n" +
            "<b>Phím tắt:</b>  ESC tạm dừng / cài đặt  •  R chơi lại khi thua.",
            "<b>Move:</b>  W A S D / arrow keys, or hold the mouse toward where you want to go.\n" +
            "<b>Attack:</b>  the robot fires <b>automatically</b> - just dodge and position.\n" +
            "<b>Level up:</b>  collect <color=#2A8FD0>energy</color> from enemies → pick 1 of 3 cards (keys 1/2/3). Level ups fully heal.\n" +
            "<b>Limits:</b>  4 weapons + 4 upgrades, each up to level 5.\n" +
            "<b>Evolution:</b>  Lv 5 weapon + its matching upgrade → a purple <color=#8A4FD0>EVOLUTION</color> card.\n" +
            "<b>Map:</b>  toxic pools slow and hurt, red nests sit at the edges, elites spawn every 2 minutes.\n" +
            "<b>Support:</b>  <color=#2E9E4F>Repair Stations</color> (stand on them to heal) • <color=#A86A00>Supply crates</color>: Repair, Shield, Overdrive, EMP, Magnet, Energy.\n" +
            "<b>Keys:</b>  ESC pause / settings  •  R restart after defeat.");
        if (!settingsLight) howBody.text = howBody.text.Replace("#2A8FD0", "#6FD6FF").Replace("#8A4FD0", "#C79BFF").Replace("#2E9E4F", "#6BE38A").Replace("#A86A00", "#F7D774");
        howBack.text = Loc.T("ĐÃ HIỂU", "GOT IT");

        // cài đặt
        setTitle.text = settingsFromMenu ? Loc.T("CÀI ĐẶT", "SETTINGS") : Loc.T("TẠM DỪNG", "PAUSED");
        lblLang.text = Loc.T("Ngôn ngữ", "Language");
        lblMaster.text = Loc.T("Âm lượng tổng", "Master volume");
        lblSfx.text = Loc.T("Hiệu ứng", "Sound effects");
        lblMusic.text = Loc.T("Nhạc nền", "Ambience");
        lblDmg.text = Loc.T("Số sát thương", "Damage numbers");
        lblShake.text = Loc.T("Rung màn hình", "Screen shake");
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
