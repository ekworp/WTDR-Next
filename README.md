# WTDR.Next

现代版 WTDR 的第一阶段实现：面向 Windows 的 CLI/Core 软件包扫描与执行器，以及 WinUI 3 客户端，使用 C#、.NET 11 和 Windows App SDK。

## 当前功能

- WPF 深色仪表盘界面
- 扫描程序目录下的 `Pack` 文件夹
- 读取 `@@Pack@@/Config.ini`
- 支持 `Pack.Before`、`Pack.After` 中的 `R|程序|参数` 任务
- 支持 `RunTiming` 的部署环境/桌面环境匹配
- 实时日志、错误提示和软件包应用状态
- 部署模式悬浮执行窗口（`/Deploy`）
- 首次进入桌面模式（`/FirstDesktop`）
- 兼容 `ReadyDeploy`、`Deploying`、`DeployOK`、`FirstLogon`、`FirstDesktop` 任务段
- 支持 `R|程序|参数` 和 `C|命令` 任务
- 支持调用外部 `7z.exe` 应用 `.7z` 软件包
- 支持通过 `[Optimization]` 配置执行 JSON 优化 Profile
- 提供独立的 `WTDR.Next.Cli.exe`，可在无桌面环境执行核心操作

## CLI

CLI 与 GUI 共用同一套 Core 服务，发布目录可以按以下结构组织：

```text
WTDR.Next.Cli.exe
WTDR.Next.Gui.exe
WTDR_Config.ini
Pack/
Profiles/
Logs/
State/
Tools/
```

常用命令：

```powershell
WTDR.Next.Cli.exe info
WTDR.Next.Cli.exe apply-config --config WTDR_Config.ini --mode deploy --yes
WTDR.Next.Cli.exe apply-pack --pack Pack\Chrome.Pack --mode desktop --yes
WTDR.Next.Cli.exe optimize --profile Profiles\Balanced.json --dry-run
WTDR.Next.Cli.exe optimize --profile Profiles\Balanced.json --yes
WTDR.Next.Cli.exe image info --image Windows.esd
WTDR.Next.Cli.exe image apply --image Windows.esd --index 1 --target D:\Mount
```

执行 `apply-config`、`apply-pack` 或非 dry-run 的 `optimize` 时，CLI 会先提示确认正在修改当前运行系统；自动化或无人值守场景使用 `--yes` 跳过提示。退出码：`0` 成功，`1` 参数错误，`3` 权限不足，`4` 执行失败，`6` 用户取消。需要执行系统修改、优化或镜像操作时，应使用管理员权限运行。

## 软件包格式（MVP）

当前 `.Pack` 文件使用 ZIP 内容格式，结构如下：

```text
MyApp.Pack
├── @@Pack@@
│   └── Config.ini
└── files...
```

示例配置：

```ini
[Pack]
ConfigVer=2
Title=我的软件包
Apply_Path=%ProgramData%\MyApp
RunTiming=1

[Pack.Before]
Task1=R|Setup.exe|/silent

[Pack.After]
Task1=
```

> `.7z` 扩展名会被识别，但当前版本暂不内置 7-Zip 解压；后续将增加原生 7z 支持或外部工具配置。

## 编译

需要安装 **.NET 11 SDK**（不是只有 Runtime）：

```powershell
dotnet build WTDR.Next.sln
dotnet run --project src/WTDR.Next
dotnet run --project src/WTDR.Next.Cli -- info
```

部署模式：

```powershell
dotnet run --project src/WTDR.Next -- /Deploy
dotnet run --project src/WTDR.Next -- /FirstDesktop
dotnet run --project src/WTDR.Next -- /Update
```

将 `WTDR_Config.ini` 放到程序目录后，部署窗口会自动执行配置中的阶段任务；软件包目录约定为 `WTDR.Pack\Pack`。应用 `.7z` 包时，需要将 `7z.exe` 放到程序目录或加入系统 PATH。

优化 Profile 示例位于 `Profiles/Balanced.json` 和 `Profiles/Privacy.json`，默认不会自动执行。配置启用方式：

```ini
[Optimization]
Enabled=1
DryRun=1
Profile=Balanced.json
```

本目录不包含旧的 WTDR 文档项目；附件 JSON 仅作为需求参考保留。
