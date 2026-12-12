# Frostline 2.1.1 · 雪线之下

![The reconstructed penguin, skier and yeti in the Blender workshop](Docs/team.jpg)

一款面向 Android 的无尽滑雪游戏。穿过松林、旗门和山村，赶在雪崩之前找到下一条路线。上图为 Blender 模型渲染。查看[动作与雪道检查图](Docs/visual-review.jpg)、[逐件面数](Art/catalogue-triangles.csv)或[技术审查记录](Docs/technical-review.md)。

## 开始滑行

用 Unity **6000.6.10f1** 打开项目，载入 `Assets/Scenes/Downhill.unity` 后进入 Play。场景在运行时由 `DownhillRun` 创建。选「原版雪道」或「索道雪山」，点击开始。可在「雪道调试」中单独试滑雪板、企鹅、雪怪和双骑雪橇。

| 动作 | 触屏 | 键盘 |
| --- | --- | --- |
| 转向 | 左摇杆左右拨动 | A / D 或方向键 |
| 收身、刹车 | 左摇杆上推、下拉 | W / S 或上下键 |
| 起跳 | 右摇杆拖动后松手，拖得越远跳得越高 | 空格，按住左 Shift 可跳得更高 |
| 空翻、转体 | 空中上下、左右拨右摇杆 | I / K、J / L |
| 斜轴转体、侧滚翻 | 空中向斜上、斜下拨 | 同时按垂直和水平动作键 |
| 抓板 | 空中按住右摇杆中心 | G |
| 起身 | 倒地后点按「挣扎」三次 | 空格三次 |

直道收身能减少风阻，弯前松手能恢复抓地力。正式滑行时，青色水晶、正中穿旗和完成转体后稳稳落地都能为极光充能。金色水晶需要起跳，值两格。集齐三格，之后 7 秒得分翻倍，雪崩间距增加 12 米，最多 110 米。撞击会清空充能和连击。调试模式关闭水晶与极光奖励。

## 模型与资源

保留原始 Blender、FBX 和生成脚本。两套 FBX 的 45 个网格通过导入脚本逐面细分，合计从 18,924 个三角面变为 1,892,400 个。近景雪面增加采样，远处保留低细节版本。企鹅、雪怪及雪场道具以新建的参数化模型为默认资源。公开分支可使用自带的程序化雪山、音效和中英文字体，无需另行下载模型包。

- **Frostline → Verify public catalogue** 会按清单检查两个 FBX，并核对 41 个原创网格的高低精度版本。
- **Frostline → Export Blender catalogue** 导出可编辑网格数据。随后在项目根目录执行下方命令，生成 `Builds/Frostline_HighPoly.blend`。Blender 工作区默认显示角色和雪橇，其他集合可在 Outliner 中打开。F12 渲染角色合影。
- **Frostline → Audit descent** 运行游戏内回归检查，记录和抓图写入 `Builds/`。**Frostline → Build Android APK** 需要 Android Build Support。

```sh
blender --background --factory-startup --python-exit-code 1 --python Art/assemble_catalogue.py
```

## English quick start

Open the project with Unity 6000.6.10f1. Play `Assets/Scenes/Downhill.unity` and choose a mountain. Use A/D to steer, W to tuck, S to brake, Space to jump, I/J/K/L for tricks and G to grab. Three taps on Space recover a fallen skier. Aim for blue crystals, airborne gold crystals and the middle of gates to unlock Aurora. The public build supplies original companions, procedural scenery, audio and a bilingual font.

The [technical review](Docs/technical-review.md) explains triangle counts, controls, known limits and verification. The Blender portrait and [offline geometry frames](Docs/visual-review.jpg) use different lighting from the Android game.

## Credits and optional legacy content

MountainType is a renamed subset of Noto Sans CJK SC. Its attribution and SIL Open Font License are in [FONT-LICENSE.txt](FONT-LICENSE.txt).

Earlier builds used [Penguin Squad (Slate)](https://outoftokensstudio.itch.io/penguin-squad) and [Yeti](https://outoftokensstudio.itch.io/yeti) by Out of Tokens Studio. Those external models are not included. Their import paths and the older resort preparation scripts are retained for licensed local projects. The default game uses the new companion rigs and resort. The optional `FROSTLINE_LEGACY_PACKS` scripting symbol allows legacy resources to be selected if installed. Keep third-party files out of public distributions unless separately authorized. Unity can include assets from any Resources folder even if unused.
