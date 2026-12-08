using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  UiArt - khung thẻ (nền tối dần, viền vàng, bo góc) vẽ bằng code, cắt 9 mảnh
// =====================================================================
public static class UiArt
{
    static Sprite white, frame, frameThin, panel, vignette, goldButton, pill, pillEdge, scanlines, stripes;

    // Nút vàng bóng (nút chính)
    public static Sprite GoldButton
    {
        get
        {
            if (goldButton == null)
                goldButton = Make(64, 10, 2, new Color(1f, 0.86f, 0.52f), new Color(0.76f, 0.54f, 0.24f), new Color(1f, 0.95f, 0.75f), 16);
            return goldButton;
        }
    }

    // Viên thuốc (rãnh công tắc)
    public static Sprite Pill { get { if (pill == null) pill = Make(40, 19.5f, 0, Color.white, Color.white, Color.white, 19); return pill; } }
    public static Sprite PillEdge
    {
        get
        {
            if (pillEdge == null) pillEdge = Make(40, 19.5f, 1.5f, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Color.white, 19);
            return pillEdge;
        }
    }

    // Vạch quét ngang kiểu màn hình CRT (lặp lại)
    public static Sprite Scanlines
    {
        get
        {
            if (scanlines == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Point;
                var px = new Color32[16];
                for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(1, 1, 1, y < 2 ? 1f : 0f);
                tex.SetPixels32(px); tex.Apply();
                scanlines = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                scanlines.hideFlags = HideFlags.HideAndDontSave;
            }
            return scanlines;
        }
    }

    // Sọc cảnh báo vàng đen chéo (lặp lại)
    public static Sprite Stripes
    {
        get
        {
            if (stripes == null)
            {
                const int N = 32;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.wrapMode = TextureWrapMode.Repeat;
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                        px[y * N + x] = ((x + y) % N) < N / 2 ? new Color(0.95f, 0.72f, 0.15f) : new Color(0.08f, 0.08f, 0.1f);
                tex.SetPixels32(px); tex.Apply();
                stripes = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                stripes.hideFlags = HideFlags.HideAndDontSave;
            }
            return stripes;
        }
    }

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

    // Viền tối 4 góc màn hình (menu, màn thua)
    public static Sprite Vignette
    {
        get
        {
            if (vignette == null)
            {
                const int N = 128;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.wrapMode = TextureWrapMode.Clamp;
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N - 0.5f, dy = (y + 0.5f) / N - 0.5f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / 0.7071f;
                        float a = Mathf.Clamp01((d - 0.45f) / 0.55f);
                        px[y * N + x] = new Color(1f, 1f, 1f, a * a);
                    }
                tex.SetPixels32(px);
                tex.Apply();
                vignette = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
                vignette.hideFlags = HideFlags.HideAndDontSave;
            }
            return vignette;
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
