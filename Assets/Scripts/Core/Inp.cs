using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// ---- Inp: đọc phím bấm (chạy được với cả 2 hệ thống input của Unity) ----
public static class Inp
{
    public static Vector2 Move()
    {
        Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
        }
        var ptr = Pointer.current;   // chuột hoặc ngón tay: giữ để đi về phía chạm
        if (ptr != null && ptr.press.isPressed)
        {
            Vector2 d = ptr.position.ReadValue() - new Vector2(Screen.width / 2f, Screen.height / 2f);
            if (d.magnitude > 30f) v += d.normalized;
        }
#else
        v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (Input.GetMouseButton(0))
        {
            Vector2 d = (Vector2)Input.mousePosition - new Vector2(Screen.width / 2f, Screen.height / 2f);
            if (d.magnitude > 30f) v += d.normalized;
        }
#endif
        return Vector2.ClampMagnitude(v, 1f);
    }

    // Vị trí con trỏ (chuột / ngón tay) tính bằng pixel, gốc ở góc dưới-trái màn hình
    public static Vector2 PointerPos()
    {
#if ENABLE_INPUT_SYSTEM
        var ptr = Pointer.current;
        return ptr != null ? ptr.position.ReadValue() : Vector2.zero;
#else
        return (Vector2)Input.mousePosition;
#endif
    }

    // Phím 1/2/3 -> trả về 0/1/2, không bấm -> -1
    public static int PickKey()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return -1;
        if (k.digit1Key.wasPressedThisFrame) return 0;
        if (k.digit2Key.wasPressedThisFrame) return 1;
        if (k.digit3Key.wasPressedThisFrame) return 2;
        return -1;
#else
        if (Input.GetKeyDown(KeyCode.Alpha1)) return 0;
        if (Input.GetKeyDown(KeyCode.Alpha2)) return 1;
        if (Input.GetKeyDown(KeyCode.Alpha3)) return 2;
        return -1;
#endif
    }

    public static bool Confirm()   // Space hoặc Enter
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
#endif
    }

    public static bool Escape()    // phím ESC: tạm dừng / cài đặt / quay lại
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    public static bool Restart()   // phím R
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }
}
