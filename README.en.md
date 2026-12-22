# SunTheme — Daylight Rhythm

[简体中文](README.md) | English

A tiny Windows utility that writes your daily light/dark switching rule into **Windows Task Scheduler** once. After that, close and delete `SunTheme.exe`; Windows does the switching on its own. There is no SunTheme process left running in the background. When you want to change it back, run any fresh copy of `SunTheme.exe`.

![SunTheme with the sunrise/sunset schedule installed](docs/screenshot-solar.png)

## What it does

- **Sunrise & sunset mode**: light during local daytime (sunrise ≤ now < sunset), dark otherwise. Sunrise and sunset are recalculated for each day, not fixed times.
- **Custom hours mode**: set your own daily "Light hours start" and "Light hours end"; the time in between is light and the rest is dark. If the end is earlier than the start, the window wraps overnight (for example 22:00 → 06:00). Equal start and end times are rejected with a clear message.
- **Use it once, then delete it**: after you click **Install Windows schedule**, the job belongs to Windows. There is no tray icon, no daemon, no SunTheme startup entry, and no background process.
- **Restore any time**: run a fresh copy of `SunTheme.exe` and choose either **Restore original** (the exact light/dark values from before your first installation) or **Windows default light**. Both remove SunTheme's Windows task, runner script and state.
- **Chinese and English interface**: Chinese is the default. A simple `中文 | EN` toggle in the top-right corner switches the whole interface; the choice is remembered.
- **Key facts are written directly in the UI**: a fixed card below the main button explains what happens if the PC is off at switch time, and that the app can be deleted with no background performance cost.

![SunTheme in custom-hours mode](docs/screenshot-custom.png)

## How to use

**Requirements**: 64-bit Windows 10 or 11 with the built-in .NET Framework 4.8 and Windows PowerShell 5.1. No administrator rights, installer or extra dependencies are needed.

1. Put `SunTheme.exe` in any folder and double-click it.
2. Pick a mode:
   - **Sunrise & sunset**: on first use it estimates your city from your IP address and shows today's sunrise, sunset and the next switch. If the guess is wrong, click **Change** and pick one of 53 built-in cities or enter latitude/longitude. While location lookup is in progress you can click **Choose manually**.
   - **Custom hours**: set when light hours start and end with the two time pickers.
3. Click **Install Windows schedule**. The current look is applied once immediately and the future rule is handed to Windows.
4. When you see the green confirmation "Windows schedule installed · You can now close and delete this app", close the window. **You can now delete `SunTheme.exe` (and the whole download folder)**. Windows continues to switch automatically.
5. To stop or revert, open a newly downloaded copy of `SunTheme.exe`. It recognises the installed schedule and offers:
   - **Restore original**: removes the schedule and restores the exact app/system values from before your first installation. Values that did not exist originally are removed again.
   - **Windows default light**: removes the schedule and sets both app and system appearance to Windows' default light mode.

> The executable is not code-signed. If SmartScreen appears on first launch, check the source and choose "More info → Run anyway".

## Interface languages

Chinese is used on a fresh profile. The `中文 | EN` switch in the top-right corner changes the whole interface: buttons, hints, messages, the location dialog, preview labels and validation text. The preference is stored in `HKCU\Software\SunTheme.UI` and reused next time.

![English interface](docs/screenshot-english.png)

## Why it keeps switching after the app is deleted

Windows does not natively offer a "switch my theme at sunrise/sunset" setting. SunTheme implements this through **Task Scheduler**, a built-in Windows component. After installation there are only:

- **One per-user scheduled task**, stored in the Task Scheduler Library root:
  - Sunrise/sunset mode: `SunTheme.Solar.<current user SID>`, with an "at logon" trigger and a one-shot trigger for the next sunrise or sunset. Each run calculates the following boundary and updates its own trigger.
  - Custom hours mode: `SunTheme.Custom.<current user SID>`, with an "at logon" trigger and two daily triggers at the start and end of the light window.
- **One small script called only by Task Scheduler**: `%LOCALAPPDATA%\SunTheme\runner-solar-….ps1` or `runner-custom-….ps1`. It contains the current mode's parameters and logic, and does not reference `SunTheme.exe`.
- **A small amount of state**: `HKCU\Software\SunTheme`, holding the mode, location or hours, the original appearance backup, and the runner's last result.

The task runs as the current user with the least-privileged interactive token. No administrator password is stored. At a switch moment Task Scheduler starts the built-in Windows PowerShell for about 1–2 seconds to update two Registry values and broadcast the theme-change notification, then exits. **`SunTheme.exe` is not involved and can already be deleted.**

This is not a resident background app: there is no tray icon, service, startup entry for SunTheme.exe, or polling loop. The runner script is part of the installed rule; it runs only during those brief Task Scheduler launches and is deleted when you restore. If you manually delete the scripts in `%LOCALAPPDATA%\SunTheme`, the schedule stops working until you run `SunTheme.exe` again.

## Reliability and limits

- **If the PC is off or the user is not signed in at switch time**: the task does not run then. After the next start and sign-in, the logon trigger runs, recalculates "which mode fits now", and sets light or dark accordingly. It does not replay old missed states one after another. For sleep/hibernate, Task Scheduler's `StartWhenAvailable` setting catches up as soon as possible. Failed runs are retried up to three times, one minute apart.
- Each user has independent themes, tasks and state. Tasks run only while that user is signed in; appearance switches have no meaning before sign-in, and the logon trigger calibrates it on the next sign-in.
- Switching uses `AppsUseLightTheme` and `SystemUsesLightTheme` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize`, then broadcasts `WM_SETTINGCHANGE` / `ImmersiveColorSet`. Start, taskbar and apps that follow the system theme refresh. A few apps with their own independent theme settings may not follow. Wallpaper, accent colour and lock screen are not changed.
- Auto-location only happens when a location is needed. It tries ipapi.co, get.geojs.io and ipwho.is HTTPS JSON endpoints and keeps only a coarse city and coordinates. A result whose timezone differs from this PC by more than 90 minutes is rejected. Manual city selection and custom-hours mode do not need geo-location.
- If an organisation's policy or security software blocks Task Scheduler/PowerShell, the schedule cannot operate and the app reports the error during installation.
- During polar day the schedule stays light; during polar night it stays dark. Near transitions it re-checks at local midnight.

## Mode details

### Sunrise & sunset

- Uses the same equations as NOAA's solar position calculations (sunrise/sunset with the sun's centre 0.833° below the horizon, including refraction). Tested results are within about ten seconds of public reference data.
- Uses the **local time zone of the PC**.
- Applies once at installation, then switches to light at sunrise and dark at sunset every day.

### Custom hours

- Light between "Light hours start" and "Light hours end"; dark otherwise.
- If the end is earlier than the start, the window wraps overnight. `22:00 → 06:00` means light from 22:00 until 06:00 next morning, dark the rest of the day.
- Equal times are invalid; the UI explains the problem and disables installation.
- After changing mode, hours or location while a schedule is installed, the UI says the changes are not applied yet. Clicking **Update Windows schedule** replaces the old plan and removes the other mode's task and old runner files.

## Restore and remove completely

| Button | Behaviour |
| --- | --- |
| **Restore original** | Available only when a backup from the first installation exists. Removes SunTheme's task and script, and restores `AppsUseLightTheme` / `SystemUsesLightTheme` to their exact values from before installation (missing values become missing again; mixed app/system values are restored individually). |
| **Windows default light** | Available at any time. If a task is installed, removes SunTheme's task and script, then sets both values to `1` (Windows' default light appearance). |

After a restore, `HKCU\Software\SunTheme`, the task in Task Scheduler and the `%LOCALAPPDATA%\SunTheme` runner scripts are removed, so Windows no longer changes the theme automatically. Delete `SunTheme.exe` afterwards to remove the last file.

If you delete only `SunTheme.exe` but leave the schedule installed, a newly downloaded copy will recognise the existing task and state.

## Data and privacy

- `HKCU\Software\SunTheme`: mode, location or hours, original backup values, plus `LastRun` / `LastResult` / `NextRun` diagnostics written by the runner (removed on restore).
- `HKCU\Software\SunTheme.UI`: stores only the interface language (Chinese / English). It is not part of the schedule and remains after restore; you can delete it manually.
- `%LOCALAPPDATA%\SunTheme\runner-*.ps1`: the Task Scheduler runner script; readable plain text, pure ASCII, no personal data beyond the chosen coordinates or hours and the task name.
- No telemetry, accounts, uploads or background network connections. Only an automatic location lookup sends your IP to the public geo-location endpoints listed above; after that, switching happens entirely on this PC.

## Verification and building from source

The latest build was verified with 74 logic/scheduler/language checks, 47 off-screen real-window state and rendering checks (including the English UI and the location dialog), and 13 real-exe smoke checks covering install, exit, deleting the portable exe, Task Scheduler running the runner, and a fresh exe restoring the original settings. Earlier real process-level and real-clock tests on the same scheduling core add 43 checks, bringing the cumulative total to 177 passing checks. The real-clock test observed Windows switching to light at 08:19:01 and back to dark at 08:20:01 with no SunTheme process running.

All temporary themes, scheduled tasks, state keys and runner files used by tests were cleaned up; test scripts are not part of this repository.

Build with the C# compiler bundled with .NET Framework 4.x (no SDK or administrator rights required):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

- `src/`: C# 5 compatible source, including `RunnerScript.ps1` as an embedded resource;
- `assets/SunTheme.ico`, `assets/SunTheme-preview.png` and `tools/make_icon.py`: icon and generator;
- `docs/`: interface screenshots;
- `build.ps1`: invokes `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, embeds icon, manifest and runner template, produces `SunTheme.exe`.

---

Current build: `SunTheme.exe` · v1.0.0.0 · 224,256 bytes  
SHA-256: `2B18D7FC4DB0510CBEC9E96402B569032713F6889AF5AE96839CFFAE325D1E4C`
