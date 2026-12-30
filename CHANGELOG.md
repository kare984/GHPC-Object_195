# Object-195

## [v0.1.5](https://github.com/kare984/GHPC-Object_195/releases/tag/v0.1.5)

- 从「行动 → Grafenwoehr Training Range → 195 工程训练靶场」直接上车自由射击。场上有 12 辆不还击的靶车，包括 3 辆移动靶和山脊背面的目标。靶场不显示任务卡、靶车标记或路线提示。
- 在起点按 **Ctrl + F6** 看装甲演示，**Ctrl + F7** 看鸫-2 主动防御，**Ctrl + F8** 返回射击。两组由 AI 乘员分别开火。鸫-2 拦截动画可在游戏原生战斗回放中重看。
- `Range Language` 单独控制靶场名称和简报，默认简体中文，也可选英文或俄文。
- 调整原漆、阿玛塔绿、阅兵版和冬季白漆的质感。大块钢板保留均匀漆面，棱边、接缝和五金件的磨损与反光更细致。阅兵版默认不挂网。
- 爆反触发时，对应网片会撕裂。炮塔尾舱和机炮弹箱各有独立的受损网片。
- 炮手镜从主炮左侧的观瞄窗取景。白光低倍下可以看到炮管及其伪装网，切换热像时保持同一视点。
- 炮手和车长的镜框内嵌两块指针表，辉光管显示炮塔相对方位与车速。通道、装填状态和倍率各有独立窗口，夜间自动调暗。
- 主炮换弹时清除上一发的弹种。空膛、装填和故障各有提示，炮管、炮闩损毁后就绪灯熄灭。
- `Panel Layout` 默认使用 C 版窄边。B 版在下沿显示炮口地图方位。A 版在下沿显示距离，测距后镜内同步显示 3 秒。
- 给镜框加了遮光罩、侧键指示和镜内短读数。右侧罗盘北向固定，白色表示车头，黄色表示火炮，红弧和角度指示激光来向。
- 炮手镜和车长镜的白光、热像各有 9 档。用滚轮逐档变倍，按 T 切换通道时保留当前档位。
- 车长热像可以按 X 独立跟踪，接管时保留目标。机炮测距后按选中弹链校正炮口偏移。
- TV 弹按中央白点锁定敌车表面，转动部件会带动锁点。保留平滑转向和退格键返回。
- 接入游戏原有的炮塔分离和回放。装弹机随炮塔飞出，车体露出熏黑的座圈和散落着碎片的舱底。
- 机炮在车体转向后检查本帧对准情况，减少转向断火，保留原有散布和开火限制。
- 机炮近距离修正仅用于本车发射的相应炮弹，保留 Puma VJTF 和其他车包共用的弹道更新流程。
- 在 MelonPreferences.cfg 中生成八项穿深配置。旧值自动迁移，普通导弹和 TV 弹可以分开调整。
- 调整炮塔顶、车首和炮管根部的网片，挂点避开探头。下摆和碎布随风和车辆动作摆动，破损处保留摆动。

- Enter **Instant Action → Grafenwoehr Training Range → Object 195 Training Range** for free fire. Pick any of 12 targets, including three moving vehicles and others behind the ridge. They do not return fire. The range has no task overlay, target labels or route markers.
- Stay at the start to watch AI crews fire at separate demonstration tanks. **Ctrl + F6** tests armour alone, **Ctrl + F7** demonstrates Drozd-2 and **Ctrl + F8** returns to live fire. Replay interceptions in GHPC’s after-action review.
- Set `"Range Language" = "EN"` to see the range title and briefing in English. Simplified Chinese is the default and Russian is also available. The instrument language is independent.
- Reworked the original finish, Armata green, parade paint and winter whitewash. Broad panels have a smoother finish, with distinct highlights and wear on edges, seams and fittings. Parade paint leaves the net off by default.
- Netting tears over spent reactive blocks. The bustle and autocannon ammunition bin each have their own damaged net section.
- Both gunner channels look out from the same turret window. The barrel and its net can now enter the wide daylight view.
- Recessed the turret and speed dials, Nixie readouts and indicator lamps into the sight housing. Channel, loading state and zoom each have a dedicated window. Instruments dim at night.
- Clear the previous round from the display after firing. Empty, loading and fault states have separate indications. Barrel or breech damage turns off the ready lamp.
- `Panel Layout` defaults to a slim bezel (C). The lower display can also show gun compass bearing (B) or range (A). In A, a successful range reading also appears on the glass for three seconds.
- Added a recessed sight hood, side indicators and short readouts along the glass. The north-up compass shows hull heading in white, gun direction in yellow and the latest laser bearing in red.
- Use the mouse wheel for nine zoom levels in all four day and thermal views. Switching channels with T keeps the selected step.
- Track in the commander’s thermal view with X and carry the lock into takeover. The 2A42 accounts for its muzzle offset after ranging with either belt.
- The TV missile follows the selected surface under the centre dot, including moving parts. Smooth steering and Backspace return still work.
- The autoloader leaves with the turret during native detachment. The open hull exposes a scorched race and debris on the floor. Both states follow replay.
- The autocannon checks alignment after chassis motion to reduce interruptions in turns. Normal spread and firing limits remain in effect.
- The close-range fix runs only on eligible Object-195 rounds and leaves the shared update loop available to Puma VJTF and other vehicle packs.
- Eight penetration values in MelonPreferences.cfg import legacy settings. The two missile variants can now be edited separately.
- Reshaped the net over the turret roof, hull front and gun collar. Tie points clear the sensors. Loose edges and tabs respond to wind and vehicle movement, including on damaged panels.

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
