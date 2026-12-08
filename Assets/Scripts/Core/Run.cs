using System.Collections.Generic;
using UnityEngine;

// ---- Run: trạng thái của lượt chơi hiện tại ----
public static class Run
{
    public static bool Playing;      // đang trong trận
    public static bool HoldStart;    // true = đang chờ ở màn hình menu
    public static bool Over;         // đã thua
    public static bool Frozen;       // đóng băng (đang chọn nâng cấp)
    public static bool WantRestart;
    public static bool WantMenu;     // kèm WantRestart: quay về menu chính
    public static bool Paused;       // đang mở bảng Tạm dừng / Cài đặt
    public static bool Victory;      // sống sót tới giờ sơ tán
    public const float WinTime = 900f;   // 15 phút = thắng (sơ tán)
    public static float Clock;       // số giây đã sống sót
    public static int Kills;
    public static int Level = 1;
    public static float Energy;
    public static float EnergyNeeded = 5f;
    public static int Scrap;         // phế liệu nhặt trong lượt này
    public static int Reward;        // phế liệu thưởng cuối lượt
    public static string StartWeapon = "blaster";

    public static event System.Action OnBegin;
    public static event System.Action OnEnd;
    public static event System.Action OnLevelUp;
    public static event System.Action OnBonusPick;     // rương: chọn thêm 1 thẻ mà không lên cấp

    public static void GrantBonusPick() { if (OnBonusPick != null) OnBonusPick(); }

    // Game đang thật sự chạy (không menu, không thua, không đóng băng)
    public static bool Active { get { return Playing && !Frozen && !Paused; } }

    // Đang ở menu chính (chưa bắt đầu trận)
    public static bool InMenu { get { return HoldStart && !Playing && !Over; } }

    public static void Reset()
    {
        Playing = false; HoldStart = false; Over = false; Frozen = false; WantRestart = false; WantMenu = false; Paused = false; Victory = false;
        Clock = 0f; Kills = 0; Level = 1; Energy = 0f; EnergyNeeded = 5f;
        Scrap = 0; Reward = 0; StartWeapon = "blaster";
        OnBegin = null; OnEnd = null; OnLevelUp = null; OnBonusPick = null;
    }

    public static void Begin()
    {
        Playing = true;
        if (OnBegin != null) OnBegin();
        if (Player.Instance != null) Player.Instance.Hp = Player.Instance.S.maxHp;
    }

    public static void End()
    {
        if (Over) return;
        Playing = false;
        Over = true;
        Reward = Scrap + (int)(Clock / 6f);
        if (OnEnd != null) OnEnd();
    }

    // Năng lượng cần để lên cấp tiếp theo: tăng đều thay vì nhân 1.22 mỗi cấp
    // (cấp 5 ~ 20, cấp 10 ~ 43, cấp 20 ~ 100) -> cuối trận vẫn lên cấp đều đặn
    public static float NeededFor(int level)
    {
        float l = level - 1;
        // càng lên cao càng khó: cấp 10 ~90, cấp 20 ~220, cấp 30 ~390 năng lượng
        return 6f + 4f * l + 1.1f * Mathf.Pow(l, 1.6f);
    }

    public static void AddEnergy(float amount)
    {
        Energy += amount;
        while (Energy >= EnergyNeeded)
        {
            Energy -= EnergyNeeded;
            Level++;
            EnergyNeeded = NeededFor(Level);
            if (OnLevelUp != null) OnLevelUp();
        }
    }
}
