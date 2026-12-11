# TaskbarTint · Windows 10 任务栏调色

给 Windows 10 任务栏换外观的小工具（同类项目：TranslucentTB）。原生 Win32 + WinForms，
单个 exe，不依赖任何运行时之外的组件（目标机自带的 .NET Framework 4.8 即可）。

![设置窗口](docs/settings.png)

A tiny Windows 10 taskbar appearance switcher: normal / opaque / clear / blur / acrylic,
with per-monitor dynamic states, persisted settings and a tray icon. Built with plain Win32
`SetWindowCompositionAttribute` + WinForms. No runtime dependencies, single exe.

## 五种外观

![五种模式对照](docs/modes.png)

| 模式 | 做法 | 语义 |
| --- | --- | --- |
| 正常 | 清空 accent，再发 `WM_DWMCOMPOSITIONCHANGED` 让任务栏重画 | 系统原生样式 |
| 不透明 | `ACCENT_ENABLE_GRADIENT`(1)，alpha 固定 255 | 纯色填充，忽略透明度 |
| 透明 | `ACCENT_ENABLE_TRANSPARENTGRADIENT`(2)，alpha 0 | 完全透出背后内容，不加色调 |
| 模糊 | `ACCENT_ENABLE_BLURBEHIND`(3) | 只做背景虚化（实测该状态忽略色调） |
| 亚克力 | `ACCENT_ENABLE_ACRYLICBLURBEHIND`(4) | 虚化 + 阿尔法着色，alpha 来自「不透明度」 |

色调按 ABGR 打包（低字节是 R）。亚克力的 alpha 不能为 0，程序会自动抬到 1。
「不透明度」只对亚克力生效，切换时滑杆会自动变灰提示。

![任务栏近景](docs/taskbar.png)

## 动态外观

| 触发 | 默认 | 说明 |
| --- | --- | --- |
| 窗口最大化时切换 | 开 → 模糊 | 前台窗口最大化时用指定外观，退出最大化后回到基础外观 |
| 开始菜单打开时切换 | 关 → 模糊 | 开始菜单 / 搜索浮层打开时切换 |
| 开机自动启动 | 关 | 写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |

判定周期 250 ms，按前台窗口所在显示器生效（多屏时各任务栏独立判定）。
任务栏句柄每秒检查一次，Explorer 重启后自动重新应用；另有 3 秒一次的自愈重刷，
避免被其它程序改掉。

## 用法

双击 exe 打开设置窗；点「完成」或右上角 × 是**隐藏到托盘**，不是退出。

托盘图标：左键打开设置窗，右键切外观 / 动态开关 / 开机自启 / 退出。
退出时会恢复系统原生任务栏，配置留在 `%APPDATA%\TaskbarTint\config.json`。

命令行：

```
TaskbarTint.exe --background      # 只进托盘，不弹窗（开机自启建议用这个）
TaskbarTint.exe --show            # 唤出已有实例的设置窗
TaskbarTint.exe --set 亚克力      # 直接切模式：正常/不透明/透明/模糊/亚克力
TaskbarTint.exe --reset           # 恢复系统原生外观（程序继续运行）
TaskbarTint.exe --export-icon x.ico   # 导出内置图标（构建用）
```

日志在 `%APPDATA%\TaskbarTint\taskbar.log`，超过 256 KB 自动重建。

## 构建

需要 .NET SDK（或至少 .NET Framework 4.8 的引用程序集）：

```
dotnet build TaskbarTint.csproj -c Release
# 产物：bin\Release\net48\TaskbarTint.exe
```

也可以直接跑 `build.ps1`。`app.ico` 是 exe 的资源图标，由 `--export-icon` 生成，
源码里没有其它二进制资源。

## 已知限制

- 只支持 Windows 10 的 `Shell_TrayWnd` / `Shell_SecondaryTrayWnd`。Windows 11 的任务栏是 XAML 实现，这套接口不适用。
- 「透明」模式下任务栏图标仍是白色，浅色壁纸会看不清——系统行为，不是 bug。
- 「模糊」在拖动窗口时可能轻微掉帧，换「亚克力」通常更顺。
- 和 TranslucentTB 同时运行会互相抢 accent，只留一个。
- 任务栏自动隐藏时效果依然生效，鼠标移到底部即可看到。
- 界面按 `GetDpiForWindow` 手动缩放，已在 175% 缩放的单屏环境验证；多屏不同 DPI 未实测。

## License

MIT，见 [LICENSE](LICENSE)。
