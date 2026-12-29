# 195 工程 · Object-195

[English](README.md) · [下载 v0.1.4 完整包](https://github.com/kare984/GHPC-Object_195/releases/download/v0.1.4/Object-195-0.1.4-full.zip) · [完整操作说明](docs/说明.md) · [游戏装甲分区](docs/装甲分区.md) · [反馈问题](https://github.com/kare984/GHPC-Object_195/issues)

![靶场中的 195 工程](docs/images/object-195.jpg)

三名乘员都坐在车体内，无人炮塔上装有 152 毫米 2A83 主炮和双路供弹的 30 毫米 2A42 机炮。炮塔转向侧面时，可以通过车体中央潜望镜看前方，也可以从车长周视镜接管主炮。

## 安装与上车

1. 已在 GHPC `0.1.0-alpha+20261222` 和 MelonLoader `0.7.1` 上验证。无需安装其他载具模组。
2. 退出游戏，将 [`Object-195-0.1.4-full.zip`](https://github.com/kare984/GHPC-Object_195/releases/download/v0.1.4/Object-195-0.1.4-full.zip) 中的 `Mods` 合并到 `GHPC.exe` 所在的 `Bin` 目录。确认 `Mods/Object-195.dll` 和 `Mods/Object-195/mesh_manifest.json` 同时存在。
3. 进入靶场载具展示区，在车列旁找到 **Object-195**，用游戏原有的换车操作上车。任务原车保留。

如需停用，退出游戏后把 `Object-195.dll` 和 `Object-195` 文件夹一起移出 `Mods`。个人设置会保留在 `UserData`。

## 常用操作

| 默认按键 | 用途 |
| --- | --- |
| F | 切换 2A83 主炮与 2A42 机炮 |
| 1 至 4 | 选中主炮后选择弹种 |
| 1、2 / B | 机炮选弹链 / 切换 300 和 550 发每分钟 |
| C | 从炮手观瞄切到车体前部中央潜望镜 |
| 主键盘逗号 / 句号 | 进出车长周视镜 / 在镜内接管或交还主炮 |
| T | 车长、炮手观瞄切换日光与热成像 |

主炮装填时可以按 **F** 切到机炮，独立俯仰和开火。一直使用机炮也不会中断主炮装填。用望远镜时可直接按逗号进入车长周视镜。周视镜受损时，屏幕会显示提示。

| 车体潜望镜 | 车顶编号灯 |
| :---: | :---: |
| [![车首视野](docs/images/periscope.jpg)](docs/images/periscope.jpg) | [![编号灯](docs/images/convoy.jpg)](docs/images/convoy.jpg) |

## 如何换装 9M-195 TV

第四弹位默认配普通 `9M-195`。首次启动后退出游戏，打开 `Bin/UserData/MelonPreferences.cfg`，在已有的 `[Object-195]` 段中将导弹设置改为

```toml
"2A83 Missile" = "9M-195 TV"
```

重启游戏后按 **4** 选弹，等装填完成再发射。视角会自动切到弹上热像。鼠标移动中央瞄准框，滚轮变倍。快速转动视角时，两条黄色短线指示弹体朝向。弹体会逐渐转向，反向操作时先减速再回转。

- **X** 锁定小框内可见的敌车，再按一次解锁。目标被遮挡或被摧毁时会丢失锁定。
- **退格键** 返回发射前的视角。锁定时会继续跟踪可见目标。未锁定时会飞向最后的瞄准点，瞄向天空时沿离开时的方向继续飞行。
- 将设置改回 `"9M-195"` 即可使用普通炮射导弹。切换型号不改变配弹数量。

![TV 弹热成像二倍视野与锁定提示](docs/images/missile.jpg)

## 配弹与受损表现

主炮共 38 发，待发弹 24 发含膛内首发，车内三处固定架装 8 发，炮塔尾舱装 6 发。尾舱上下两排共 12 个托位，分别放置分装弹的弹体和装药。尾舱殉爆后，打开的舱门下仍能看到原来的托架。机炮弹箱和尾舱各自计损，机炮失效后仍可使用完好的主炮弹药。

| 尾舱装弹时的透视图 | 同一角度看殉爆后的托架 |
| :---: | :---: |
| [![尾舱内构](docs/images/bustle.jpg)](docs/images/bustle.jpg) | [![损伤后](docs/images/damage.jpg)](docs/images/damage.jpg) |

| 弹位 | 弹种 | 默认发数 | 游戏初速 |
| --- | --- | ---: | ---: |
| 1 | 3BM-195 穿甲弹 | 20 | 1980 米/秒 |
| 2 | 3BK195 破甲弹 | 6 | 1200 米/秒 |
| 3 | 3OF-195 高爆弹 | 8 | 1000 米/秒 |
| 4 | 9M-195 或 9M-195 TV | 4 | 500 米/秒，约一秒后降至 400 米/秒 |

- 在 `MelonPreferences.cfg` 中修改 `"2A83 Loadout"` 可调整配弹。四个数按表中顺序填写，合计 38，第一种至少 1 发。机炮两路各 250 发，分别用 `"2A42 Belt 1"` 和 `"2A42 Belt 2"` 选择。
- 首次启动后，在 `Bin/UserData/Object-195/penetration.ini` 中单独调整可穿甲弹种的游戏穿深。两种炮射导弹共用同一数值。高爆弹参数、弹速、弹名与弹种固定。修改前请先退出游戏。
- 鸫-2 主动防御有十个独立消耗的发射筒。激光告警和两轮烟雾弹独立工作，每轮五发，发射时对应筒盖弹开。

| 车首细节 | 尾舱受损后的排烟 |
| :---: | :---: |
| [![车首与标记](docs/images/markings.jpg)](docs/images/markings.jpg) | [![尾舱排烟](docs/images/vent.jpg)](docs/images/vent.jpg) |

## 编译

安装 .NET 8 SDK，在仓库根目录打开 PowerShell，传入本机游戏目录。

```powershell
.\build.ps1 -Bin "D:\Games\Gunner HEAT PC\Bin"
```

脚本从本机读取游戏与 MelonLoader 依赖，生成 `Staging/Mods/Object-195.dll`。外置模型、瞄具与材质随[对应版本的完整包](https://github.com/kare984/GHPC-Object_195/releases/tag/v0.1.4)提供。自行编译时，先安装同版完整包，再替换 DLL。

本模组由 KARE 制作，所有数值仅供游戏使用。游戏和第三方素材的权利归各自权利人所有。
