# SunTheme — Daylight Rhythm

[简体中文](README.md) | English

**A tiny Windows utility you set up once — then delete.**

SunTheme is a portable 286 KB app that hands your daily light/dark switching rule to Windows' built-in **Task Scheduler**. After setup, Windows changes the theme at the right times; by default there is no background app or SunTheme process left running.

Want every display to follow the daylight too? Turn on the optional **All-display rhythm**: it adjusts brightness, contrast and Windows Night Light. That optional feature keeps a lightweight background adjuster which checks every 8 seconds; it is removed when you turn the feature off.

**[Download SunTheme v1.1.0 (Windows x64, ZIP)](https://github.com/JackWangSIA/SunTheme/releases/download/v1.1.0/SunTheme-v1.1.0-win-x64.zip)**  
[Releases page](https://github.com/JackWangSIA/SunTheme/releases/latest)

![SunTheme English interface with the schedule installed](docs/screenshot-english.png)

## What it does

- **Follow sunrise and sunset**: light during local daytime, dark at night; sunrise and sunset are recalculated for each day.
- **Or set your own hours**: for example, light from 07:00 to 22:00 and dark otherwise. An end time earlier than the start wraps overnight.
- **PC off at switch time? No problem.** After you next turn it on and sign in, Windows sets the light or dark mode that fits that moment.
- **Use it once, then delete it (default)**: with All-display rhythm off, there is no background app, no tray icon, no service and no ongoing performance cost.
- **Optional: All-display rhythm**: in sunrise/sunset mode, every monitor with DDC/CI support follows the sun in brightness, contrast and Windows Night Light.
- **Change your mind anytime**: reopen the app and restore your original settings or Windows' default light mode in one click.
- **Chinese and English interface**: Chinese by default; use the `中文 | EN` toggle in the top-right corner.

![SunTheme English interface in custom-hours mode](docs/screenshot-english-custom.png)

## Quick start

1. Download the ZIP and unzip it (it contains `SunTheme.exe` plus a short guide). Double-click `SunTheme.exe`. No installation is needed; Windows 10/11 64-bit is supported.
2. Choose **Sunrise & sunset** (click **Change** if the estimated location is wrong) or **Custom hours** (set when light hours start and end). To adjust displays, turn on **All-display rhythm** in Sunrise & sunset mode.
3. Click **Install Windows schedule** and close the window when you see the confirmation. With the optional rhythm off, you can then delete `SunTheme.exe`; with it on, the original exe can still be deleted, and Windows keeps a copy of the lightweight adjuster at `%LOCALAPPDATA%\SunTheme\ambient-host.exe` until you turn the feature off.

> The executable is not code-signed. If SmartScreen appears on the first launch, check the source and click "More info → Run anyway".

## Optional: All-display rhythm

![All-display rhythm in the English interface](docs/screenshot-english-ambient.png)

Turn this on in **Sunrise & sunset** mode, then click **Install Windows schedule**. It applies the following table to every monitor that supports DDC/CI; **R = local sunrise, S = local sunset**.

| Stage | Relative time | Brightness (all displays) | Windows Night Light | Windows theme | Contrast |
| --- | --- | --- | --- | --- | --- |
| Daytime | R+60min ～ S−90min | 60% | Off (neutral 6500K) | Light | 75 |
| Evening | S−90min ～ S | 60% → 45% | From S−60min: 6500K → 5000K | Light (until sunset) | 75 |
| Dusk | S ～ S+60min | 45% → 35% | 5000K → 3800K | Dark (switches at sunset) | 75 |
| Night | S+60min ～ R−60min | 35% (minimum 30%) | Stays at 3800K | Dark | 75 |
| Dawn | R−60min ～ R | 35% → 50% | 3800K → 5200K | Dark (until sunrise) | 75 |
| Morning | R ～ R+60min | 50% → 60% | 5200K → Off | Light (switches at sunrise) | 75 |

- Uses Windows' built-in Night Light. The night target is 3800K (about 51% strength); the target never goes below 3800K, and going below 3000K is not recommended.
- Recalculated every 8 seconds and applied linearly; brightness is written as an integer. A 60% → 45% change over 30 minutes moves about 1% every 2 minutes, so it does not jump.
- Nothing is written while the session is locked or the PC is asleep; after unlocking or waking, the current solar target is applied directly, without a slow catch-up.
- Sunrise & sunset mode only; Custom hours still switches the theme only. Each monitor must have DDC/CI enabled, otherwise it is skipped. Windows Night Light must be available and initialized (open it once in Settings → System → Display → Night light if it has never been used).
- Needs a lightweight background adjuster: `%LOCALAPPDATA%\SunTheme\ambient-host.exe` starts at sign-in and checks every 8 seconds. Untick the option and click **Update Windows schedule** to stop and remove it and restore your original brightness, contrast and Night Light; both restore buttons also restore them.
- The all-display rhythm has been tested on Windows 11; Windows 10 may use a different Night Light format.

## Why does it keep switching after I delete the app?

Windows has no native "switch my theme at sunrise and sunset" setting. SunTheme writes the rule into Windows' built-in **Task Scheduler**:

- One per-user task stays in Task Scheduler: `SunTheme.Solar.<user SID>` or `SunTheme.Custom.<user SID>`.
- One small runner script stays at `%LOCALAPPDATA%\SunTheme\runner-*.ps1` and is launched only when a switch is due.
- At a switch moment Windows starts its built-in PowerShell for about 1–2 seconds, updates the light/dark values, and exits.

With the all-display rhythm **off**, there is no always-on app: no tray icon, no service, no SunTheme startup entry and no polling loop. The task and script are the rule you installed; the restore buttons in the app remove both. Do not delete the scripts under `%LOCALAPPDATA%\SunTheme` while you still want scheduled switching.

With the all-display rhythm **on**, two more pieces stay:

- `%LOCALAPPDATA%\SunTheme\ambient-host.exe`: a copy of the lightweight adjuster, started at sign-in by Task Scheduler;
- `SunTheme.Ambient.<user SID>`: its sign-in task.

Turning the all-display feature off or clicking a restore button removes both. Do not delete files under `%LOCALAPPDATA%\SunTheme` while the feature is on.

## If the PC is off at switch time

The task cannot run while the PC is off. **After you next turn it on and sign in**, Windows runs the missed task and SunTheme checks the time *now*:

- inside light hours → switch to light;
- outside light hours → switch to dark.

It does not replay old missed states one by one. For sleep or hibernation, the task is also set to catch up as soon as the system is available again. With All-display rhythm on, the next sign-in also applies brightness, Night Light and theme directly for the current solar position.

## Restore or uninstall

Run any fresh copy of `SunTheme.exe`; it recognises the installed schedule.

- **Restore original** puts the theme, brightness, contrast and Night Light back to the values from before your first installation, and removes SunTheme's tasks, scripts, background adjuster and state.
- **Windows default light** sets the theme to Windows' default light mode, restores brightness, contrast and Night Light, and removes everything SunTheme installed.

Both truly stop automatic switching. Delete `SunTheme.exe` afterwards to uninstall completely. If you deleted only the exe, a new copy can still recognise and restore the schedule.

To turn off only the display rhythm while keeping theme scheduling: in Sunrise & sunset mode untick **All-display rhythm**, then click **Update Windows schedule**.

## Interface language

Chinese is the default. The `中文 | EN` two-option button in the top-right corner changes the buttons, hints, location dialog and preview text; the choice is remembered for next time.

## Location, data and privacy

- The app goes online only when automatic location is needed. It tries ipapi.co, get.geojs.io and ipwho.is for a coarse city. If the result is wrong, pick one of 53 built-in cities or enter latitude/longitude; after that, no further location lookup is needed.
- `HKCU\Software\SunTheme` stores the selected mode, coordinates or hours, and the original theme backup. If All-display rhythm is on, it also stores each monitor's original brightness/contrast and the original Windows Night Light settings and state for restoring. It is removed on restore.
- `HKCU\Software\SunTheme.UI` stores only the interface language (Chinese / English); it is not part of the schedule.
- `%LOCALAPPDATA%\SunTheme` holds the theme runner scripts; with All-display rhythm on it also holds `ambient-host.exe` and the `ambient.log` diagnostic log. Turning the rhythm off removes the adjuster; restoring removes the whole directory.
- While All-display rhythm is on, SunTheme temporarily turns off Windows' own Night Light schedule to avoid a conflict; turning the feature off or restoring writes the original Night Light settings and state back.
- No account, telemetry or uploads. All adjustments happen locally.
- Only the Windows "app" and "system" light/dark values, DDC/CI brightness/contrast on supported monitors, and Windows Night Light are changed — not wallpaper, accent colour or lock screen. A few apps with their own theme setting may not follow.

## Build from source

Needs the .NET Framework 4.x `csc.exe` included with Windows; no SDK or administrator rights required.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

- `src/`: C# 5 compatible source and the `RunnerScript.ps1` template
- `assets/`, `tools/make_icon.py`: icon and generator
- `build.ps1`: builds the single `SunTheme.exe` with icon, manifest and runner embedded

Automated checks cover logic, scheduling, state and the Night Light codec (115); Chinese/English UI state and screenshots (53); a real-display flow that installs temporarily, adjusts every 8 seconds and restores (21); plus the earlier real-exe and real-clock theme regressions. Temporary tasks, registry state, scripts and display settings used by tests were cleaned up, and the real installed schedule was left unchanged.

---

Current release: `v1.1.0` · `SunTheme.exe` 286,208 bytes  
SHA-256: `CECB6C52161BFBE26FEA3E97E44F7376F6690C09BC13692CA285D07CFCEDE754`
