# QuickShot（一键截屏 & HDR 静默直截工具集）

> [!IMPORTANT]
> **⌨️ 支持普通键盘全局快捷键绑定（v1.1.0 新特性 · 默认关闭）**
> 无需宏控制台！可绑定 **`Menu / AppsKey` 菜单键**、`F1–F24`、`Pause` 等所有非字母/数字单键，以及任意 `Ctrl / Alt / Shift / Win / Menu + 按键` 组合键。**默认关闭（0 内存 / 0 CPU 占用）**，可随时彻底关闭，原有宏/命令行调用 100% 保持不变。
> 设置入口：在 `一键截屏配置.exe` 左侧栏点击「全局快捷键」 · 参数：`--hotkey-daemon` / `--hotkey-stop`


**[中文](./README.md) | [English](./README.en.md)**

![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4?logo=windows)
![Language](https://img.shields.io/badge/Language-C%23%20%7C%20DXGI%201.5-239120)
![License](https://img.shields.io/badge/License-MIT-green)
![Release](https://img.shields.io/github/v/release/chinesechenyu/QuickShot)

专为 **Windows HDR 显示器、多屏环境、游戏（含反作弊）与桌面宏控制台（Stream Deck / Ulanzi Studio 等）** 打造的轻量级免安装截屏工具集。

> **15 秒看懂它能干什么：**
> 只需在控制台绑定 **1 个宏键**（一键截屏.exe），即可在 **8 种底层截屏方式**之间自由切换；纯 WinGUI 零黑框、不抢焦点、**零后台常驻**，完美解决 HDR 截图过曝发白与游戏反作弊屏蔽按键两大痛点。

---

## 界面预览

![QuickShot 配置界面](./docs/screenshots/ui-config.png)

## 8 种截屏方式一览与横向对比

![8 种截屏模式特写](./docs/screenshots/section1-modes.png)

| # | 模式名称 | 底层机制 | 0 按键防拦截 | HDR 防过曝 | 保留真 HDR .jxr | 截取范围 | 一句话核心特色（相比其他模式） |
| :-: | --- | --- | :-: | :-: | :-: | --- | --- |
| **1** | **HDR 无按键静默直截 · 仅 PNG** *(推荐)* | DXGI 1.5 直抓 | ✅ | ✅ | ❌ | 鼠标所在屏 | **日常 HDR 首选**：不发按键直接读显存，按系统 SDR 亮度自动色调映射不过曝 |
| **2** | **HDR 无按键静默直截 · PNG + 真 HDR** | DXGI 1.5 + WIC | ✅ | ✅ | ✅ | 鼠标所在屏 | **画质党收藏**：同上，HDR 下额外同步存一份 **16-bit 真 HDR 原图 .jxr** |
| **3** | **自由区域截图 (Win+Shift+S)** | ms-screenclip: 协议 | ✅ | 视系统设置 | ❌ | 手动框选 | **框选最稳**：0 模拟按键直调系统截图蒙层，无视 Win 键屏蔽与 UIPI 权限隔离 |
| **4** | **Xbox Game Bar 游戏 HDR 截屏** | 硬件扫描码 | 需提权 | ✅ | ✅ | 当前游戏窗口 | **沿用微软生态**：触发 Win+Alt+PrtSc，自动按游戏名归档至 Videos\Captures |
| **5** | **系统原生全屏保存 (Win+PrtSc)** | 硬件扫描码 | 需提权 | 默认易过曝 | ❌ | 双屏拼接 | **原生习惯**：精准扫描码触发系统全屏截图并保存至默认截图目录 |
| **6** | **普通全屏剪贴板 (PrtSc)** | 硬件扫描码 | 需提权 | 默认易过曝 | ❌ | 双屏拼接 | **不占磁盘**：仅复制到系统剪贴板，适合临时粘贴聊天 |
| **7** | **GDI 极速防拦截直截 · 当前单屏** | GDI BitBlt | ✅ | ❌ (仅 SDR) | ❌ | 鼠标所在屏 | **SDR 极速最稳**：纯 Win32 API 零延迟抓取当前屏（开 HDR 请选 1/2） |
| **8** | **GDI 极速防拦截直截 · 双屏全景** | GDI BitBlt | ✅ | ❌ (仅 SDR) | ❌ | 全部显示器拼接 | **多屏一张收齐**：无按键一次抓取所有显示器并拼接成全景 PNG |

### 每种方式怎么选？（逐条特色提醒）

1. **HDR 无按键静默直截 · 仅 PNG（默认推荐）**
   - 直接走 **DXGI 1.5 (DuplicateOutput1)** 抓取显卡帧缓冲，绕过内核反作弊对虚拟按键的过滤。
   - 自动读取 Windows「SDR 内容亮度」滑块做平滑高光压缩，发微信/QQ 不会发白刺眼；未开 HDR 时自动无损直出 SDR PNG。
2. **HDR 无按键静默直截 · PNG + 真 HDR .jxr**
   - 与模式 1 相同，但仅在显示器确实开启 HDR 时，通过 WIC 原生编码器**额外保存一份 16-bit 真 HDR 原图 .jxr**（与 Xbox Game Bar 同格式，可用 Windows 照片 HDR 查看器浏览）。
3. **自由区域截图（Win + Shift + S）**
   - 与普通热键不同，它**不模拟按键**，而是直接调用系统协议 ms-screenclip: 拉起截图工具，因此即使游戏禁用了 Win 键或处于管理员权限也能稳定框选。
4. **Xbox Game Bar 游戏 HDR 截屏（Win + Alt + PrtSc）**
   - 使用完整硬件扫描码与扩展键标志触发系统 Game Bar，天然支持真 HDR .jxr + .png，并自动用**当前游戏名称**作为文件名前缀归档。
5. **系统原生全屏保存（Win + PrtSc）**
   - 适合习惯系统默认命名规则与默认截图目录的用户；硬件扫描码保证 explorer.exe 不漏检（双屏环境会拼接）。
6. **普通全屏剪贴板（PrtSc）**
   - 不产生任何本地文件，抓完直接 Ctrl+V 粘贴。
7. **GDI 极速防拦截直截 · 当前单屏**
   - **SDR 显示器首选**：纯 GDI BitBlt + Per-Monitor DPI V2，无需按键模拟、极快极省资源，但**不支持 HDR 色调映射**。
8. **GDI 极速防拦截直截 · 双屏全景**
   - 无需按键模拟，一次把主副屏全部画面无缝拼成一张全景 PNG 并写入剪贴板。

---

## 保存目录、剪贴板与一键绑定宏键

![保存目录与宏键绑定特写](./docs/screenshots/section2-save-macro.png)

- **直截保存目录**：支持自由浏览、恢复默认或一键打开截图文件夹。
- **同时写入剪贴板**：开启后，直截存盘的同时自动写入剪贴板，切回聊天框直接 Ctrl+V。
- **复制「一键截屏.exe」路径**：整个控制台只需绑定这 **1 个 .exe**，换模式只需在配置端切换，无需重绑按键。
- **左侧导航**还提供 **「OSD 浮窗与外观」**（副屏优先、自由拖拽）与 **「提示音设置」**（内置快门音或自定义音频）。

## 配套透明宏键图标

<p align="left">
  <img src="./hdr-direct/HDR截屏图标_透明背景.png" width="76" alt="HDR Icon" />
  <img src="./hdr-direct/HDR截屏图标_剪刀极简版.png" width="76" alt="HDR Scissor Icon" />
</p>

## 快速下载与从源码编译

1. 前往 **[Releases](https://github.com/chinesechenyu/QuickShot/releases)** 下载编译好的 .exe 工具包。
2. 详细实战技巧见 [中文使用指南](./docs/GUIDE.zh-CN.md) 与 [集成版说明](./docs/INTEGRATED.zh-CN.md)。
3. 从源码编译（无需 Visual Studio）：
`powershell
powershell -ExecutionPolicy Bypass -File .\integrated\build.ps1
powershell -ExecutionPolicy Bypass -File .\hdr-direct\build.ps1
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
`

## 安全与免责声明

- 所有 .exe 均由本仓库公开源码直接编译，零第三方依赖、零联网行为。
- 经典扫描码模式（#4/#5/#6）使用硬件扫描码触发系统键，个别杀毒软件可能会误报，你可随时通过 uild.ps1 自行编译。

## License

[MIT License](./LICENSE)（完全开源，无任何限制）

---

## ⌨️ 可选全局快捷键绑定（新特性 · 默认关闭）

为照顾**没有宏控制台 / 不想绑定硬件宏**的普通键盘用户，本版本新增**可选的全局快捷键绑定**功能：

- **默认关闭 · 零后台驻留**：不开启时**没有任何常驻进程、不安装系统钩子、0 内存 / 0 CPU 占用**；原有宏/控制台/命令行调用方式 **100% 保持不变**。
- **随时彻底关闭**：在设置界面取消勾选并点击「保存并应用」（或运行 `--hotkey-stop`）即可立即退出后台监听并清理自启项。
- **超轻量事件驱动**：启用后仅使用原生 Win32 `WH_KEYBOARD_LL` 钩子与阻塞消息循环（**空闲 CPU 0.0%**，低内存占用）。
- **灵活按键规则**：
  - **单键绑定**：允许绑定除纯字母（`A–Z`）和纯数字（`0–9`）以外的所有按键（例如 **菜单键 `Menu / AppsKey`**、`F1–F24`、`Pause`、`ScrollLock`、`Insert/Delete/Home/End/PageUp/PageDown`、方向键、标点键等）。
  - **组合键绑定**：搭配 `Ctrl` / `Alt` / `Shift` / `Win` / `Menu (AppsKey)` 时**不限制主按键**（可自由组合 `Menu + 字母/数字`、`Ctrl + Alt + 字母` 等）。
- **智能 `Menu (AppsKey)` 处理**：支持将 `Menu` 键既作为单键触发（松开时触发并抑制默认右键菜单），也作为自定义修饰键与其它键组合使用。
- **可选开机自启**：仅在启用快捷键时生效，关闭快捷键自动移除启动项。

> **命令行参数**：`--hotkey-daemon`（启动轻量监听进程）/ `--hotkey-stop`（立即停止监听并移除自启）。

> **入口**：在 `一键截屏配置.exe` 左侧栏点击「全局快捷键」打开设置窗口。

> **当前最新版本**：`v1.1.0`
