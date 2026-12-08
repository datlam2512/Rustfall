using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Chuyển sự kiện rê chuột từ mặt nút lên UiHover của khung chứa
public class UiHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public UiHover target;
    public void OnPointerEnter(PointerEventData e) { if (target != null) target.OnPointerEnter(e); }
    public void OnPointerExit(PointerEventData e) { if (target != null) target.OnPointerExit(e); }
}

// Hiệu ứng khi rê chuột lên nút: phóng to nhẹ + sáng lên
public class UiHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Image img;
    public Image glow;
    public Color normal, hover;
    float target = 1f, cur = 1f, glowA;

    public void OnPointerEnter(PointerEventData e) { target = 1.05f; if (img != null) img.color = hover; }
    public void OnPointerExit(PointerEventData e) { target = 1f; if (img != null) img.color = normal; }
    void OnDisable() { target = cur = 1f; glowA = 0f; transform.localScale = Vector3.one; if (img != null) img.color = normal; }

    void Update()
    {
        cur = Mathf.MoveTowards(cur, target, Time.unscaledDeltaTime * 1.2f);
        transform.localScale = Vector3.one * cur;
        if (glow != null)
        {
            glowA = Mathf.MoveTowards(glowA, target > 1f ? 0.45f : 0f, Time.unscaledDeltaTime * 3f);
            var c = glow.color; c.a = glowA; glow.color = c;
        }
    }
}
