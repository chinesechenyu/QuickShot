# QuickShot（一键截屏 & HDR 静默直截工具集）

**[中文](./README.md) | [English](./README.en.md)**

![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4?logo=windows)
![Language](https://img.shields.io/badge/Language-C%23%20%7C%20DXGI%201.5-239120)
![License](https://img.shields.io/badge/License-MIT-green)
![Release](https://img.shields.io/github/v/release/chinesechenyu/QuickShot)

专为 **Windows HDR 显示器、多屏环境、游戏（含反作弊）与桌面宏控制台（Stream Deck / Ulanzi Studio 等）** 打造的轻量级免安装截屏工具集。

---

## 核心亮点

- **零后台常驻**：纯 WinGUI 子系统（不闪黑框、不抢焦点），执行完毕立即退出，待机 0% CPU / 0 MB 内存。
- **HDR 原生静默直截**：通过 **DXGI 1.5 (`DuplicateOutput1`)** 直接读取显卡帧缓冲，无需模拟任何按键，自动依据系统 SDR 内容亮度滑块进行平滑色调映射，支持同步输出 **16-bit 真 HDR `.jxr`** 原图与自然观感 `.png`。
- **抗 UIPI / 按键过滤**：`ms-screenclip:` 协议直调自由截图 + GDI / DXGI 无按键直截，绕过管理员窗口与反作弊对虚拟按键的拦截。
- **二合一集成版**：1 个宏键 + 现代 Fluent 图形化配置端，支持 8 种模式切换、OSD 浮窗提示与快门音效。

## 目录结构

| 目录 | 说明 |
| --- | --- |
| `integrated/` | **推荐**：二合一集成版源码、构建脚本与控制台透明图标 |
| `hdr-direct/` | 独立 DXGI 1.5 原生 HDR 静默直截版（仅 PNG / PNG + JXR） |
| `src/` | 经典单模式工具集源码（自由截图、Win+PrtSc、Win+Alt+PrtSc、GDI 直截等） |
| `docs/` | 详细中文使用说明与实战技巧 |

## 界面预览 / 宏键图标

![QuickShot 配置界面](./docs/screenshots/ui-config.png)

<p align="left">
  <img src="./hdr-direct/HDR截屏图标_透明背景.png" width="72" alt="HDR Icon" />
  <img src="./hdr-direct/HDR截屏图标_剪刀极简版.png" width="72" alt="HDR Scissor Icon" />
</p>

## 快速使用

1. 前往 **[Releases](https://github.com/chinesechenyu/QuickShot/releases)** 下载编译好的 `.exe` 工具包。
2. 推荐绑定 **`一键截屏.exe`** 到你的控制台宏键，并通过 **`一键截屏配置.exe`** 选择模式、输出目录、OSD 浮窗和提示音。
3. 详见 [中文使用指南](./docs/GUIDE.zh-CN.md) 与 [集成版说明](./docs/INTEGRATED.zh-CN.md)。

## 从源码编译

无需安装 Visual Studio，在 Windows PowerShell 中运行对应目录下的 `build.ps1`（使用系统自带 .NET `csc.exe`）：

```powershell
# 编译集成版
powershell -ExecutionPolicy Bypass -File .\integrated\build.ps1

# 编译 HDR 静默直截版
powershell -ExecutionPolicy Bypass -File .\hdr-direct\build.ps1

# 编译经典多模式版
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
```

## 安全与免责声明

- 所有 `.exe` 均由本仓库公开源码直接编译，零第三方依赖、零联网行为。
- 由于部分经典模式使用了硬件扫描码模拟按键，个别杀毒软件可能会出现误报，你也可以随时自行通过 `build.ps1` 编译使用。

## License

[MIT License](./LICENSE)
