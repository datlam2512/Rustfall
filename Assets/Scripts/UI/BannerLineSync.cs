using UnityEngine;
using UnityEngine.UI;

// Giữ vạch trên của biểu ngữ cùng màu với vạch dưới
public class BannerLineSync : MonoBehaviour
{
    public Image other;
    Image self;
    void Awake() { self = GetComponent<Image>(); }
    void LateUpdate() { if (other != null && self != null) other.color = self.color; }
}
