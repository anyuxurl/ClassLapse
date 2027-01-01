# TickLapse · 课堂延时

> 静默运行于希沃白板（或任何 Windows 教室一体机）的自动拍照工具。按计划用指定摄像头拍照存盘，方便后期把一节课/一学期合成延时视频。

当前源码版本：**v0.6.0 · 品牌迁移版**（原名 ClassLapse）。版本变更见 [CHANGELOG.md](CHANGELOG.md)，项目演进见 [开发历程](docs/development-history.md)，发布规则见 [版本管理](docs/versioning.md)。

## 功能

- **完全静默**——不弹窗、不出声、不闪屏，老师上课无感知
- **轻量运行**——托盘驻留、按计划短时调用摄像头；实际资源占用请在目标设备上验收
- **可选摄像头**——避开展台等老师上课会调用的设备
- **被占用即让**——目标摄像头被希沃主软件抢走时静默跳过 + 写日志，绝不抢设备
- **可靠采集**——照片唯一命名 + 同目录原子写盘，异常退出由守护进程自动拉起，每次成功/失败都有独立流水
- **按条目的计划**——每个条目独立配置：间隔模式（时段内每 N 秒）/ 定时模式（在指定时刻各拍一张）、生效星期、时段或时间点；上午/下午/晚自习、打铃/升旗时刻都能表达，条目之间允许重叠
- **首次运行向导**——开箱即用，引导选摄像头/路径/计划
- **开机自启**——HKCU 注册表，无需管理员权限
- **自动清理**——可选按保留天数 + 磁盘上限滚动删旧
- **设备最高分辨率**——默认按摄像头能输出的最高分辨率拍摄
- **一键合成延时视频**——托盘里选若干天（可整学期）后台合成 mp4，不打断拍照（需机器上有 ffmpeg）
- **时间戳水印**——拍照即把时间烧进画面（合成的延时视频自带时间推进）；位置/格式/颜色/字号可调

## 截图

托盘菜单（运行中绿色 / 被占用黄色 / 错误红色，三色"TL"标志）：

```
[绿] TickLapse · 运行中
今日已拍: 384 张
最后成功: 今天 16:42:30
摄像头: USB Camera (HD Webcam)
─────────────────────────
⏸  暂停 1 小时
⏸  暂停今天剩余
⏸  持续暂停（手动恢复）
▶  恢复
─────────────────────────
📷  立即拍一张（测试）
📂  打开输出文件夹
🎬  合成延时视频...
⚙️  设置...
📝  打开配置文件 (高级)
─────────────────────────
退出
```

## 部署到希沃白板

完整步骤、首次配置向导、烟雾验收清单、卸载流程见 **[docs/deployment.md](docs/deployment.md)**。

从 ClassLapse 升级时先从托盘正常退出旧程序。新版本迁移旧配置并保留原配置目录，沿用配置里的照片输出路径，不移动或删除已有素材。升级后在设置里确认计划、暂停状态和开机自启。

## 开发

### 环境

- **Windows 10/11** + **.NET 8 SDK**（推荐 — 能直接 build/run/test）
- 或 **Linux + Microsoft 官方 .NET 8 SDK**（注意：Arch 的 `dotnet-sdk-8.0` 拆分包不含 `Microsoft.NET.Sdk.WindowsDesktop` targets，build 不通过）

### 构建

```powershell
dotnet build -c Release
dotnet test -c Release        # 运行当前测试；旧版 v0.5.1 的基线为 91 个通过
```

### 发布

```powershell
./publish.ps1                 # 默认 self-contained (~65MB)，没装 .NET Runtime 也能跑
./publish.ps1 -FrameworkDependent   # ~5MB，但目标机需要 .NET 8 Runtime
./publish.ps1 -Zip            # 同时打 TickLapse-vX.Y.Z-win-x64.zip
```

源码版本与下载版本分开核对：[Releases](https://github.com/anyuxurl/TickLapse/releases) 中的旧 `v0.5.1` 附件仍为 `ClassLapse-v0.5.1-win-x64.zip`，运行文件仍叫 `ClassLapse.exe`。它不是 TickLapse 新版包；`v0.6.0` 的文件名应为 `TickLapse-v0.6.0-win-x64.zip`，以实际 Release 附件为准。

### 仓库结构

```
TickLapse/
├── TickLapse.sln
├── README.md                         # ← 你正在看
├── publish.ps1                       # 发布脚本
├── docs/
│   └── deployment.md                 # 部署到希沃白板的全流程
├── src/
│   ├── TickLapse/
│   │   ├── App.xaml(.cs)             # 入口：CLI 模式 / 首次运行向导 / 正常托盘启动
│   │   ├── TrayApp.cs                # H.NotifyIcon 托盘 + Scheduler 订阅 + 拍照写盘
│   │   ├── Core/
│   │   │   ├── CaptureScheduler.cs   # System.Threading.Timer，1s 节拍 + 重入锁 + 每条目计时
│   │   │   ├── CaptureFileStore.cs   # 唯一文件名 + 临时文件落盘 + 原子重命名，绝不覆盖已有照片
│   │   │   ├── CaptureJournal.cs     # AppData JSONL 拍摄流水，记录成功、相机失败和写盘失败
│   │   │   ├── ProcessWatchdog.cs    # 伴随守护进程，异常退出自动重启，正常退出不拉起
│   │   │   ├── ScheduleDecision.cs   # 纯函数：(now, schedule, paused, pausedIndefinitely, lastByEntry) -> 哪些条目该拍
│   │   │   ├── LegacyScheduleMigration.cs # 旧全局计划 → 条目列表（确定性 id，幂等）
│   │   │   ├── CaptureLibrary.cs      # 枚举 yyyy-MM-dd 日期 + 按时序收集帧（合成用）
│   │   │   ├── FfmpegLocator.cs       # 探测 ffmpeg：配置路径 / exe 同目录 / PATH
│   │   │   ├── FfmpegCommand.cs       # 纯函数：ffconcat 列表 + ffmpeg argv 构造
│   │   │   ├── TimelapseComposer.cs   # 跑 ffmpeg 合成 mp4，进度/取消/兜底
│   │   │   ├── TimestampWatermark.cs  # 把时间戳画到 Bitmap（编码前烧入）+ 纯定位/格式/颜色 helper
│   │   │   ├── CameraEnumerator.cs   # DirectShow VideoInputDevice 枚举
│   │   │   ├── CameraService.cs      # 异步 TryCaptureAsync，立即释放设备（beforeEncode 钩子供烧水印）
│   │   │   ├── ConfigStore.cs        # JSON 读写 + 原子 .tmp+Replace + 损坏自愈 + 启动迁移
│   │   │   ├── AutoStartManager.cs   # HKCU\Run\TickLapse
│   │   │   ├── StorageJanitor.cs     # 按天数+磁盘上限滚动清理
│   │   │   ├── Logger.cs             # 按天滚动文本日志
│   │   │   └── DevCli.cs             # --list-cameras / --capture <idx> <out>
│   │   ├── Models/                   # AppConfig / ScheduleConfig / ScheduleEntry / TimelapseConfig / WatermarkConfig ...
│   │   └── Views/                    # SettingsWindow（5 Tab）+ TimelapseWindow（合成延时）
│   └── TickLapse.Tests/             # xUnit (Schedule / Config / Reliability / Ffmpeg* / CaptureLibrary / Watermark)
└── .gitignore
```

### 关键决策

- **不用 MVVM 框架**——SettingsWindow 是纯 code-behind 表单，避免 CommunityToolkit.Mvvm 拉依赖
- **不用 Serilog/NLog**——自写 80 行 Logger，按天文本日志，省体积
- **不用 OpenCvSharp**——AForge.Video.DirectShow 250KB 够用，OpenCvSharp 拉 30MB+ 原生 DLL
- **静态 Log 门面**——`Log.Info/Warn/Error` 全局可用，省构造器穿透

### 命令行模式

`.exe` 不带参数 → 托盘模式。带 `--` 开头参数 → CLI 工具：

```powershell
TickLapse.exe --list-cameras            # 列出所有 USB 摄像头
TickLapse.exe --capture 0 test.jpg      # 用 0 号摄像头拍一张存到 test.jpg
TickLapse.exe --help
```

> 从 PowerShell 跑看不到输出时用 `.\TickLapse.exe --list-cameras | Out-Default`，或 `dotnet run --project src/TickLapse -- --list-cameras`。

## 合成延时视频

**内置（推荐）**：托盘菜单 → **🎬 合成延时视频...** → 勾选要合成的日期（可多选，跨天/整学期按时间顺序拼接）→ 选帧率 / 分辨率 → 开始。需要机器上有 **ffmpeg**：把 `ffmpeg.exe` 放到 `TickLapse.exe` 同目录、加进系统 PATH，或在对话框里手动指定。合成在后台进行，**不打断拍照**。详见 [docs/deployment.md](docs/deployment.md)。

**手动（高级 / 备选）**：输出目录下任一日期文件夹（例如 `2026-05-17/`）：

```bash
ffmpeg -framerate 30 -pattern_type glob -i '*.jpg' \
       -c:v libx264 -pix_fmt yuv420p -crf 23 out.mp4
```

或拖进剪映/PR/达芬奇等，自动按文件名（即拍摄时间）排序后导出。

## 许可

仓库公开，尚未设置独立开源许可证。
