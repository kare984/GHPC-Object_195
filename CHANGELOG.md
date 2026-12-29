# Object-195

## [v0.1.4](https://github.com/kare984/GHPC-Object_195/releases/tag/v0.1.4) · 2026-12-29

- Press **F** to use the 30 mm 2A42 while the 152 mm gun is at its loading angle. The main gun finishes loading in the background. Switching weapons restores the selected gun’s depression limit.
- Fixed cases where the commander’s sight needed a second key press after binoculars or a detached camera. Leaving the panorama restores the previous view. A damaged panoramic sight now reports its condition.
- Fixed cumulative sight and range drift when cycling stabilization. A slope can still bring the sight to its mechanical stop. The saved point or direction returns as the hull levels out.

### 简体中文

- 主炮定角装填时按 **F** 可切到 30 毫米机炮，独立俯仰并开火。主炮继续装填。切换武器时按各自的俯角限制工作。
- 修复使用望远镜或脱离镜头后，车长周视镜偶尔需要按两次才能打开的问题。退出时恢复原视角，周视镜受损时会提示。
- 修复反复开关稳定器导致视线或距离累积偏移的问题。车体起伏使观瞄触及俯仰限位时，保留原瞄准点或方向，车体回平后恢复。

## [v0.1.3](https://github.com/kare984/GHPC-Object_195/releases/tag/v0.1.3) · 2026-12-29

First public release for GHPC `0.1.0-alpha+20261222` with MelonLoader `0.7.1`.

- Drive a standalone Object-195 on the range with independent gunner and commander optics, a forward hull periscope, a flexible front apron and illuminated identification numbers.
- Choose from four 152 mm ammunition slots and two 30 mm belts. The optional 9M-195 TV opens a thermal view with manual steering, target lock and a return control.
- Track damage to the hull racks, turret bustle, carousel and autocannon feed separately. Damaged compartments open their own panels. Smoke launchers eject their individual caps.
- Adjust the loadout, instruments, sound and Drozd-2 settings in `MelonPreferences.cfg`. The separate `Object-195/penetration.ini` file leaves HE and speeds fixed.

### 简体中文

首个公开版本，适配 GHPC `0.1.0-alpha+20261222` 和 MelonLoader `0.7.1`。

- 靶场独立生成 195 工程。新增车体前潜望镜、车长周视镜、炮手观瞄、随车摆动的橡胶挡板和编号灯。
- 152 毫米主炮有四个弹位，30 毫米机炮配双路弹链。第四弹位可换装 9M-195 TV，支持热像手动引导、锁定及退出。
- 车体固定架、尾舱、轮盘及机炮弹箱分别计损。外部弹舱独立开盖排烟，烟雾弹逐筒顶开筒盖。
- 配弹、仪表、炮声与鸫-2 设置保存在 `MelonPreferences.cfg`。穿深另存于 `Object-195/penetration.ini`，高爆弹参数与各弹种速度固定。

[中文说明](README.zh-CN.md) · [English guide](README.md)
