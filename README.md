<div align="center">

<img src="docs/logo.png" width="280" alt="ColorAssist logo"/>

# ColorAssist

**A lightweight, full-screen color-blindness filter for Windows (protanopia & deuteranopia) that lives in your system tray.**

[![Release](https://img.shields.io/github/v/release/exexeon/ColorAssist?style=flat-square)](https://github.com/exexeon/ColorAssist/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/exexeon/ColorAssist/total?style=flat-square)](https://github.com/exexeon/ColorAssist/releases)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?style=flat-square&logo=windows)
![Size](https://img.shields.io/badge/size-~100%20KB-success?style=flat-square)
[![License](https://img.shields.io/github/license/exexeon/ColorAssist?style=flat-square)](LICENSE)

[**⬇ Download ColorAssist.exe**](https://github.com/exexeon/ColorAssist/releases/latest/download/ColorAssist.exe)

</div>

---

ColorAssist helps people with **protanopia** (red-blind) and **deuteranopia** (green-blind) tell
colors apart. These are the two most common types of color blindness, together affecting about 1 in 12 men.
It uses **daltonization**: it takes the red/green color information you can't see and moves it into
channels you *can* see. The whole screen is filtered: every app, game, video and website.

It uses the **Windows Magnification API**, the same mechanism as Windows' built-in color filters,
so it's GPU-accelerated, has no noticeable performance cost, and needs no drivers or admin rights.

<div align="center">
<img src="docs/screenshots/before-after-protanopia.png" alt="Protanopia before and after" width="860"/>
<img src="docs/screenshots/before-after-deuteranopia.png" alt="Deuteranopia before and after" width="860"/>
<br/><sub>Reds and pinks that look grey or muddy become distinct, bright colors. Comparisons are computed with the app's real filter math.</sub>
</div>

## ✨ Features

| | |
|---|---|
| 🧬 **Protanopia & Deuteranopia** | Pick your type from the tray menu. Every mode adapts to it |
| 🎯 **Color correction** | iPhone-style red/green correction filter, applied to the whole screen |
| 💗 **Pink Pop mode** | Turns pinks and reds into vivid purple-blue so they're easy to spot |
| 🎛 **Advanced mode** | Live sliders for strength, red→green, red→blue and red brightness, with test swatches |
| 💾 **Custom presets** | Save your own presets in a dropdown; delete the ones you made (built-ins are protected) |
| 👀 **Simulate mode** | Shows others what you see |
| ⌨ **Global hotkey** | `Ctrl + Alt + F` toggles the filter from anywhere. Left-clicking the tray icon also toggles it |
| 🔆 **Clear tray status** | Full-color icon when on, grey icon with a red slash when off |
| 🚀 **Launch on startup** | One click in the tray menu |
| 🔎 **Windows Search** | Adds itself to the Start menu, so you can just type *ColorAssist* |
| 🪶 **Tiny & portable** | A single ~100 KB `.exe`. No installer, no admin, no telemetry |

## 📸 Screenshots

<table>
<tr>
<td width="50%"><img src="docs/screenshots/tray-menu.png" alt="Tray menu"/><br/><b>Tray menu:</b> color-blindness type, modes, intensity and more</td>
<td width="50%"><img src="docs/screenshots/presets.png" alt="Advanced mode with presets"/><br/><b>Advanced mode:</b> fine-tune live, save and load presets</td>
</tr>
<tr>
<td><img src="docs/screenshots/tray-icons.png" alt="Tray icons"/><br/><b>Tray icon:</b> on vs off at a glance</td>
<td><img src="docs/screenshots/about.png" alt="About"/><br/><b>About</b></td>
</tr>
</table>

## 📥 Installation

1. Download **[ColorAssist.exe](https://github.com/exexeon/ColorAssist/releases/latest/download/ColorAssist.exe)** from the [latest release](https://github.com/exexeon/ColorAssist/releases/latest).
2. Move it somewhere permanent, e.g. `C:\Program Files\ColorAssist\` or `Documents\Apps\`.
3. Double-click it. The filter turns on and the icon appears in the system tray (check the `^` overflow area).
4. *(Optional)* Right-click the tray icon → **Launch on startup**.

> On the first run, ColorAssist adds a Start-menu shortcut, so it shows up in Windows Search.
> You can turn this off from the tray menu.

> **SmartScreen warning?** The exe isn't code-signed yet, so Windows may show *"Windows protected your PC"*.
> Click **More info → Run anyway**. The full source is in this repo, and you can build it yourself (see below).

**Requirements:** Windows 10 or 11 (.NET Framework 4.x, which comes with Windows).

## 🕹 Usage

| Action | How |
|---|---|
| Toggle filter | Left-click the tray icon, or `Ctrl + Alt + F` |
| Choose protanopia / deuteranopia | Right-click → **Color blindness type** |
| Change mode / intensity | Right-click the tray icon → **Mode** / **Intensity** |
| Fine-tune | Right-click → **Advanced mode...** |
| Save a preset | Advanced mode → **Save as...** |
| Delete a preset | Select it in the dropdown → **Delete** (only for presets you created) |
| Compare with the original | Hold **Hold to compare** in Advanced mode |
| Quit (restores normal colors) | Right-click → **Exit** |

Settings and presets are stored in `%APPDATA%\ColorAssist\`.

## 🔬 How it works

1. **Simulate** what you see using the Machado et al. (2009) protanopia or deuteranopia matrix `S`.
2. **Compute the error**: the information lost, `in − S·in`.
3. **Redistribute** that error into visible channels with a routing matrix `E`:
   `out = in + k · E · (in − S·in)`.
4. The resulting 3×3 matrix is applied to the whole screen with `MagSetFullscreenColorEffect`.

The Advanced-mode sliders edit `k` (strength) and the entries of `E` directly.

## 🛠 Build from source

No Visual Studio needed. The C# compiler that ships with Windows is enough:

```powershell
# optional: regenerate the logo + icon
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe -nologo make-icon.cs; .\make-icon.exe docs\logo.png ColorAssist.ico

C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe -nologo -target:winexe -optimize `
  -r:Microsoft.CSharp.dll -win32icon:ColorAssist.ico -resource:ColorAssist.ico,ColorAssist.ico `
  -out:ColorAssist.exe ColorAssist.cs
```

## 🤝 Contributing

Issues and pull requests are welcome, for example tritanopia support.

## 📄 License

[MIT](LICENSE) © Ahmed Asker

<div align="center">
<sub>Made with ❤ by <a href="https://github.com/exexeon">Ahmed Asker</a></sub>
</div>
