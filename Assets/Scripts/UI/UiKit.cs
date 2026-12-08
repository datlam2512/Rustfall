using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

// =====================================================================
//  UIKIT.CS - bộ công cụ dựng giao diện bằng code, dùng chung cho HUD,
//  thẻ nâng cấp, menu chính, cài đặt, màn thua.
//  - Font: tiếng Việt dùng font hệ thống có dấu, tiếng Anh dùng Kenney Future.
//  - Ảnh: lấy từ RustfallSkin (Kenney UI), thiếu thì vẽ bằng code (UiArt).
// =====================================================================
public static class UiKit
{
    public static readonly Color Gold = new Color(0.86f, 0.70f, 0.40f);
    public static readonly Color Cream = new Color(0.95f, 0.88f, 0.72f);
    public static readonly Color Ink = new Color(0.07f, 0.09f, 0.12f);
    public static readonly Color TextDim = new Color(0.80f, 0.83f, 0.88f);
    public static readonly Color DarkText = new Color(0.16f, 0.18f, 0.24f);
    public static readonly Color Purple = new Color(0.78f, 0.55f, 1f);

    static Font fontVi;
    static readonly List<Text> texts = new List<Text>();

    public static RustfallSkin Skin
    {
        get
        {
            var w = World.Instance != null ? World.Instance : Object.FindAnyObjectByType<World>();
            return w != null ? w.skin : null;
        }
    }

    public static Font FontVi
    {
        get
        {
            if (fontVi == null)
            {
                fontVi = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Helvetica", "Roboto" }, 32);
                if (fontVi == null) fontVi = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return fontVi;
        }
    }

    public static Font FontEn { get { var s = Skin; return s != null && s.uiFontLatin != null ? s.uiFontLatin : FontVi; } }
    public static Font Current { get { return Loc.Current == Lang.VI ? FontVi : FontEn; } }

    // Đổi font mọi chữ khi đổi ngôn ngữ
    public static void RefreshFonts()
    {
        texts.RemoveAll(t => t == null);
        var f = Current;
        foreach (var t in texts) t.font = f;
    }

    public static void EnsureEventSystem()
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

    public static RectTransform MakeCanvas(GameObject go, int order)
    {
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return go.GetComponent<RectTransform>();
    }

    // ---------------- Khối cơ bản ----------------
    public static RectTransform NewRect(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static Image Img(Transform parent, string name, Sprite sprite, Color color)
    {
        var rt = NewRect(parent, name);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        return img;
    }

    // latinOnly = luôn dùng font tiếng Anh (vd. chữ "RUSTFALL")
    public static Text Txt(Transform parent, string name, int size, Color color, TextAnchor anchor, bool bold, bool latinOnly = false)
    {
        var rt = NewRect(parent, name);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = latinOnly ? FontEn : Current;
        if (!latinOnly) texts.Add(t);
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

    public static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    public static void Center(RectTransform rt, Vector2 pos, Vector2 size)
    {
        Anchor(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
    }

    public static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static Sprite Sk(Sprite s, Sprite fallback) { return s != null ? s : fallback; }

    // Ảnh có viền 9 mảnh -> kéo giãn không méo; ppuMul lớn = viền mỏng hơn
    public static void Slice(Image img, float ppuMul)
    {
        if (img.sprite != null && img.sprite.border != Vector4.zero)
        {
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMul;
        }
    }

    // Thanh đầy dần theo chiều ngang (giữ nguyên đầu bo tròn)
    public static void FillRect(RectTransform rt, float amount, float inset)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        rt.gameObject.SetActive(amount > 0.015f);
    }

    // ---------------- Nút bấm ----------------
    // Nút Kenney sáng (chữ tối). accent = màu nhuộm nút (vàng cho nút chính).
    public static Text Button(Transform parent, string name, Vector2 pos, Vector2 size, Color accent, System.Action onClick, int fontSize = 24)
    {
        var skin = Skin;
        bool kenney = skin != null && skin.uiButton != null;
        var img = Img(parent, name, Sk(kenney ? skin.uiButton : null, UiArt.Panel), kenney ? accent : accent * 0.35f + new Color(0.05f, 0.06f, 0.08f, 0.65f));
        Slice(img, kenney ? 1.3f : 1f);
        if (!kenney) img.type = Image.Type.Sliced;
        Center(img.rectTransform, pos, size);
        var b = img.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { Sfx.Play(Snd.Click); onClick(); });
        var hover = img.gameObject.AddComponent<UiHover>();
        hover.img = img;
        hover.normal = img.color;
        hover.hover = Color.Lerp(img.color, Color.white, 0.35f);
        var t = Txt(img.rectTransform, "Text", fontSize, kenney ? DarkText : Color.white, TextAnchor.MiddleCenter, true);
        Stretch(t.rectTransform, 0);
        if (kenney) t.rectTransform.offsetMin = new Vector2(0, 5);   // nút Kenney có gờ dưới
        return t;
    }

    // Thanh trượt 0..1
    public static Slider Slider(Transform parent, Vector2 pos, float width, float value, System.Action<float> onChange)
    {
        var skin = Skin;
        var root = NewRect(parent, "Slider");
        Center(root, pos, new Vector2(width, 26));
        var bg = Img(root, "Back", Sk(skin != null ? skin.uiBarBack : null, UiArt.Panel), skin != null && skin.uiBarBack != null ? Color.white : new Color(0.1f, 0.12f, 0.16f));
        Slice(bg, 1f);
        if (bg.type != Image.Type.Sliced) bg.type = Image.Type.Sliced;
        Stretch(bg.rectTransform, 0);
        var area = NewRect(root, "Fill Area");
        Stretch(area, 3);
        var fill = Img(area, "Fill", Sk(skin != null ? skin.uiXpFill : null, UiArt.White), skin != null && skin.uiXpFill != null ? Color.white : new Color(0.35f, 0.85f, 1f));
        Slice(fill, 1f);
        fill.rectTransform.sizeDelta = Vector2.zero;
        var handleArea = NewRect(root, "Handle Area");
        Stretch(handleArea, 0);
        handleArea.offsetMin = new Vector2(12, 0); handleArea.offsetMax = new Vector2(-12, 0);
        var handle = Img(handleArea, "Handle", Art.Circle, new Color(0.18f, 0.42f, 0.72f));
        handle.rectTransform.sizeDelta = new Vector2(34, 10);
        var ring = Img(handle.rectTransform, "Ring", Art.Ring, Color.white);
        Stretch(ring.rectTransform, 0);
        ring.raycastTarget = false;
        var s = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = 0f; s.maxValue = 1f;
        s.value = value;
        s.onValueChanged.AddListener(v => onChange(v));
        return s;
    }

    // Bảng Kenney có tab màu ở góc (hoặc khung tối nếu không có skin). Trả về true nếu là bảng sáng.
    public static bool Panel(Transform parent, string name, Vector2 size, bool alt, out RectTransform box, out Text tabTitle)
    {
        var skin = Skin;
        Sprite s = skin == null ? null : (alt ? skin.uiPanelHeaderAlt : skin.uiPanelHeader);
        bool light = s != null;
        var img = Img(parent, name, Sk(s, UiArt.Frame), Color.white);
        if (light) Slice(img, 0.5f); else img.type = Image.Type.Sliced;
        Center(img.rectTransform, Vector2.zero, size);
        box = img.rectTransform;
        float band = light ? skin.uiPanelHeaderBand * 2f : 56f;
        tabTitle = Txt(box, "Tab", light ? 24 : 30, light ? Color.white : Gold, light ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, true);
        if (light) Anchor(tabTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -4), new Vector2(330, band));
        else Anchor(tabTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(size.x - 40, band));
        return light;
    }

    // Vẽ icon từ các mảnh hình cơ bản
    public static void DrawIcon(RectTransform box, IconPart[] parts, float size, Color color, Color cutColor)
    {
        if (parts == null) return;
        float k = size / 100f;
        foreach (var p in parts)
        {
            Color c = p.cut ? cutColor : color;
            c.a *= p.alpha;
            var img = Img(box, "Part", IconPart.SpriteOf(p.shape), c);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            Center(rt, p.pos * k, p.size * k);
            rt.localRotation = Quaternion.Euler(0f, 0f, p.rot);
        }
    }

    public static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject); }

    // =====================================================================
    //  KIỂU "TỐI VIỀN VÀNG" - cùng phong cách với thẻ nâng cấp
    // =====================================================================

    // Khung tối viền vàng + viền mảnh bên trong + viên đá trên đỉnh
    public static RectTransform DarkPanel(Transform parent, string name, Vector2 pos, Vector2 size, bool gem = true)
    {
        var shadow = Img(parent, name + " Shadow", Art.Glow, new Color(0f, 0f, 0f, 0.6f));
        Center(shadow.rectTransform, pos + new Vector2(0, -14), size * 1.25f);
        shadow.raycastTarget = false;
        var img = Img(parent, name, UiArt.Frame, Color.white);
        img.type = Image.Type.Sliced;
        Center(img.rectTransform, pos, size);
        var inner = Img(img.rectTransform, "Inner", UiArt.FrameThin, new Color(Gold.r, Gold.g, Gold.b, 0.35f));
        inner.type = Image.Type.Sliced;
        Stretch(inner.rectTransform, 12);
        inner.raycastTarget = false;
        if (gem)
        {
            var g = Img(img.rectTransform, "Gem", Art.Diamond, Gold);
            Anchor(g.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(28, 28));
            g.raycastTarget = false;
        }
        return img.rectTransform;
    }

    // Tiêu đề vàng có 2 vạch trang trí hai bên
    public static Text Title(Transform parent, Vector2 pos, int size, float lineGap)
    {
        var t = Txt(parent, "Title", size, Gold, TextAnchor.MiddleCenter, true);
        Center(t.rectTransform, pos, new Vector2(700, size + 20));
        var sh = t.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.8f);
        sh.effectDistance = new Vector2(2, -3);
        for (int s = -1; s <= 1; s += 2)
        {
            var line = Img(parent, "Line", UiArt.White, new Color(Gold.r, Gold.g, Gold.b, 0.55f));
            Center(line.rectTransform, pos + new Vector2(s * (lineGap + 80), 0), new Vector2(160, 2));
            line.raycastTarget = false;
            var d = Img(parent, "Dot", Art.Diamond, Gold);
            Center(d.rectTransform, pos + new Vector2(s * lineGap, 0), new Vector2(12, 12));
            d.raycastTarget = false;
        }
        return t;
    }

    // Nhãn mục nhỏ (VD: ÂM THANH) + vạch kéo dài sang phải
    public static Text Section(Transform parent, Vector2 pos, float width)
    {
        var t = Txt(parent, "Section", 17, new Color(Gold.r, Gold.g, Gold.b, 0.9f), TextAnchor.MiddleLeft, true);
        Anchor(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), pos, new Vector2(260, 30));
        var line = Img(parent, "Rule", UiArt.White, new Color(Gold.r, Gold.g, Gold.b, 0.22f));
        Anchor(line.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), pos + new Vector2(200, 0), new Vector2(width - 200, 2));
        line.raycastTarget = false;
        return t;
    }

    // Nút tối viền vàng (primary = nút vàng bóng, chữ tối)
    public static Text DarkButton(Transform parent, string name, Vector2 pos, Vector2 size, bool primary, System.Action onClick, int fontSize = 22)
    {
        var holder = NewRect(parent, name);
        Center(holder, pos, size);
        var glow = Img(holder, "Glow", Art.Glow, new Color(1f, 0.78f, 0.35f, 0f));
        Center(glow.rectTransform, Vector2.zero, size * 1.6f);
        glow.raycastTarget = false;
        var img = Img(holder, "Face", primary ? UiArt.GoldButton : UiArt.Frame, Color.white);
        img.type = Image.Type.Sliced;
        Stretch(img.rectTransform, 0);
        var b = img.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { Sfx.Play(Snd.Click); onClick(); });
        var hover = holder.gameObject.AddComponent<UiHover>();
        hover.img = img;
        hover.normal = Color.white;
        hover.hover = primary ? new Color(1f, 1f, 0.92f) : new Color(1f, 0.95f, 0.85f);
        hover.glow = glow;
        img.gameObject.AddComponent<UiHoverRelay>().target = hover;
        var t = Txt(img.rectTransform, "Text", fontSize, primary ? Ink : Cream, TextAnchor.MiddleCenter, true);
        Stretch(t.rectTransform, 0);
        return t;
    }

    // Thanh trượt tối: rãnh đen, phần đầy màu vàng, núm hình thoi
    public static Slider DarkSlider(Transform parent, Vector2 pos, float width, float value, System.Action<float> onChange)
    {
        var root = NewRect(parent, "Slider");
        Center(root, pos, new Vector2(width, 30));
        var track = Img(root, "Track", UiArt.Panel, new Color(0.03f, 0.05f, 0.07f, 1f));
        track.type = Image.Type.Sliced;
        Anchor(track.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 12));
        var edge = Img(track.rectTransform, "Edge", UiArt.FrameThin, new Color(Gold.r, Gold.g, Gold.b, 0.35f));
        edge.type = Image.Type.Sliced;
        Stretch(edge.rectTransform, -1);
        var area = NewRect(root, "Fill Area");
        Anchor(area, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4, 8));
        var fill = Img(area, "Fill", UiArt.GoldButton, Color.white);
        fill.type = Image.Type.Sliced;
        fill.pixelsPerUnitMultiplier = 3f;
        fill.rectTransform.sizeDelta = Vector2.zero;
        var handleArea = NewRect(root, "Handle Area");
        Stretch(handleArea, 0);
        handleArea.offsetMin = new Vector2(10, 0); handleArea.offsetMax = new Vector2(-10, 0);
        var handle = Img(handleArea, "Handle", Art.Diamond, new Color(1f, 0.9f, 0.6f));
        handle.rectTransform.sizeDelta = new Vector2(26, 0);
        var hg = Img(handle.rectTransform, "Glow", Art.Glow, new Color(1f, 0.8f, 0.4f, 0.45f));
        Center(hg.rectTransform, Vector2.zero, new Vector2(56, 56));
        hg.raycastTarget = false;
        hg.transform.SetAsFirstSibling();
        var s = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.transition = Selectable.Transition.None;
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = 0f; s.maxValue = 1f;
        s.value = value;
        s.onValueChanged.AddListener(v => onChange(v));
        return s;
    }

    // Công tắc gạt BẬT/TẮT
    public static UiSwitch Switch(Transform parent, Vector2 pos, bool value, System.Action<bool> onChange)
    {
        var root = NewRect(parent, "Switch");
        Center(root, pos, new Vector2(84, 38));
        var track = Img(root, "Track", UiArt.Pill, new Color(0.05f, 0.07f, 0.1f));
        track.type = Image.Type.Sliced;
        Stretch(track.rectTransform, 0);
        var edge = Img(root, "Edge", UiArt.PillEdge, new Color(Gold.r, Gold.g, Gold.b, 0.6f));
        edge.type = Image.Type.Sliced;
        Stretch(edge.rectTransform, 0);
        edge.raycastTarget = false;
        var knob = Img(root, "Knob", Art.Circle, Cream);
        Center(knob.rectTransform, Vector2.zero, new Vector2(28, 28));
        knob.raycastTarget = false;
        var sw = root.gameObject.AddComponent<UiSwitch>();
        sw.track = track; sw.knob = knob; sw.changed = onChange;
        sw.Set(value, true);
        var b = track.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { Sfx.Play(Snd.Click); sw.Set(!sw.on, false); if (sw.changed != null) sw.changed(sw.on); });
        return sw;
    }
}
