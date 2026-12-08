using UnityEngine;
using UnityEngine.UI;

// Công tắc gạt (núm trượt + đổi màu rãnh)
public class UiSwitch : MonoBehaviour
{
    public Image track, knob;
    public bool on;
    public System.Action<bool> changed;
    float t;

    public void Set(bool v, bool instant) { on = v; if (instant) { t = v ? 1f : 0f; Apply(); } }

    void Update()
    {
        t = Mathf.MoveTowards(t, on ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        Apply();
    }

    void Apply()
    {
        if (knob == null) return;
        knob.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-22f, 22f, t), 0f);
        track.color = Color.Lerp(new Color(0.05f, 0.07f, 0.1f), new Color(0.78f, 0.58f, 0.28f), t);
        knob.color = Color.Lerp(new Color(0.55f, 0.58f, 0.65f), new Color(1f, 0.96f, 0.85f), t);
    }
}
