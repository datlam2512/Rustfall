using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  LOOT - năng lượng, phế liệu, pin, nam châm
// =====================================================================
public class Loot : MonoBehaviour
{
    public const int Energy = 0, Scrap = 1, Heal = 2, Magnet = 3, Chest = 4;
    public static float MagnetMul = 1f;    // vũ khí tiến hoá có thể tăng tầm hút

    class Item { public Transform t; public SpriteRenderer sr; public Vector2 pos; public int kind; public float value, speed; public bool flying; }

    static Loot I;
    readonly List<Item> items = new List<Item>();
    readonly Stack<Item>[] pool = { new Stack<Item>(), new Stack<Item>(), new Stack<Item>(), new Stack<Item>(), new Stack<Item>() };
    Transform container;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Reg() { Boot.Register(21, () => Boot.New("Loot").AddComponent<Loot>()); }

    void Awake() { I = this; MagnetMul = 1f; container = Boot.New("Pickups").transform; }
    void OnDestroy() { if (I == this) I = null; }

    // Hút toàn bộ vật phẩm trên bản đồ về robot (nam châm)
    public static void CollectAll()
    {
        if (I == null) return;
        foreach (var it in I.items) it.flying = true;
    }

    public static void Drop(Vector2 pos, int kind, float value)
    {
        if (I == null) return;
        // quá nhiều viên năng lượng -> dồn vào viên gần đó cho đỡ nặng máy
        if (kind == Energy && I.items.Count > 350)
        {
            foreach (var it in I.items)
                if (it.kind == Energy && !it.flying && (it.pos - pos).sqrMagnitude < 9f) { it.value += value; return; }
        }
        var item = I.pool[kind].Count > 0 ? I.pool[kind].Pop() : I.Build(kind);
        item.pos = pos + Random.insideUnitCircle * 0.25f;
        item.value = value;
        item.flying = false;
        item.speed = 0f;
        item.t.position = item.pos;
        if (kind == Energy)
        {
            // viên to = màu khác
            Color c = value >= 20 ? new Color(1f, 0.8f, 0.3f) : value >= 4 ? new Color(0.45f, 1f, 0.55f) : new Color(0.4f, 0.9f, 1f);
            item.sr.color = c;
            item.t.localScale = Vector3.one * (value >= 20 ? 1.6f : value >= 4 ? 1.25f : 1f);
        }
        item.t.gameObject.SetActive(true);
        I.items.Add(item);
    }

    Item Build(int kind)
    {
        var it = new Item { kind = kind };
        it.t = Boot.New(kind == Energy ? "Energy" : kind == Scrap ? "Scrap" : kind == Heal ? "Battery" : kind == Chest ? "Chest" : "Magnet", container).transform;
        switch (kind)
        {
            case Energy:
                Art.Put(it.t, "Glow", Art.Glow, new Color(0.4f, 0.9f, 1f, 0.35f), Vector2.zero, Vector2.one * 0.9f, 4);
                it.sr = Art.Put(it.t, "Gem", Art.Diamond, Color.white, Vector2.zero, new Vector2(0.28f, 0.4f), 5);
                break;
            case Scrap:
                it.sr = Art.Put(it.t, "Bolt", Art.Square, new Color(0.95f, 0.75f, 0.3f), Vector2.zero, Vector2.one * 0.3f, 5, 45f);
                Art.Put(it.t, "Hole", Art.Circle, new Color(0.3f, 0.2f, 0.1f), Vector2.zero, Vector2.one * 0.12f, 6);
                break;
            case Heal:
                Art.Put(it.t, "Glow", Art.Glow, new Color(0.4f, 1f, 0.5f, 0.35f), Vector2.zero, Vector2.one * 1.1f, 4);
                it.sr = Art.Put(it.t, "Cell", Art.Square, new Color(0.3f, 0.85f, 0.45f), Vector2.zero, new Vector2(0.32f, 0.5f), 5);
                Art.Put(it.t, "Cap", Art.Square, new Color(0.85f, 0.9f, 0.9f), new Vector2(0f, 0.29f), new Vector2(0.16f, 0.08f), 5);
                Art.Put(it.t, "Plus H", Art.Square, Color.white, Vector2.zero, new Vector2(0.2f, 0.06f), 6);
                Art.Put(it.t, "Plus V", Art.Square, Color.white, Vector2.zero, new Vector2(0.06f, 0.2f), 6);
                break;
            case Chest:
                // rương vàng: mở ra được chọn thêm 1 thẻ nâng cấp
                Art.Put(it.t, "Glow", Art.Glow, new Color(1f, 0.82f, 0.35f, 0.6f), Vector2.zero, Vector2.one * 2.2f, 4);
                Art.Put(it.t, "Ring", Art.ThinRing, new Color(1f, 0.85f, 0.4f, 0.8f), Vector2.zero, Vector2.one * 1.2f, 4);
                it.sr = Art.Put(it.t, "Box", Art.Square, new Color(0.55f, 0.3f, 0.6f), new Vector2(0f, -0.05f), new Vector2(0.62f, 0.44f), 5);
                Art.Put(it.t, "Lid", Art.Square, new Color(0.7f, 0.42f, 0.78f), new Vector2(0f, 0.2f), new Vector2(0.66f, 0.16f), 6);
                Art.Put(it.t, "Band", Art.Square, new Color(1f, 0.82f, 0.35f), new Vector2(0f, 0.05f), new Vector2(0.12f, 0.6f), 7);
                Art.Put(it.t, "Lock", Art.Diamond, new Color(1f, 0.92f, 0.6f), new Vector2(0f, 0.05f), Vector2.one * 0.16f, 8);
                break;
            default:
                Art.Put(it.t, "Glow", Art.Glow, new Color(1f, 0.4f, 0.4f, 0.35f), Vector2.zero, Vector2.one * 1.1f, 4);
                it.sr = Art.Put(it.t, "U", Art.Ring, new Color(0.95f, 0.3f, 0.3f), Vector2.zero, Vector2.one * 0.5f, 5);
                Art.Put(it.t, "Cut", Art.Square, new Color(0.1f, 0.1f, 0.12f), new Vector2(0f, -0.14f), new Vector2(0.24f, 0.24f), 6);
                break;
        }
        return it;
    }

    void Update()
    {
        if (!Run.Active || Player.Instance == null) return;
        float dt = Time.deltaTime;
        var pl = Player.Instance;
        Vector2 pp = pl.transform.position;
        float magnet = pl.S.magnet * MagnetMul;          // chỉ có khi chọn thẻ Nam Châm Hút
        float touch = pl.Radius + 0.35f;                 // không có nam châm: robot phải chạm vào vật phẩm
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var it = items[i];
            float d = Vector2.Distance(it.pos, pp);
            if (!it.flying && (d < touch || d < magnet)) it.flying = true;
            if (it.flying)
            {
                it.speed += 32f * dt;
                it.pos = Vector2.MoveTowards(it.pos, pp, (4f + it.speed) * dt);
                it.t.position = it.pos;
                if (d < 0.45f) { Collect(it); items.RemoveAt(i); }
            }
        }
    }

    void Collect(Item it)
    {
        var pl = Player.Instance;
        switch (it.kind)
        {
            case Energy: Run.AddEnergy(it.value * pl.S.energyGain); Sfx.Play(Snd.Pickup); break;
            case Scrap: Run.Scrap += Mathf.RoundToInt(it.value); Sfx.Play(Snd.Pickup, 1.4f); break;
            case Heal: pl.Heal(it.value); Sfx.Play(Snd.Heal); Fx.Burst(pl.transform.position, new Color(0.4f, 1f, 0.5f), 1.6f); break;
            case Magnet: foreach (var o in items) o.flying = true; Sfx.Play(Snd.Heal); break;
            case Chest:
                Fx.Label((Vector2)pl.transform.position + new Vector2(0f, 1.2f), Loc.T("RƯƠNG TIẾP TẾ!", "SUPPLY CHEST!"), new Color(1f, 0.85f, 0.4f), 1.2f);
                Fx.Ring(pl.transform.position, 0.3f, 2.5f, new Color(1f, 0.85f, 0.4f, 0.9f), 0.4f);
                Sfx.Play(Snd.Evolve);
                Run.GrantBonusPick();
                break;
        }
        it.t.gameObject.SetActive(false);
        pool[it.kind].Push(it);
    }
}
