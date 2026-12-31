# QuickShot (One-Click Screenshot & DXGI 1.5 HDR Direct Capture)

> [!IMPORTANT]
> **⌨️ Global Keyboard Hotkey Binding (v1.1.0 New · Off by Default)**
> No macro deck required! Bind **`Menu / AppsKey`**, `F1–F24`, `Pause`, or any non-alphanumeric single key, plus any `Ctrl / Alt / Shift / Win / Menu + key` combo. **Off by default (0 MB RAM / 0% CPU)** with an instant kill switch; existing macro/CLI usage stays 100% unchanged.
> Settings: Click **全局快捷键** in the sidebar of `一键截屏配置.exe` · CLI: `--hotkey-daemon` / `--hotkey-stop`


**[中文](./README.md) | [English](./README.en.md)**

![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4?logo=windows)
![Language](https://img.shields.io/badge/Language-C%23%20%7C%20DXGI%201.5-239120)
![License](https://img.shields.io/badge/License-MIT-green)
![Release](https://img.shields.io/github/v/release/chinesechenyu/QuickShot)

A lightweight, portable Windows screenshot toolkit built for **HDR displays, multi-monitor setups, games (including anti-cheat titles), and macro decks (Stream Deck / Ulanzi Studio, etc.)**.

> **What it does in 15 seconds:**
> Bind **one single macro key** (一键截屏.exe) and freely switch among **8 capture engines** — zero console flash, zero focus steal, zero background daemon. Solves blown-out HDR screenshots and anti-cheat virtual-key blocking.

---

## UI Preview

![QuickShot Config UI](./docs/screenshots/ui-config.png)

## All 8 Capture Modes Compared

![8 Capture Modes](./docs/screenshots/section1-modes.png)

| # | Mode | Mechanism | Keyless (Anti-Cheat Safe) | HDR Tone-Map | Saves True HDR .jxr | Scope | What Makes It Unique |
| :-: | --- | --- | :-: | :-: | :-: | --- | --- |
| **1** | **HDR Silent Direct · PNG Only** *(Recommended)* | DXGI 1.5 | ✅ | ✅ | ❌ | Cursor monitor | **Best daily HDR mode**: reads GPU framebuffer directly & tone-maps using Windows SDR brightness slider |
| **2** | **HDR Silent Direct · PNG + True HDR** | DXGI 1.5 + WIC | ✅ | ✅ | ✅ | Cursor monitor | **Collector's quality**: same as #1, plus saves a **16-bit true HDR .jxr** when HDR is active |
| **3** | **Snipping Region (Win+Shift+S)** | ms-screenclip: URI | ✅ | System setting | ❌ | Free region | **Most reliable region snip**: bypasses Win-key blocks & UIPI with zero simulated keys |
| **4** | **Xbox Game Bar HDR Capture** | Hardware scan codes | Needs admin | ✅ | ✅ | Active game | **Native Windows gaming flow**: triggers Win+Alt+PrtSc, auto-names files by game into Videos\Captures |
| **5** | **Native Fullscreen Save (Win+PrtSc)** | Hardware scan codes | Needs admin | Washed out in HDR | ❌ | All monitors stitched | **Stock OS habit**: hardware scan codes trigger native fullscreen save |
| **6** | **Plain Fullscreen Clipboard (PrtSc)** | Hardware scan codes | Needs admin | Washed out in HDR | ❌ | All monitors stitched | **No disk clutter**: clipboard-only quick paste |
| **7** | **GDI Fast Silent · Current Monitor** | GDI BitBlt | ✅ | ❌ (SDR only) | ❌ | Cursor monitor | **Fastest SDR mode**: pure Win32 API with zero keystrokes (use #1/#2 when HDR is on) |
| **8** | **GDI Fast Silent · All-Monitor Panorama** | GDI BitBlt | ✅ | ❌ (SDR only) | ❌ | All monitors stitched | **Instant panorama**: captures and stitches all displays without keystrokes |

---

## Save Path, Clipboard & One-Key Binding

![Save and Macro Binding](./docs/screenshots/section2-save-macro.png)

- **Output directory**: Pick any folder, reset to default, or open it in one click.
- **Auto-copy to clipboard**: Saves to disk and copies to clipboard simultaneously for instant Ctrl+V.
- **Single-exe macro binding**: Bind only 一键截屏.exe on your deck and switch modes anytime in the UI.
- **Sidebar pages**: Configure secondary-screen OSD placement and built-in/custom shutter sounds.

## Macro Icons

<p align="left">
  <img src="./hdr-direct/HDR截屏图标_透明背景.png" width="76" alt="HDR Icon" />
  <img src="./hdr-direct/HDR截屏图标_剪刀极简版.png" width="76" alt="HDR Scissor Icon" />
</p>

## Download & Build

Download prebuilt binaries from **[Releases](https://github.com/chinesechenyu/QuickShot/releases)**, or compile from source with PowerShell:

`powershell
powershell -ExecutionPolicy Bypass -File .\integrated\build.ps1
powershell -ExecutionPolicy Bypass -File .\hdr-direct\build.ps1
powershell -ExecutionPolicy Bypass -File .\src\build.ps1
`

## License

[MIT License](./LICENSE)

---

## ⌨️ Optional Global Hotkey Binding (New · Off by Default)

For users **without a macro deck or hardware console**, this release adds an **optional global hotkey binding** feature:

- **Off by default · Zero background footprint**: When disabled, **no resident process runs and no system hook is installed (0 MB RAM / 0% CPU)**. Existing macro/CLI usage remains **100% unchanged**.
- **Instant kill switch**: Uncheck and click **Save & Apply** in settings (or run `--hotkey-stop`) to immediately stop the listener and remove any auto-start entry.
- **Ultra-lightweight & event-driven**: Uses a native Win32 `WH_KEYBOARD_LL` hook with a blocking message loop (**0.0% idle CPU**, minimal memory).
- **Flexible key rules**:
  - **Single key**: Allows every key **except** bare letters (`A–Z`) and digits (`0–9`) — e.g. **Menu (`AppsKey`)**, `F1–F24`, `Pause`, `ScrollLock`, `Insert/Delete/Home/End/PageUp/PageDown`, arrows, punctuation, etc.
  - **Key combos**: With any modifier (`Ctrl` / `Alt` / `Shift` / `Win` / `Menu`), **all keys including letters and digits are allowed** (e.g. `Menu + Q`, `Ctrl + Alt + 1`).
- **Smart `Menu (AppsKey)` handling**: Works both as a standalone trigger (fires on release without popping up the context menu) and as a custom modifier prefix.
- **Optional auto-start**: Only active while hotkey listening is enabled; automatically cleaned up when disabled.

> **CLI flags**: `--hotkey-daemon` (start lightweight listener) / `--hotkey-stop` (stop listener & remove auto-start).

> **Settings entry**: Click **全局快捷键 (Global Hotkey)** in the sidebar of `一键截屏配置.exe`.

> **Latest version**: `v1.1.0`
