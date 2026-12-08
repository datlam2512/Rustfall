using UnityEngine;

// =====================================================================
//  ENEMY.CS - dữ liệu của 1 loại quái (EnemyType) và 1 con quái đang sống (Enemy).
//  Chỉ chứa dữ liệu, không có logic. Logic nằm trong Director (Director*.cs).
// =====================================================================
public class EnemyType
{
    public string id;
    public float hp, speed, damage, radius, xp;
    public Color color;
    public int look;            // 0 bò sát, 1 chạy nhanh, 2 to xác, 3 phun axit, 4 tự nổ, 5 trùm Mẹ Bầy
    public int ai;              // 0 lao vào, 1 giữ khoảng cách + bắn, 2 lao tới rồi tự nổ, 3 trùm
}

public class Enemy
{
    public EnemyType type;
    public Transform t;
    public Transform visual;
    public SpriteRenderer body;
    public Color baseColor;
    public Color fxColor;          // màu tia lửa / vòng nổ khi trúng, chết
    public bool monster;           // dùng ảnh quái lắp ráp (Kenney Monster Builder)
    public bool topDown;           // quái nhìn từ trên xuống: xoay theo hướng đi, chân cử động
    public readonly System.Collections.Generic.List<Transform> legs = new System.Collections.Generic.List<Transform>();
    public readonly System.Collections.Generic.List<float> legBase = new System.Collections.Generic.List<float>();
    public Vector2 pos, knock;
    public float hp, maxHp, flash, radius, damage, xp, slowT;
    public bool alive, elite, boss;
    public float aiT, aiT2;        // bộ đếm cho hành vi riêng (bắn, nổ, triệu hồi, lao húc)
    public int aiState;
    public Vector2 aiDir;
    public SpriteRenderer warn;    // vòng / vạch cảnh báo (tự nổ, lao húc)
    public GameObject eliteMark;   // vòng vàng quanh quái tinh anh
    // chiêu đặc biệt (to xác / tinh anh / trùm): 0 chờ hồi, 1 gồng chiêu (có cảnh báo), 2 đang tung chiêu
    public int skState, skMove, skWave;
    public float skT, skT2, skFire, skAng;
}
