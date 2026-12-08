using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  FX - hiệu ứng ngắn: vòng nổ, vụ nổ, tia sét, số sát thương
// =====================================================================
public class Fx : MonoBehaviour
{
    class Item
    {
        public SpriteRenderer sr; public TextMesh text;
        public float life, max; public Vector3 s0, s1; public Color c; public Vector2 vel; public float drag;
    }

    static Fx I;
    readonly List<Item> live = new List<Item>();
    readonly Stack<Item> pool = new Stack<Item>();
    readonly Stack<Item> textPool = new Stack<Item>();
    Transform container;
    Font font;

    // UI nghe sự kiện này để chớp màn hình (tiến hoá, pháo kích...)
    public static event System.Action<Color, float> Flash;
    public static void ScreenFlash(Color c, float strength) { if (Flash != null) Flash(c, strength); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg() { Boot.Register(22, () => Boot.New("Fx").AddComponent<Fx>()); }

    void Awake()
    {
        I = this;
        container = Boot.New("Effects").transform;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
    void OnDestroy() { if (I == this) I = null; }

    Item Get(Sprite s, int order)
    {
        Item it = pool.Count > 0 ? pool.Pop() : new Item { sr = Art.Make("Fx", Art.Ring, Color.white, 1f, 30, container) };
        it.sr.sprite = s;
        it.sr.sortingOrder = order;
        it.sr.transform.rotation = Quaternion.identity;
        it.sr.gameObject.SetActive(true);
        it.vel = Vector2.zero;
        it.drag = 0f;
        live.Add(it);
        return it;
    }

    // Vòng tròn loé ra (quái chết, nhặt pin...)
    public static void Burst(Vector2 p, Color c, float size)
    {
        if (I == null) return;
        var it = I.Get(Art.Ring, 30);
        it.sr.transform.position = p;
        it.s0 = Vector3.one * size * 0.3f; it.s1 = Vector3.one * size;
        it.c = c; it.life = it.max = 0.28f;
    }

    // Tia lửa văng ra (trúng đòn, quái chết)
    public static void Sparks(Vector2 p, Color c, int n)
    {
        if (I == null) return;
        for (int i = 0; i < n; i++)
        {
            var it = I.Get(Art.Square, 34);
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            it.sr.transform.position = p;
            it.sr.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            it.vel = dir * Random.Range(3f, 7.5f);
            it.drag = 7f;
            it.s0 = new Vector3(0.22f, 0.07f, 1f); it.s1 = new Vector3(0.05f, 0.03f, 1f);
            it.c = Color.Lerp(c, Color.white, 0.4f);
            it.life = it.max = Random.Range(0.18f, 0.35f);
        }
    }

    // Vòng sóng lan ra (sóng xung kích)
    public static void Ring(Vector2 p, float r0, float r1, Color c, float life)
    {
        if (I == null) return;
        var it = I.Get(Art.Ring, 29);
        it.sr.transform.position = p;
        it.s0 = Vector3.one * r0 * 2f; it.s1 = Vector3.one * r1 * 2f;
        it.c = c; it.life = it.max = life;
        var g = I.Get(Art.Glow, 28);
        g.sr.transform.position = p;
        g.s0 = Vector3.one * r0 * 2.2f; g.s1 = Vector3.one * r1 * 2.4f;
        g.c = new Color(c.r, c.g, c.b, c.a * 0.35f); g.life = g.max = life;
    }

    // Cột sáng từ trên trời giáng xuống (pháo kích quỹ đạo)
    public static void Column(Vector2 p, float width, Color c, float life)
    {
        if (I == null) return;
        Vector2 mid = p + new Vector2(0f, 7f);
        var glow = I.Get(Art.Glow, 35);
        glow.sr.transform.position = mid;
        glow.s0 = new Vector3(width * 3.2f, 16f, 1f); glow.s1 = new Vector3(width * 1.2f, 16f, 1f);
        glow.c = new Color(c.r, c.g, c.b, 0.8f); glow.life = glow.max = life;
        var core = I.Get(Art.Square, 36);
        core.sr.transform.position = mid;
        core.s0 = new Vector3(width, 14f, 1f); core.s1 = new Vector3(width * 0.1f, 14f, 1f);
        core.c = Color.Lerp(c, Color.white, 0.7f); core.life = core.max = life;
    }

    // Vụ nổ (tên lửa)
    public static void Boom(Vector2 p, float radius)
    {
        if (I == null) return;
        var a = I.Get(Art.Glow, 31);
        a.sr.transform.position = p;
        a.s0 = Vector3.one * radius * 1.2f; a.s1 = Vector3.one * radius * 2.6f;
        a.c = new Color(1f, 0.6f, 0.2f, 0.9f); a.life = a.max = 0.3f;
        var b = I.Get(Art.Ring, 32);
        b.sr.transform.position = p;
        b.s0 = Vector3.one * radius * 0.5f; b.s1 = Vector3.one * radius * 2.1f;
        b.c = new Color(1f, 0.85f, 0.5f); b.life = b.max = 0.25f;
    }

    // Một đoạn tia sét giữa 2 điểm (gấp khúc nhẹ)
    public static void Bolt(Vector2 a, Vector2 b, Color c)
    {
        if (I == null) return;
        Vector2 mid = (a + b) * 0.5f + Random.insideUnitCircle * 0.35f;
        Segment(a, mid, c);
        Segment(mid, b, c);
    }

    static void Segment(Vector2 a, Vector2 b, Color c)
    {
        var it = I.Get(Art.Square, 33);
        Vector2 d = b - a;
        it.sr.transform.position = (a + b) * 0.5f;
        it.sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        it.s0 = new Vector3(d.magnitude, 0.14f, 1f); it.s1 = new Vector3(d.magnitude, 0.02f, 1f);
        it.c = c; it.life = it.max = 0.16f;
    }

    // Chữ thông báo bay lên trên đầu (nhặt thùng tiếp tế...)
    public static void Label(Vector2 p, string text, Color c, float size = 1f)
    {
        if (I == null) return;
        Item it = I.textPool.Count > 0 ? I.textPool.Pop() : I.NewText();
        it.text.gameObject.SetActive(true);
        it.text.text = text;
        it.text.transform.position = p;
        it.vel = new Vector2(0f, 1.1f);
        it.s0 = it.s1 = Vector3.one * 0.075f * size;
        it.c = c;
        it.life = it.max = 1.4f;
        I.live.Add(it);
    }

    // Số sát thương bay lên
    public static void Number(Vector2 p, float dmg, bool crit = false)
    {
        if (I == null || !Settings.DamageNumbers) return;
        Item it = I.textPool.Count > 0 ? I.textPool.Pop() : I.NewText();
        it.text.gameObject.SetActive(true);
        it.text.text = Mathf.RoundToInt(dmg).ToString();
        it.text.transform.position = p + Random.insideUnitCircle * 0.2f;
        it.vel = new Vector2(0f, 1.6f);
        it.s0 = it.s1 = Vector3.one * 0.06f;
        it.c = crit ? new Color(1f, 0.35f, 0.3f) : dmg >= 30f ? new Color(1f, 0.75f, 0.3f) : Color.white;
        if (crit) { it.text.text += "!"; it.s0 = it.s1 = Vector3.one * 0.085f; }
        it.life = it.max = 0.5f;
        I.live.Add(it);
    }

    Item NewText()
    {
        var go = Boot.New("Dmg", container);
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontSize = 48;
        tm.characterSize = 1f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = 40;
        return new Item { text = tm };
    }

    void Update()
    {
        float dt = (Run.Frozen || Run.Paused) ? 0f : Time.deltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var it = live[i];
            it.life -= dt;
            float k = 1f - Mathf.Clamp01(it.life / it.max);
            if (it.text != null)
            {
                it.text.transform.position += (Vector3)(it.vel * dt);
                it.text.transform.localScale = it.s0 * (1f + 0.3f * Mathf.Sin(k * Mathf.PI));
                Color c = it.c; c.a = 1f - k * k;
                it.text.color = c;
                if (it.life <= 0f) { it.text.gameObject.SetActive(false); textPool.Push(it); live.RemoveAt(i); }
                continue;
            }
            if (it.vel != Vector2.zero)
            {
                it.sr.transform.position += (Vector3)(it.vel * dt);
                it.vel *= Mathf.Exp(-it.drag * dt);
            }
            it.sr.transform.localScale = Vector3.Lerp(it.s0, it.s1, 1f - (1f - k) * (1f - k));
            Color sc = it.c; sc.a *= 1f - k;
            it.sr.color = sc;
            if (it.life <= 0f) { it.sr.gameObject.SetActive(false); pool.Push(it); live.RemoveAt(i); }
        }
    }
}
