# Quota Orb

一个轻盈、常驻桌面的 Windows Codex 配额悬浮球：不用打开设置页，也能随时看见官方额度或当前第三方 API 余额。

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

- **查看概况：** 官方账号显示有效额度窗口中较低的剩余百分比；受支持的第三方供应商显示余额。
- **查看详情：** 将鼠标停在球体上，展开配额窗口、重置时间和最近刷新状态。
- **移动位置：** 按住球体拖动；靠近显示器边缘时自动吸附。
- **立即刷新：** 右键球体或打开系统托盘菜单，选择“立即刷新”。
- **修改设置：** 右键选择“设置”，控制开机启动、全屏隐藏和动画。
- **退出程序：** 从球体右键菜单或系统托盘菜单选择“退出”。

程序每 15 秒检测当前供应商并刷新官方额度；第三方余额至少间隔 60 秒刷新一次，切换供应商或手动刷新时立即读取。程序使用单实例机制，重复启动不会出现第二个悬浮球。

## 状态说明

| 状态 | 剩余量 | 表现 |
| --- | ---: | --- |
| 安全 | `> 40%` | 浅蓝液位与柔和蓝色光晕 |
| 提醒 | `20%–40%` | 杏色液位与暖色提示 |
| 临界 | `< 20%` | 珊瑚色液位与更明确的风险提示 |
| 账户余额 | DeepSeek | 显示账户金额和原始币种，不自动换汇 |
| 密钥剩余额度 | OpenRouter | 显示当前推理 Key 的额度上限余量，不冒充账户总余额 |
| 数据已过期 | 有上次成功结果 | 保留旧值并使用暖色提示，等待下一次刷新 |
| 暂不支持 | 聚合或未知中转 | 显示说明，不猜测余额或转发密钥 |
| 读取失败 | 无有效结果 | 玫瑰色 `!`，悬停可查看安全错误信息 |

窗口时长完全来自官方 Codex 本机运行时，可能显示为 `5 小时`、`每周` 或其他时长；程序不假设每个账号一定同时拥有两个窗口。

## 系统要求

- Windows 10 2004（build 19041）或更新版本，或 Windows 11
- x64 处理器
- 以下来源之一：已登录的官方 Codex；DeepSeek/OpenRouter 直连配置；Codex++ v1.2.36 兼容的单一已知上游；或 CC Switch 3.16.5 及兼容版本中已启用的内置余额模板

当前发布包不支持 macOS、Linux、Windows ARM 原生运行，也不是安装器。

## 工作原理

官方账号模式下，Quota Orb 只在本机启动受信任布局的官方 Codex CLI，或具有官方包身份/目录结构的 Codex 桌面版运行时。子进程以 `app-server` 模式运行，程序通过标准输入输出调用只读 RPC 方法 `account/rateLimits/read`。

第三方模式下，程序只读解析当前 `~/.codex/config.toml`。如果配置指向已验证的 CC Switch 本地代理，还会以 SQLite 只读模式查询当前 Codex 供应商、代理端口和已选择的用量模板；如果识别到 Codex++，则只读 `~/.codex-session-delete/settings.json` 中唯一的活动 Relay，并与当前 Codex 配置交叉验证。v1.1 内置 DeepSeek 账户余额与 OpenRouter 当前 Key 剩余额度；Codex++ 仅在 HTTPS 地址明确对应其中一个单一供应商时支持，聚合/轮转和未知 Relay 会明确显示暂不支持。

程序不会直接调用 ChatGPT 网页接口，也不会抓取浏览器 Cookie。

## 隐私与安全

- 不读取聊天内容、会话日志、浏览器登录状态或 Codex `auth.json`。
- 只读取当前供应商所需的 Codex 配置；CC Switch 数据库只读查询当前 Codex 供应商和代理配置，不读取请求日志或其他应用数据。
- Codex++ 设置文件只读；程序只解析并使用唯一活动 Relay 的主机、模式和本次余额请求所需凭据，不记录原始设置或其他 Relay 内容。
- CC Switch 数据库访问使用 Windows 随系统维护的 SQLite 运行库，不随应用打包原生 SQLite；请保持 Windows Update 为最新状态。
- API Key 只在一次同主机 HTTPS 余额请求期间读取，不写入 Quota Orb 设置、日志或 UI。
- 余额请求只允许 GET，禁止重定向，10 秒超时，响应上限 256 KB；不执行 CC Switch 自定义 JavaScript。
- 不显示账号邮箱，不保存额度快照，不记录凭据或原始余额响应。
- 不包含遥测、广告或第三方分析。
- 只将圆球位置、显示器名称和三个布尔设置保存在 `%LOCALAPPDATA%\QuotaOrb\settings.json`。
- 开机启动只写入当前用户注册表，不安装服务、驱动、证书或浏览器扩展。
- 子进程参数固定，不通过 shell 执行任意用户输入。

## 常见问题

### 为什么会短暂显示“读取失败”？

官方 Codex 运行时和第三方余额接口都需要网络。本机网络、代理、DNS 或上游服务短暂波动时，如果已有同一来源的成功结果，Quota Orb 会保留旧值并标记“数据已过期”；没有历史结果时才显示读取失败。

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
