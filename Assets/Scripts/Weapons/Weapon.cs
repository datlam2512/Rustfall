using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  WEAPON.CS - lớp gốc của mọi vũ khí tự động. Mỗi vũ khí là 1 file trong thư mục Weapons/,
//  Arsenal.cs giữ danh sách vũ khí đang có + quản lý đạn bay.
//  - Cấp 1..5: chỉ số trong các mảng (khớp mô tả thẻ trong Upgrades.cs).
//  - Cấp 6 = TIẾN HOÁ (vũ khí cấp 5 + đúng nâng cấp phụ) -> hình thái mới, mạnh vượt trội.
//  Chỉ số robot (Stats) nhân thêm: damage, cooldown, area, extraProjectiles.
// =====================================================================

public abstract class Weapon
{
    public string id;
    public int level = 1;                    // 1..5, 6 = tiến hoá
    protected float timer;
    protected int L { get { return Mathf.Clamp(level, 1, 5) - 1; } }
    public bool Evolved { get { return level >= 6; } }
    protected static Stats S { get { return Player.Instance.S; } }
    protected static Vector2 PP { get { return Player.Instance.transform.position; } }
    protected static readonly List<Enemy> found = new List<Enemy>();

    public abstract void Tick(float dt, Arsenal a);
    public virtual void OnLevelChanged(Arsenal a) { }
    public virtual void Dispose() { }

    protected static Vector2 Dir(float deg) { float r = deg * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(r), Mathf.Sin(r)); }
    protected static float Ang(Vector2 v) { return Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg; }
}
