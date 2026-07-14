# Quota Orb

一个轻盈、常驻桌面的 Windows Codex 配额悬浮球：不用打开设置页，也能随时看见当前剩余用量。

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%2F%2011-2d7dd2?style=flat-square)
![.NET 8](https://img.shields.io/badge/.NET-8.0-7651c9?style=flat-square)
![WPF](https://img.shields.io/badge/UI-WPF-5ba9d8?style=flat-square)
![Portable](https://img.shields.io/badge/Package-Portable%20ZIP-63b995?style=flat-square)

> Quota Orb 是独立开发的本机工具，与 OpenAI 无隶属或背书关系。

![Quota Orb 主视觉](docs/assets/quota-orb-hero.png)

## 下载

[**下载最新 Windows x64 版本**](https://github.com/anye37154-bot/quota-orb/releases/latest/download/QuotaOrb-win-x64.zip)

发布包是自包含的便携 ZIP，已包含 .NET 8 运行时。解压后直接运行，不需要安装 SDK，也不需要管理员权限。

## 效果

Quota Orb 使用双层玻璃包边、分层液位、刻度、微气泡、环境阴影和扫光构成常驻悬浮球。鼠标悬停后会展开玻璃控制台，显示可用窗口、重置时间和最近刷新状态。

![Quota Orb 四种状态](docs/assets/quota-orb-states.png)

持续动画包含轻微悬浮、液面摆动、阴影呼吸和玻璃扫光。关闭应用动画或启用 Windows 减少动画后，界面会保留静态玻璃层次并停止持续运动。

![Quota Orb 动画效果](docs/assets/quota-orb-motion.gif)

## 快速开始

1. 从 [Latest Release](https://github.com/anye37154-bot/quota-orb/releases/latest) 下载 `QuotaOrb-win-x64.zip`。
2. 解压到一个固定目录，例如 `%LOCALAPPDATA%\Programs\QuotaOrb`。
3. 运行 `QuotaOrb.Windows.exe`。

首次运行时，Windows SmartScreen 可能提示未知发布者，因为当前便携程序尚未进行商业代码签名。请确认文件来自本仓库 Release，并使用 Release 中的 `SHA256SUMS.txt` 校验后再运行。

## 使用方式

- **查看概况：** 球体中央显示所有有效额度窗口中较低的剩余百分比。
- **查看详情：** 将鼠标停在球体上，展开配额窗口、重置时间和最近刷新状态。
- **移动位置：** 按住球体拖动；靠近显示器边缘时自动吸附。
- **立即刷新：** 右键球体或打开系统托盘菜单，选择“立即刷新”。
- **修改设置：** 右键选择“设置”，控制开机启动、全屏隐藏和动画。
- **退出程序：** 从球体右键菜单或系统托盘菜单选择“退出”。

程序默认每 15 秒刷新一次，使用单实例机制；重复启动不会出现第二个悬浮球。

## 状态说明

| 状态 | 剩余量 | 表现 |
| --- | ---: | --- |
| 安全 | `> 40%` | 浅蓝液位与柔和蓝色光晕 |
| 提醒 | `20%–40%` | 杏色液位与暖色提示 |
| 临界 | `< 20%` | 珊瑚色液位与更明确的风险提示 |
| 读取失败 | 无有效结果 | 玫瑰色 `!`，悬停可查看安全错误信息 |

窗口时长完全来自官方 Codex 本机运行时，可能显示为 `5 小时`、`每周` 或其他时长；程序不假设每个账号一定同时拥有两个窗口。

## 系统要求

- Windows 10 2004（build 19041）或更新版本，或 Windows 11
- x64 处理器
- 已登录 ChatGPT 账号的官方 Codex 桌面版；或者已安装到 `PATH` 并登录的官方 Codex CLI

当前发布包不支持 macOS、Linux、Windows ARM 原生运行，也不是安装器。

## 工作原理

Quota Orb 只在本机启动受信任布局的官方 Codex CLI，或具有官方包身份/目录结构的 Codex 桌面版运行时。子进程以 `app-server` 模式运行，程序通过标准输入输出调用只读 RPC 方法 `account/rateLimits/read`，再把返回窗口转换为悬浮球状态。

程序不会直接调用 ChatGPT 网页接口，也不会抓取浏览器 Cookie。

## 隐私与安全

- 不读取或解析 `auth.json`、聊天内容、会话日志或浏览器登录状态。
- 不显示账号邮箱，不保存额度快照，不记录凭据。
- 不包含遥测、广告或第三方分析。
- 只将圆球位置、显示器名称和三个布尔设置保存在 `%LOCALAPPDATA%\QuotaOrb\settings.json`。
- 开机启动只写入当前用户注册表，不安装服务、驱动、证书或浏览器扩展。
- 子进程参数固定，不通过 shell 执行任意用户输入。

## 常见问题

### 为什么会短暂显示“读取失败”？

官方 Codex 运行时仍需要访问 ChatGPT 的额度服务。本机网络、代理、DNS 或上游服务短暂波动时，单次刷新可能失败；下一次 15 秒自动刷新成功后会恢复。悬停错误卡可以查看当前失败原因。

### 提示找不到 Codex 怎么办？

先启动并登录官方 Codex 桌面版。CLI 用户请确认 `codex --version` 能在新打开的 PowerShell 中运行。Quota Orb 会依次查找受信任的 CLI、桌面版本地运行目录和官方 MSIX 包目录。

### 为什么只有一个额度窗口？

程序只显示官方运行时实际返回的数据。如果账号当前只返回一个有效窗口，另一个位置会显示不可用，不会自行虚构每周或 5 小时窗口。

### 动画可以关闭吗？

可以。在“设置”中关闭动画，或使用 Windows 的减少动画辅助功能。配额数据、阴影和玻璃层次仍会保留。

## 卸载

1. 在设置中关闭“随 Windows 启动”。
2. 从菜单选择“退出”。
3. 删除解压后的程序目录。
4. 如需清除非敏感设置，删除 `%LOCALAPPDATA%\QuotaOrb`。

## 从源码构建

需要 PowerShell 7 和 .NET 8 SDK：

```powershell
dotnet test QuotaOrb.sln -c Release
dotnet publish src/QuotaOrb.Windows/QuotaOrb.Windows.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -o artifacts/win-x64
```

可选真实数据测试默认跳过。需要本机官方 Codex 已登录：

```powershell
$env:QUOTA_ORB_LIVE_TEST = '1'
dotnet test tests/QuotaOrb.Core.Tests/QuotaOrb.Core.Tests.csproj `
  -c Release `
  --filter FullyQualifiedName~LiveCodexSmokeTests
Remove-Item Env:QUOTA_ORB_LIVE_TEST
```

## 项目边界

本仓库当前没有附加开源许可证。未经项目所有者另行授权，默认版权规则仍然适用。
