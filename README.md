# 小偷模拟器 · 随时存档（ThiefSaveAnywhere）

> 给 **Thief Simulator（小偷模拟器 1）** 用的随时存档插件：读档进入游戏后，任意时刻按 `;`（分号）就能存档；读档走原版暂停菜单的 **Load Checkpoint**。

![安装界面](release/截图-安装界面.png)

## ✨ 功能

- **随时手动存档**：游戏里按 `;`（分号键）即可保存当前进度，屏幕上方弹出绿色提示 `手动存档成功 ✓`
- **原版读档**：暂停菜单 → Load Checkpoint，读的就是最近一次存档（包括插件存的）
- **可选自动存档**（改配置开启）：定时自动存、打开暂停菜单/背包时自动存、退出游戏前自动存
- **安全规则**：被警察 / 电工追捕时、过场动画中默认拒绝存档并提示原因（可在配置里放开）
- **一键安装包**：自带 BepInEx 加载器 + 插件 + 默认配置，双击运行即可，不需要装 .NET SDK、不需要编译、不需要联网
- **轻量**：插件只在本机游戏进程内运行，不改系统设置/注册表/驱动，不影响游戏自带存档

## 📥 下载与安装

到本仓库的 [`release/`](release/) 目录下载（点击文件名 → 页面右上角 **Download raw file**）：

| 文件 | 说明 |
| --- | --- |
| [小偷模拟器随时存档_v1.2.0_安装.exe](release/小偷模拟器随时存档_v1.2.0_安装.exe) | **推荐**。双击 → 自动找到 Steam 游戏目录 → 点「开始安装」 |
| [小偷模拟器随时存档_v1.2.0_手动安装包.zip](release/小偷模拟器随时存档_v1.2.0_手动安装包.zip) | 手动安装：解压后把内容覆盖进游戏根目录 |
| [使用说明.md](release/使用说明.md) | 详细说明（安装、用法、配置、存档备份、卸载、排错） |

### 一键安装（3 步）

1. 先装好游戏（Steam 版小偷模拟器 1），并**完全退出游戏**。
2. 双击 `小偷模拟器随时存档_v1.2.0_安装.exe`。窗口会自动显示找到的游戏目录：

   `...\steamapps\common\Thief Simulator`

   如果不对，点「浏览…」手动选有 `thief.exe` 的那个文件夹。
3. 点 **「开始安装」**，看到「安装完成 ✔」就好了，可以直接点「启动游戏」。

第一次运行 Windows 可能弹 **「已保护你的电脑」**（exe 没有买数字签名证书）：点 **「更多信息」→「仍要运行」**。
个别杀毒软件可能对自解压程序误报，不放心就用上面的手动安装包，效果完全一样。

### 手动安装

把 `小偷模拟器随时存档_v1.2.0_手动安装包.zip` 解压，将里面的 `winhttp.dll`、`doorstop_config.ini`、
`.doorstop_version`、`changelog.txt` 和 `BepInEx` 文件夹全部复制到游戏根目录（和 `thief.exe` 同一层）。

启动游戏后，`BepInEx\LogOutput.log` 里出现下面这行就说明装好了：

```
[Info   :   BepInEx] Loading [Save Anywhere 1.2.0]
```

### 环境

- Windows 10 / 11（64 位）
- 游戏：Steam 版 Thief Simulator 1，Unity **2022.3.7f1（Mono）**（本插件在该版本上开发并测试）
- 安装包已内置 **BepInEx 5.4.23.6 x64** 与 **随时存档插件 v1.2.0**

## 🎮 使用

1. 启动游戏，读档进入你的存档（必须先在游戏里加载一个存档）。
2. 任意时刻按 **`;`（分号键）** 存档，屏幕上方弹绿字 `手动存档成功 ✓`。
   - 这个键游戏没占用，按住 WASD 走路时也能按。
   - 默认不是 F5：笔记本的 F 区常被音量/亮度热键占用，游戏收不到。
3. 读档：`Esc` 暂停菜单 → **Load Checkpoint**。

被警察 / 电工追捕时按 `;` 会被跳过并提示原因；实在想强制存，把配置里 `[Rules] AllowDuringPoliceChase` 改成 `true`。

## ⚙️ 配置

第一次启动游戏后自动生成：

```
<游戏目录>\BepInEx\config\dsh.thiefsimulator.saveanywhere.cfg
```

| 段 | 配置项 | 默认值 | 说明 |
| --- | --- | --- | --- |
| Keys | `QuickSave` | `Semicolon` | 存档热键；可写组合键如 `LeftControl + Semicolon`；`None` = 禁用 |
| Keys | `QuickLoad` | （空） | 读档热键，等同 Load Checkpoint，默认关闭防误触 |
| AutoSave | `IntervalMinutes` | `0` | 每隔 N 分钟自动存档；`0` = 关闭 |
| AutoSave | `SaveOnPause` | `false` | 进入暂停状态（Esc 菜单、背包、商店、电话）时自动存档 |
| Rules | `SaveBeforeExit` | `true` | 点「退出游戏 / 更换存档」前自动存档 |
| Rules | `AllowDuringPoliceChase` | `false` | 追捕中也允许存档（作弊式用法） |
| Rules | `AllowDuringMinigame` | `true` | 开锁 / 拆车等小游戏进行中允许存档 |
| Rules | `AllowDuringCutscene` | `false` | 过场动画中允许存档 |
| UI | `ShowMessages` | `true` | 屏幕提示 |
| UI | `MessageSeconds` | `2.5` | 提示停留秒数 |
| UI | `ShowStartupHint` | `true` | 进入游戏场景后显示一次操作提示 |
| Debug | `LogKeyPresses` | `false` | 排错用：把游戏收到的按键写进日志 |

按键名用 Unity 的 `KeyCode` 写法（`Semicolon` `Quote` `Slash` `Insert` `Home` `F1`…`F12` `Alpha0`…`Alpha9` `A`…`Z` 等）。

## 🗂️ 存档位置与备份

```
%USERPROFILE%\AppData\LocalLow\Noble Muffins\Thief Simulator\Profile_0\
```

包含 7 个「活」存档文件：`scene_`、`position_`、`vehicleposition_`、`vehiclerotation_`、`playerdata`、`items`、`slottedItems`。
（目录里带时间戳后缀的 `playerdata_12_14_58` 等文件是游戏自己的滚动备份，插件只复用游戏原生的 `SaveController.Save()`，不改动存档格式。）

**重装系统前建议备份整个 `Profile_0` 文件夹**；开着 Steam 云存档的话重装后会自动同步回来。
手动回滚旧备份时，请在游戏和 Steam 都关闭的状态下，把上面 7 个文件覆盖回去再进游戏 Load Checkpoint。

## ❓ 常见问题

- **没有 `Loading [Save Anywhere 1.2.0]`** → BepInEx 没加载起来，确认游戏目录里有 `winhttp.dll`、`doorstop_config.ini`。
- **有加载但按键没反应** → 把配置里 `[Debug] LogKeyPresses` 改成 `true`，进游戏按几个候选键，
  看日志里的 `[按键自检] 游戏收到按键: XXX`，然后把 `QuickSave` 改成日志里出现的键名。
- **提示 `存档被跳过：…`** → 提示里已写明原因（追捕中 / 过场动画 / 小游戏 / 尚未读档等）。
- **提示「没有权限写入游戏目录」** → 游戏装在 `C:\Program Files (x86)\Steam` 这类受保护位置时，
  右键安装程序 →「以管理员身份运行」。
- **卸载** → 删除游戏目录里的 `winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`changelog.txt`
  和整个 `BepInEx` 文件夹，游戏恢复原样，存档不受影响。

更多细节（存档机制、按键占用核对、技术备忘）见 [`docs/开发笔记.md`](docs/开发笔记.md)。

## 🛠️ 从源码构建

```
ThiefSaveAnywhere/
├─ SaveAnywherePlugin.cs          插件源码（BepInEx BaseUnityPlugin，C#）
├─ ThiefSaveAnywhere.csproj       插件工程（net472，引用游戏自身的 Assembly-CSharp.dll）
├─ installer/Installer.cs         一键安装程序源码（WinForms）
├─ installer/dsh.thiefsimulator.saveanywhere.cfg   默认配置模板
├─ build-and-install.ps1          编译插件并部署到游戏目录（需要 .NET SDK + 已装 BepInEx 的游戏）
├─ build-installer.ps1            重新打出一键安装 EXE + 手动安装包（用系统自带 csc.exe，不需要 SDK）
├─ show-saves.ps1                 查看 / 备份存档的小脚本
├─ bin/Release/ThiefSaveAnywhere.dll   预编译的插件（构建安装程序时用）
├─ _download/BepInEx_win_x64_5.4.23.6.zip  官方 BepInEx（构建安装程序时嵌入）
├─ release/                       发布文件（安装程序、手动安装包、使用说明、截图）
└─ docs/开发笔记.md               开发过程中的技术细节与排错记录
```

- **改代码重编插件**：装 .NET SDK 后运行 `build-and-install.ps1`（脚本会按 `ThiefSaveAnywhere.csproj` 里的 `GameDir` 找游戏，
  编译目标为 .NET Framework 4.7.2，引用游戏目录 `thief_Data\Managed\*.dll` 和 `BepInEx\core\*.dll`）。
- **只重新打包安装程序**：运行 `build-installer.ps1`，产物在 `release/` 与脚本同级的构建目录中
  （它用 Windows 自带的 `csc.exe` 编译 `installer/Installer.cs`，不需要联网；`_download` 里的 BepInEx 压缩包必须存在）。
- 构建脚本是 PowerShell，含中文，文件需为 **UTF-8 with BOM** 才不会在 Windows PowerShell 5.1 下乱码。

## 📜 许可与声明

- 本仓库原创代码（`SaveAnywherePlugin.cs`、`installer/Installer.cs` 及构建脚本）以 **MIT License** 发布，见 [LICENSE](LICENSE)。
- 安装包内嵌并分发了 **BepInEx 5.4.23.6 / HarmonyX / MonoMod / Mono.Cecil** 等第三方组件（**LGPL-2.1** 等许可），
  均为各自官方发行包的原样二进制，许可证与源码见 [BepInEx 仓库](https://github.com/BepInEx/BepInEx)。
- 本项目是个人制作的单机游戏本地存档辅助工具，与 Thief Simulator 的开发商 / 发行商无关，未获其背书。
  游戏及相关商标归其版权方所有。请自行评估使用风险，重要进度请先备份存档。
