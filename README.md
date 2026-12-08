# RUSTFALL

Roguelite sinh tồn kiểu "survivors": một robot nhỏ rơi xuống hành tinh đầy quái vật, **tự động bắn**,
nhặt năng lượng để lên cấp, chọn 1 trong 3 thẻ nâng cấp và cố cầm cự **15 phút** chờ tàu sơ tán.

- Engine: **Unity 6** (6000.3), 2D, URP, Input System
- Ngôn ngữ trong game: Tiếng Việt / English (đổi trong Cài đặt)
- Hình ảnh & âm thanh: bộ asset miễn phí của [Kenney](https://kenney.nl) (CC0)

---

## 1. Chạy thử trong 30 giây

1. Mở project bằng Unity Hub (Unity 6000.3.x).
2. Mở scene `Assets/Scenes/SampleScene.unity`.
3. Bấm **Play**. Menu chính hiện ra → **BẮT ĐẦU**.

> Map và robot đã nhìn thấy được ngay trong Scene (không cần Play).
> Muốn dựng lại map: menu **Rustfall > Dựng map**.

**Điều khiển:** WASD / phím mũi tên để chạy • 1 / 2 / 3 chọn thẻ • ESC tạm dừng / cài đặt • R chơi lại.

---

## 2. Điều quan trọng nhất cần biết: game được "dựng bằng code"

Gần như **không có prefab**. Khi bấm Play, `Boot` gọi lần lượt các hệ thống đã đăng ký,
mỗi hệ thống tự tạo GameObject của mình (quái, đạn, giao diện...). Vì vậy:

- Muốn hiểu một thứ trên màn hình → tìm **file .cs cùng tên**, không tìm trong Hierarchy.
- Mọi vật thể sinh ra trong trận nằm dưới `Game (runtime)`. Chơi lại = xoá nó rồi dựng lại.
- Chỉ `World` (bản đồ) và `Player` (robot) được đặt sẵn trong Scene.

Thứ tự khởi động (`Boot.Register(order, ...)`, số nhỏ chạy trước):

| order | Hệ thống | File |
|---:|---|---|
| 0 | Bản đồ | `World/World.cs` |
| 5 | Âm thanh | `Audio/Sfx.cs` |
| 10 | Robot | `Player/Player.cs` |
| 20 | Quái vật | `Enemies/Director.cs` |
| 21 | Vật phẩm rơi | `Pickups/Loot.cs` |
| 22 | Hiệu ứng | `Effects/Fx.cs` |
| 24 | Trạm sửa chữa, thùng tiếp tế | `Pickups/Supports.cs` |
| 30 | Vũ khí | `Weapons/Arsenal.cs` |
| 45 | Lõi Huyền Thoại | `Upgrades/Legendary.cs` |
| 50 | HUD + bảng chọn thẻ | `UI/GameUI.cs` |
| 51 | Menu, cài đặt, màn kết thúc | `UI/Menus.cs` |

---

## 3. Cấu trúc thư mục `Assets/Scripts`

```
Core/       Bộ khung: Boot (khởi động), Run (trạng thái trận), Ticker (đồng hồ), DisplayManager (màn hình chính + độ phân giải gốc),
            Art (vẽ hình cơ bản), Inp (đọc phím), Settings (lưu cài đặt), Loc (VI/EN)
World/      World (bản đồ sinh ngẫu nhiên, vùng, vật cản, camera), RustfallSkin (gắn ảnh/âm thanh)
Player/     Player + Stats (chỉ số robot)
Enemies/    Enemy (dữ liệu quái) + Director chia 3 file:
              Director.cs          sinh quái, dòng thời gian sự kiện, Hit/Kill
              Director.AI.cs       di chuyển, chiêu tinh anh / trùm, đạn của quái
              Director.Visuals.cs  vẽ hình quái
Weapons/    Weapon (lớp gốc), mỗi vũ khí 1 file, Arsenal (giữ vũ khí + đạn bay)
Upgrades/   Upgrades (danh sách thẻ + luật rút thẻ), Legendary (Lõi Huyền Thoại),
            BaseUpgrades (nâng cấp căn cứ vĩnh viễn, mua bằng phế liệu)
Pickups/    Loot (năng lượng, phế liệu, pin, nam châm, rương), Supports (trạm sửa, thùng tiếp tế)
Effects/    Fx (vụ nổ, tia sét, số sát thương...)
Audio/      Sfx (hiệu ứng âm thanh), Music (nhạc menu / chiến đấu)
UI/         GameUI (HUD, thẻ), Menus (menu chính, cài đặt, kết thúc), UiKit (công cụ dựng UI bằng code)
Editor/     Công cụ chỉ chạy trong Unity Editor (dựng map, tự gắn asset Kenney) - không vào bản build
```

Mỗi file đều có **khối chú thích ở đầu** giải thích nó làm gì — đọc phần đó trước.

---

## 4. Một trận đấu diễn ra thế nào

```
Menu chính ─► Run.Begin() ─► mỗi khung hình:
   Ticker    : Run.Clock += thời gian
   Director  : sinh quái theo dòng thời gian (sự kiện mỗi 30-60s, trùm ở phút 5 và 10)
   Arsenal   : mỗi vũ khí Tick() -> tìm quái (Director.Query) -> Director.Hit()
   Director  : quái chết -> Kill() -> rơi năng lượng (Loot)
   Loot      : robot chạm vào năng lượng -> Run.AddEnergy() -> đủ thì lên cấp
   GameUI    : lên cấp -> Upgrades.Roll(3) -> người chơi chọn -> Upgrades.Take()
Hết 15 phút -> Run.Victory | Hết máu -> Run.End() -> Menus hiện màn kết thúc
```

Trạng thái trận nằm trong `Run` (static): `Playing`, `Frozen` (đang chọn thẻ), `Paused` (ESC),
`Over`, `Victory`, `Level`, `Energy`, `Kills`, `Scrap`, `Clock`. `Run.Active` = đang chơi thật sự.

---

## 5. Làm sao để...

### Thêm một vũ khí mới
1. Copy `Weapons/Missiles.cs` (vũ khí ngắn nhất) thành file mới, đổi tên class.
2. Viết `Tick(dt, arsenal)`: đếm `timer`, tìm quái bằng `Director.Query` / `Director.Nearest`,
   gây sát thương bằng `Director.Hit(enemy, damage * S.damage, hướng)`.
3. Đăng ký trong `Arsenal.Create()` (`Weapons/Arsenal.cs`) với `id` mới.
4. Thêm thẻ trong `Upgrades.Build()` (`Upgrades/Upgrades.cs`) cùng `id`, mô tả 5 cấp.

### Thêm một loại quái
1. Khai báo `EnemyType` trong `Director.Awake()` (máu, tốc độ, sát thương, bán kính, `look`, `ai`).
2. Cho nó xuất hiện: thêm trọng số trong `PickType()` hoặc thêm sự kiện trong `BuildTimeline()`.
3. Vẽ hình: thêm `case` cho `look` mới trong `BuildAlien()` (`Director.Visuals.cs`).
4. Hành vi riêng (nếu có): thêm `case` cho `ai` mới trong `Move()` (`Director.AI.cs`).

### Thêm thẻ nâng cấp phụ / Lõi Huyền Thoại
- Nâng cấp phụ: `l.Add(Passive("id", "Tên VI", "Name EN", mô tả, lv => St.xxx += ..., icon))` trong `Upgrades.Build()`.
- Lõi Huyền Thoại: `Legend(...)` trong `AddLegendaries()`, viết hiệu ứng trong `Legendary.Update()`.

### Chỉnh độ khó
| Muốn chỉnh | Ở đâu |
|---|---|
| Số quái / tốc độ sinh | `Director.Spawn()` - biến `rate` |
| Máu & sát thương quái theo thời gian | `Director.Create()` - biến `scale` |
| Sự kiện, trùm | `Director.BuildTimeline()` |
| Năng lượng cần để lên cấp | `Run.NeededFor()` |
| Tỉ lệ ra thẻ vàng | `Upgrades.LegendBase / LegendPity / LegendMax` |
| Thời gian thắng | `Run.WinTime` (900 giây) |

### Đổi ảnh / âm thanh / nhạc
Mở `Assets/Art/RustfallSkin.asset` trong Inspector. Ô nào có ảnh/âm thanh thì game dùng,
ô nào để trống thì game tự vẽ bằng code. Sửa xong Scene tự vẽ lại.

### Thêm một mục cài đặt
1. `Core/Settings.cs`: thêm biến + property, đọc trong `Load()`/`LoadFrame()`, ghi trong `Save()` (khoá `rf.xxx`).
2. `UI/Menus.cs` → `BuildSettings()`: thêm 1 dòng vào tab phù hợp (`pages[0]` Âm thanh, `pages[1]` Hiển thị,
   `pages[2]` Trò chơi) bằng `Row` + `UiKit.Switch` / `UiKit.DarkSlider` / `Picker`.
3. Đặt chữ trong `Relabel()`, cập nhật giá trị trong `RefreshValues()`.

> Chế độ cửa sổ và độ phân giải **không** lưu trong PlayerPrefs của game: Unity tự nhớ (kể cả khi bấm Alt+Enter).
> Bảng cài đặt chỉ đọc `Screen` khi mở và gọi `Screen.SetResolution` khi bấm **Áp dụng**.
> Toàn màn hình luôn dùng độ phân giải gốc của màn đang hiển thị; `Core/DisplayManager.cs` đưa game về màn hình chính
> khi mở và tự chỉnh lại khi game bị chuyển sang màn khác.

### Thêm chữ hai ngôn ngữ
Luôn viết `Loc.T("Tiếng Việt", "English")`. Không viết chuỗi cứng một ngôn ngữ.

---

## 6. Phím thử nghiệm (chỉ có trong Unity Editor, không có trong bản build)

| Phím | Tác dụng |
|---|---|
| F1 | Lên 1 cấp |
| F2 | Thả thùng tiếp tế |
| F3 | Tự huỷ (xem màn thua) |
| F4 | Đưa 1 vũ khí tới ngưỡng tiến hoá |
| F5 | Sinh mỗi loại quái 1 con |
| F6 | Gọi trùm Mẹ Bầy |
| F7 | Tua nhanh 30 giây |
| F8 | +1 cấp mọi Lõi Huyền Thoại |
| F9 | Gọi 1 quái tinh anh |

Trong Editor, Console in số liệu cân bằng mỗi 20 giây (dòng bắt đầu bằng `[Balance]`).

---

## 7. Export (build) game

1. **File > Build Profiles** (hoặc Build Settings) → chọn **Windows** (hoặc Mac/Linux).
2. Kiểm tra `Assets/Scenes/SampleScene.unity` đã có trong danh sách Scene (đã có sẵn).
3. **Player Settings**: đặt *Company Name*, *Product Name*, *Version*, icon nếu muốn.
   > Lưu ý: đổi Company/Product Name sẽ làm dữ liệu đã lưu (kỷ lục, phế liệu, nâng cấp căn cứ)
   > nằm ở chỗ mới, tức là người chơi bắt đầu lại từ đầu.
4. Bấm **Build**, chọn một thư mục **trống** bên ngoài project (ví dụ `Builds/Windows`).

Hoặc dùng menu có sẵn: **Rustfall > Build Windows** (tự build vào thư mục `Builds/Windows` của project).

Code thử nghiệm (phím F1–F9, log `[Balance]`) được bọc trong `#if UNITY_EDITOR` nên tự động
bị loại khỏi bản build.

---

## 8. Quy ước code

- Chú thích bằng **tiếng Việt**, giải thích *vì sao* chứ không chỉ *làm gì*.
- Mỗi file mở đầu bằng khối `// =====` mô tả vai trò file.
- Một class quan trọng = một file cùng tên (Director được chia `partial` vì dài).
- Tránh tạo rác bộ nhớ trong `Update()`: dùng lại `List` tĩnh, không `ToArray()`/`new List` mỗi khung hình,
  chỉ cập nhật chữ trên UI khi giá trị đổi. Quái, đạn, vật phẩm, hiệu ứng đều dùng **pool** (tái sử dụng).
- Code chỉ dùng khi phát triển → bọc trong `#if UNITY_EDITOR`.
