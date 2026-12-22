# SunTheme — Daylight Rhythm

[简体中文](README.md) | English

**A tiny Windows utility you set up once — then delete.**

SunTheme is a portable 224 KB app that hands your daily light/dark switching rule to Windows' built-in **Task Scheduler**. After setup, Windows changes the theme at the right times without SunTheme running in the background.

**[Download SunTheme v1.0.0 (Windows x64, ZIP)](https://github.com/JackWangSIA/SunTheme/releases/download/v1.0.0/SunTheme-v1.0.0-win-x64.zip)**  
[Releases page](https://github.com/JackWangSIA/SunTheme/releases/latest)

![SunTheme English interface with the schedule installed](docs/screenshot-english.png)

## What it does

- **Follow sunrise and sunset**: light during local daytime, dark at night; sunrise and sunset are recalculated for each day.
- **Or set your own hours**: for example, light from 07:00 to 22:00 and dark otherwise. An end time earlier than the start wraps overnight.
- **PC off at switch time? No problem.** After you next turn it on and sign in, Windows sets the light or dark mode that fits that moment.
- **Use it once, then delete it**: no background app, no tray icon, no service and no ongoing performance cost.
- **Change your mind anytime**: reopen the app and restore your original settings or Windows' default light mode in one click.
- **Chinese and English interface**: Chinese by default; use the `中文 | EN` toggle in the top-right corner.

![SunTheme English interface in custom-hours mode](docs/screenshot-english-custom.png)

## Quick start

1. Download the ZIP and unzip it (it contains `SunTheme.exe` plus a short guide). Double-click `SunTheme.exe`. No installation is needed; Windows 10/11 64-bit is supported.
2. Choose **Sunrise & sunset** (click **Change** if the estimated location is wrong) or **Custom hours** (set when light hours start and end).
3. Click **Install Windows schedule**. When you see the confirmation, close the window; you can then delete `SunTheme.exe` and its folder.

> The executable is not code-signed. If SmartScreen appears on the first launch, check the source and click "More info → Run anyway".

## Why does it keep switching after I delete the app?

Windows has no native "switch my theme at sunrise and sunset" setting. SunTheme writes the rule into Windows' built-in **Task Scheduler**:

- One per-user task stays in Task Scheduler: `SunTheme.Solar.<user SID>` or `SunTheme.Custom.<user SID>`.
- One small runner script stays at `%LOCALAPPDATA%\SunTheme\runner-*.ps1` and is launched only when a switch is due.
- At a switch moment Windows starts its built-in PowerShell for about 1–2 seconds, updates the light/dark values, and exits.

So there is no always-on app: no tray icon, no service, no SunTheme startup entry and no polling loop. The task and script are the rule you installed; the restore buttons in the app remove both. Do not delete the scripts under `%LOCALAPPDATA%\SunTheme` while you still want scheduled switching.

## If the PC is off at switch time

The task cannot run while the PC is off. **After you next turn it on and sign in**, Windows runs the missed task and SunTheme checks the time *now*:

- inside light hours → switch to light;
- outside light hours → switch to dark.

It does not replay old missed states one by one. For sleep or hibernation, the task is also set to catch up as soon as the system is available again.

## Restore or uninstall

Run any fresh copy of `SunTheme.exe`; it recognises the installed schedule.

- **Restore original** puts the app and system appearance back to the exact values from before your first installation, and removes SunTheme's task, script and state.
- **Windows default light** sets both to Windows' default light mode, and removes SunTheme's task, script and state.

Both truly stop automatic switching. Delete `SunTheme.exe` afterwards to uninstall completely. If you deleted only the exe, a new copy can still recognise and restore the schedule.

## Interface language

Chinese is the default. The `中文 | EN` two-option button in the top-right corner changes the buttons, hints, location dialog and preview text; the choice is remembered for next time.

## Location, data and privacy

- The app goes online only when automatic location is needed. It tries ipapi.co, get.geojs.io and ipwho.is for a coarse city. If the result is wrong, pick one of 53 built-in cities or enter latitude/longitude; after that, no further location lookup is needed.
- `HKCU\Software\SunTheme` stores the selected mode, coordinates or hours, the original appearance backup and the runner's last result. It is removed on restore.
- `HKCU\Software\SunTheme.UI` stores only the interface language (Chinese / English); it is not part of the schedule.
- No account, telemetry or uploads. Switching happens entirely on your PC.
- Only the Windows "app" and "system" light/dark values are changed — not wallpaper, accent colour or lock screen. A few apps with their own theme setting may not follow.

## Build from source

Needs the .NET Framework 4.x `csc.exe` included with Windows; no SDK or administrator rights required.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

- `src/`: C# 5 compatible source and the `RunnerScript.ps1` template
- `assets/`, `tools/make_icon.py`: icon and generator
- `build.ps1`: builds the single `SunTheme.exe` with icon, manifest and runner embedded

Automated checks cover logic and scheduling, Chinese/English UI state and screenshots, a real-exe flow (install → delete the portable exe → run the Task Scheduler runner → restore with a fresh exe), and a real-clock test that changed the theme at the due minute with no SunTheme process running. Temporary tasks, registry state and scripts used by tests were cleaned up.

---

Current release: `v1.0.0` · `SunTheme.exe` 224,256 bytes  
SHA-256: `2B18D7FC4DB0510CBEC9E96402B569032713F6889AF5AE96839CFFAE325D1E4C`
