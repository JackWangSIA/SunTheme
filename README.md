# SunTheme · 日光节律

简体中文 | [English](README.en.md)

**设好一次，就能删掉的 Windows 自动切换浅色 / 深色小工具。**

SunTheme 是一个约 224 KB 的绿色软件。它把你每天的浅色 / 深色切换规则交给 Windows 自带的「任务计划程序」：以后到点由 Windows 完成切换，不需要开着 SunTheme，也没有后台常驻程序。

**[下载 SunTheme v1.0.0（Windows x64，ZIP）](https://github.com/JackWangSIA/SunTheme/releases/download/v1.0.0/SunTheme-v1.0.0-win-x64.zip)**  
[Release 页面](https://github.com/JackWangSIA/SunTheme/releases/latest)

![SunTheme 已写入系统定时任务](docs/screenshot-solar.png)

## 它能做什么

- **跟着日出日落**：白天浅色，晚上深色，每天按当地日出日落重新计算。
- **也可以自己定时间**：比如每天 07:00–22:00 用浅色，其他时间深色；结束时间比起始早表示跨夜。
- **到点没开机？不用管**：下次开机并登录后，会自动切到当时该用的浅色或深色。
- **用一次就能删掉**：没有后台常驻程序，不占电脑性能，也不会拖慢电脑。
- **随时改回来**：重新打开软件，一键恢复原设置或 Windows 默认浅色。
- **中英文界面**：默认中文，右上角 `中文 | EN` 一键切换。

![SunTheme 自定义时段模式](docs/screenshot-custom.png)

## 三步使用

1. 下载 ZIP 并解压（里面有 `SunTheme.exe` 和使用说明），双击 `SunTheme.exe`。无需安装，支持 Windows 10 / 11 64 位。
2. 选择 **日出日落**（位置不对点「更改」）或 **自定义时段**（设置浅色开始 / 结束时间）。
3. 点击 **写入系统定时任务**。看到「现在可以关闭并删除本程序」的提示后即可退出；之后整个 `SunTheme.exe` 都可以删除。

> 软件没有数字签名。首次运行如遇 SmartScreen 提示，确认来源后点“更多信息 → 仍要运行”。

## 为什么删掉软件也能继续切换？

Windows 本身没有“日出日落自动切换主题”的设置，SunTheme 把规则写进了 Windows 自带的 **任务计划程序**：

- 系统里会保留一条 `SunTheme.Solar.<用户SID>` 或 `SunTheme.Custom.<用户SID>` 的计划任务；
- 加上一个只在该切换时被 Windows 临时调用的脚本：`%LOCALAPPDATA%\SunTheme\runner-*.ps1`；
- 切换时由系统自带 PowerShell 运行约 1–2 秒，改好浅色 / 深色后立即退出。

所以它不是后台守候程序：没有托盘、没有服务、没有自启动的 SunTheme.exe，也没有一直在跑的循环。脚本和任务属于“写进系统的规则”；想彻底清除时，软件里的恢复按钮会把它们一起删掉。请不要在保留定时切换时手动删除 `%LOCALAPPDATA%\SunTheme` 里的脚本。

## 到点电脑没开，会补切吗？

会，但不是补切旧状态。

如果到点时电脑关机、休眠或未登录，任务不会在当时执行。**下次开机并登录后**，Windows 会补跑该任务，SunTheme 按“现在”的时间判断：

- 现在处于浅色时段 → 切浅色；
- 现在处于深色时段 → 切深色。

不会顺着把之前错过的浅色、深色再逐一执行一遍。电脑只是睡眠的话，任务也设置了在系统可用时尽快补做。

## 怎么改回来或卸载？

重新运行任意一份新的 `SunTheme.exe`，它会认出已安装的计划：

- **恢复原设置**：把应用和系统外观还原为第一次写入前的值，并移除 SunTheme 的任务、脚本和状态。
- **改为 Windows 默认浅色**：把两者都设为 Windows 默认浅色，并移除 SunTheme 的任务、脚本和状态。

这两个按钮都会真正停止自动切换。完成后再删除 `SunTheme.exe` 即可完全卸载。若只删 exe、保留了计划，下次运行新副本仍能识别并恢复。

## 中英文切换

默认中文。窗口右上角有 `中文 | EN` 二选一按钮，切换后按钮、提示、位置选择窗口和预览文字都会跟着变；选择会记住，下次打开沿用。

## 位置、数据和隐私

- 只有需要自动定位时才会联网：依次尝试 ipapi.co、get.geojs.io、ipwho.is 获取大致城市。位置不对可手动选择（内置 53 个城市，或输入经纬度）；手动选好后不再需要定位。
- `HKCU\Software\SunTheme`：保存所选模式、坐标 / 时段、首次写入前的外观备份，以及上次运行结果；恢复时删除。
- `HKCU\Software\SunTheme.UI`：只记住界面语言（中文 / English），不是定时规则。
- 没有账号、遥测或上传；切换完全在本机完成。
- 本工具只改 Windows 的“应用 / 系统”浅色深色值，不修改壁纸、强调色或锁屏。少数有独立主题设置的软件可能不会跟随。

## 从源码构建

需要 Windows 自带的 .NET Framework 4.x `csc.exe`；无需安装 SDK，也无需管理员权限。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

- `src/`：C# 5 兼容源码与 `RunnerScript.ps1` 模板
- `assets/`、`tools/make_icon.py`：图标及生成脚本
- `build.ps1`：编译出单个 `SunTheme.exe`（嵌入图标、清单、Runner 模板）

已完成的自动验证包括逻辑与调度检查、中英文界面状态与截图测试、真实 exe 安装 → 删除副本 exe → 系统任务运行 → 新 exe 恢复流程，以及真实时钟自动切换测试（无 SunTheme 进程时按点切浅色 / 深色）。测试用的临时任务、注册表状态和脚本均已清理。

---

当前版本：`v1.0.0` · `SunTheme.exe` 224,256 字节  
SHA-256：`2B18D7FC4DB0510CBEC9E96402B569032713F6889AF5AE96839CFFAE325D1E4C`
