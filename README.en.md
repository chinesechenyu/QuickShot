# QuickShot (One-Click Screenshot & HDR Direct Capture)

**[中文](./README.md) | [English](./README.en.md)**

![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4?logo=windows)
![Language](https://img.shields.io/badge/Language-C%23%20%7C%20DXGI%201.5-239120)
![License](https://img.shields.io/badge/License-MIT-green)
![Release](https://img.shields.io/github/v/release/chinesechenyu/QuickShot)

A lightweight, portable Windows screenshot toolkit built for **HDR displays, multi-monitor setups, games (including anti-cheat titles), and macro decks (Stream Deck / Ulanzi Studio, etc.)**.

---

## Highlights

- **Zero background footprint**: Pure WinGUI subsystem (no console flash, no focus steal). Exits immediately after capture — 0% CPU and 0 MB RAM when idle.
- **Native HDR direct capture**: Uses **DXGI 1.5 (`DuplicateOutput1`)** to grab the GPU framebuffer directly without simulated keystrokes. Automatically tone-maps using Windows' SDR content brightness slider and optionally saves both natural-looking `.png` and **16-bit true HDR `.jxr`** files.
- **UIPI / anti-cheat friendly**: Combines `ms-screenclip:` protocol launch and keyless GDI/DXGI capture to bypass virtual-key blocking.
- **All-in-one integrated edition**: Bind a single macro key (`一键截屏.exe`) and customize 8 capture modes, OSD notifications, and shutter sounds via a clean Fluent UI.

## Repository Structure

| Folder | Description |
| --- | --- |
| `integrated/` | **Recommended**: Unified one-key edition source, build script, and transparent macro icons |
| `hdr-direct/` | Standalone DXGI 1.5 HDR silent capture (PNG only / PNG + JXR) |
| `src/` | Classic single-mode utilities (Snipping Tool protocol, Win+PrtSc, Game Bar HDR, GDI capture, CLI) |
| `docs/` | Detailed Chinese usage guides |

## UI Preview & Macro Icons

![QuickShot Config UI](./docs/screenshots/ui-config.png)

<p align="left">
  <img src="./hdr-direct/HDR截屏图标_透明背景.png" width="72" alt="HDR Icon" />
  <img src="./hdr-direct/HDR截屏图标_剪刀极简版.png" width="72" alt="HDR Scissor Icon" />
</p>

## Quick Start

1. Download the prebuilt binaries from **[Releases](https://github.com/chinesechenyu/QuickShot/releases)**.
2. Recommended: bind **`一键截屏.exe`** to your macro key and configure modes/paths/OSD in **`一键截屏配置.exe`**.

## Build from Source

No Visual Studio required. Uses the built-in Windows .NET compiler via PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\integrated\build.ps1
powershell -ExecutionPolicy Bypass -File .\hdr-direct\build.ps1
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
```

## Notes

- Zero network access, zero third-party DLLs. Some classic modes emit hardware scan codes and may occasionally trigger false positives in strict antivirus tools — you can always rebuild directly from source.

## License

[MIT License](./LICENSE)
