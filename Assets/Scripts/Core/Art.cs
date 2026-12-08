using System.Collections.Generic;
using UnityEngine;

// ---- Art: tự vẽ hình đơn giản bằng code (chưa cần file ảnh nào) ----
public static class Art
{
    static Sprite square, circle, diamond, triangle, ring, glow, thinRing;

    public static Sprite Square { get { if (square == null) square = Shape(0); return square; } }
    public static Sprite Circle { get { if (circle == null) circle = Shape(1); return circle; } }
    public static Sprite Diamond { get { if (diamond == null) diamond = Shape(2); return diamond; } }
    public static Sprite Triangle { get { if (triangle == null) triangle = Shape(3); return triangle; } }
    public static Sprite Ring { get { if (ring == null) ring = Shape(4); return ring; } }
    public static Sprite Glow { get { if (glow == null) glow = Shape(5); return glow; } }          // quầng sáng mờ dần ra mép
    public static Sprite ThinRing { get { if (thinRing == null) thinRing = Shape(6); return thinRing; } }  // vòng tròn mảnh

    // Vật thể sinh ra lúc Edit: hiện trong Scene nhưng KHÔNG lưu vào file scene
    // (mỗi lần mở scene sẽ tự vẽ lại từ seed -> file scene luôn gọn nhẹ).
    public static void MarkGenerated(Object o)
    {
        if (!Application.isPlaying) o.hideFlags = HideFlags.DontSave;
    }

    static Sprite Shape(int kind)
    {
        const int N = 64;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[N * N];
        float r = N / 2f;
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a;
                if (kind == 0) a = 1f;
                else if (kind == 1) a = Mathf.Clamp01(r - d);
                else if (kind == 2) a = Mathf.Clamp01((r - (Mathf.Abs(dx) + Mathf.Abs(dy))) * 0.7f);
                else if (kind == 3) a = Mathf.Clamp01((r - dy) * 0.5f - Mathf.Abs(dx));
                else if (kind == 4) a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - r * 0.72f);
                else if (kind == 5) { float t = Mathf.Clamp01(1f - d / r); a = t * t; }
                else a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - (r - 1.5f));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        s.hideFlags = HideFlags.HideAndDontSave;
        return s;
    }

    // Tạo một vật thể có hình + màu + kích thước (đơn vị: "ô" của bản đồ)
    public static SpriteRenderer Make(string name, Sprite sprite, Color color, float size, int order, Transform parent = null)
    {
        var go = Boot.New(name, parent);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        go.transform.localScale = new Vector3(size, size, 1f);
        return sr;
    }

    // Giống Make nhưng có vị trí, kích thước 2 chiều và góc xoay
    public static SpriteRenderer Put(Transform parent, string name, Sprite sprite, Color color,
                                     Vector2 localPos, Vector2 scale, int order, float angle = 0f)
    {
        var sr = Make(name, sprite, color, 1f, order, parent);
        sr.transform.localPosition = localPos;
        sr.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        return sr;
    }

    // Co giãn ảnh sao cho cạnh dài nhất = size (đơn vị ô), dù ảnh gốc to hay nhỏ
    public static void Fit(SpriteRenderer sr, float size)
    {
        if (sr == null || sr.sprite == null) return;
        // Đo theo phần ảnh thật (bỏ viền trong suốt) nhờ lưới đỉnh "Tight" của sprite
        Vector2[] v = sr.sprite.vertices;
        Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = -lo;
        for (int i = 0; i < v.Length; i++) { lo = Vector2.Min(lo, v[i]); hi = Vector2.Max(hi, v[i]); }
        Vector2 b = v.Length > 0 ? hi - lo : (Vector2)sr.sprite.bounds.size;
        float m = Mathf.Max(b.x, b.y);
        if (m <= 0f) return;
        float k = size / m;
        sr.transform.localScale = new Vector3(k, k, 1f);
    }

    // Huỷ an toàn cả lúc Edit lẫn lúc Play
    public static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o);
        else Object.DestroyImmediate(o);
    }
}
