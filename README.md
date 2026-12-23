# TickDock

## WinUI 3 预览版

在 [WinUI 构建记录](https://github.com/JaysonNova/TickDock/actions/workflows/winui.yml?query=branch%3Acodex%2Fwinui3) 中打开成功的构建，登录 GitHub 后从 Artifacts 下载 **TickDock-WinUI-x64**，解压并运行安装包。适用于 Windows 10 2004（内部版本 19041）及以上的 x64 系统。包含 .NET 10 和 Windows App SDK 运行时，安装包未签名。

1. 先右键退出旧版。两版共用自选、主题和行情设置，一次运行一个版本。
2. 从开始菜单启动 **TickDock WinUI**，单击托盘小猫查看自选。选择报价进入图表，用开关切换折线和蜡烛图。右键托盘可恢复独立行情条。
3. 预览版安装在 `%LOCALAPPDATA%\Programs\TickDock.WinUI`，可单独卸载。退出预览版后，仍可启动原版。

主界面、行情条和设置使用 WinUI 3。托盘通过 Windows Shell 注册。行情、标的搜索、K 线聚合和配置读取与经典版共用。预览版不包含价格提醒。

### 从源码构建预览版

在安装 .NET 10 SDK、Windows SDK 和 NSIS 3 的 Windows x64 系统上，使用 PowerShell 7 从仓库根目录执行以下命令。请使用空的发布目录。

```powershell
dotnet publish WinUI/TickDock.csproj -c Release -o dist/app
Start-Process .\dist\app\TickDock.exe -ArgumentList '--test' -Wait
Start-Process .\dist\app\TickDock.exe -ArgumentList '--check' -Wait
pwsh -File packaging/winui.ps1
```

`--test` 使用示例数据检查界面和旧版配置，`--check` 会联网读取默认标的并输出 `dist/quotes.txt`。截图和安装包均在 `dist`。行情接口偶尔不可用时，联网检查保留每个来源的实际结果。

## 经典版 1.4.0（Windows Forms）

[![Windows 构建与安装测试](https://github.com/JaysonNova/TickDock/actions/workflows/windows.yml/badge.svg)](https://github.com/JaysonNova/TickDock/actions/workflows/windows.yml)
[![最新版本](https://img.shields.io/github/v/release/JaysonNova/TickDock)](https://github.com/JaysonNova/TickDock/releases/latest)

默认只在 Windows 通知区域显示一只小猫。单击它查看 BTC/USDT、IBIT 和 NVDA 等自选行情，点击外部即可收起。无需注册或填写 API 密钥。

**[下载 Windows 安装包](https://github.com/JaysonNova/TickDock/releases/download/v1.4.0/TickDock-1.4.0-Setup.exe)** · [免安装版](https://github.com/JaysonNova/TickDock/releases/latest/download/TickDock.exe) · [全部版本](https://github.com/JaysonNova/TickDock/releases)

![单击托盘小猫打开紧凑自选面板](cat-panel.png)

第一次运行时，如果时钟旁边没有小猫，请打开通知区域的 **∧**，将 TickDock 拖到时钟旁。右键小猫取消勾选「仅显示托盘小猫」即可恢复行情条。

![可选行情条](preview.png)

<p><img src="list.png" width="46%" alt="深色自选列表与汇率换算" /> <img src="detail.png" width="46%" alt="浅色 IBIT 行情详情和价格曲线" /></p>

*截图使用测试时的行情和示例汇率。*

| 轮播 · 可悬停暂停 | 双行 · 价格在上，代码和涨跌幅在下 |
| --- | --- |
| ![轮播](cycle.png) | ![双行布局](stack.png) |

Windows 11 通过系统桌面窗口管理器（DWM）设置窗口圆角与边框，设置窗口请求系统背景效果。实际效果取决于系统版本和个性化设置。

## 参考与致谢

感谢 [qzz0518](https://github.com/qzz0518) 开源 [Koban（小判）](https://github.com/qzz0518/Koban)，一款采用 [MIT 许可证](https://github.com/qzz0518/Koban/blob/main/LICENSE) 的 macOS 菜单栏行情工具。

TickDock 参考了 Koban 的行情轮播与双行布局、自选列表中的迷你走势图，以及在同一面板内换算多种货币的交互设计。TickDock 使用 C# 和 Windows Forms 独立开发，适配 Windows 任务栏和系统托盘。

## 安装和更新

适用于 Windows 10 / 11，需要 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) 或更高版本。

| 版本 | 文件 | 使用方法 |
| --- | --- | --- |
| 安装版（推荐） | [TickDock-1.4.0-Setup.exe](https://github.com/JaysonNova/TickDock/releases/download/v1.4.0/TickDock-1.4.0-Setup.exe) | 按中文向导安装。仅为当前用户添加开始菜单快捷方式，无需管理员权限。 |
| 免安装版 | [TickDock.exe](https://github.com/JaysonNova/TickDock/releases/latest/download/TickDock.exe) | 保存到常用文件夹，双击启动。 |

更新前请右键单击托盘图标，选择「退出 TickDock」。安装版可直接运行新版安装包，免安装版替换原文件即可。两种版本共用自选列表。

发布文件未做数字签名，Windows 可能显示未知发布者提示。可在下载目录打开 PowerShell，运行以下命令，将输出与同一版本的 [SHA256SUMS](https://github.com/JaysonNova/TickDock/releases/download/v1.4.0/SHA256SUMS) 对照。

```powershell
Get-FileHash .\TickDock-1.4.0-Setup.exe -Algorithm SHA256
```

## 日常操作

- 单击托盘小猫或行情条打开面板，点选一行进入详情。可切换 1 日、1 周、1 月、3 月、1 年，移动鼠标查看曲线上各点的数值。点击「‹ 自选」或按 Esc 返回。点击面板外部收起。
- 点击「亮 / 暗」切换面板配色，点击「+」编辑自选。在「行情条与数据源」勾选「在自选面板显示汇率换算」后，点击 USD、JPY 或 CNY 卡片，输入金额并回车。参考汇率来自 Frankfurter，日期见卡片下方，离线时可能不可用。
- 详情底部显示实际选用的报价来源和本机时间。迷你图优先使用日内数据，缺少分时数据时使用近期日线。
- 按住左键拖动。右键可刷新、修改自选、切换置顶或回到主屏任务栏上方。
- 右键小猫可以切换仅托盘模式。完全关闭请右键选择「退出 TickDock」。

### 蜡烛图

打开自选详情，点击周期栏下方的「蜡烛图」。选择会自动保存，所有标的共用。鼠标悬停在图上时，顶部显示选中那根蜡烛的起始时间及开、高、低、收。绿色表示收盘价高于开盘价，红色表示低于开盘价。最新一根在当前周期结束前仍会变化。

<p><img src="candles.png" width="46%" alt="IBIT 常规交易时段 5 分钟 K 线" /> <img src="daily.png" width="46%" alt="IBIT 月视图中的日 K 线" /></p>

| 视图 | 美股与 ETF | 加密货币 |
| --- | --- | --- |
| 1 日 | 最近可用常规交易日的 5 分钟线，美东时间 | 近 24 小时的 15 分钟线，UTC |
| 1 周、1 月、3 月 | 日线 | 日线 |
| 1 年 | 按自然周合并的周线 | 按自然周合并的周线 |

美股日内蜡烛图按需向 TradingView 查询，缺少数据时尝试 Yahoo Finance。日线来自腾讯证券，币种数据来自 Binance。图表数据和顶部报价来源可能不同。盘前、盘后及夜盘时，顶部可显示扩展报价，日内 K 线仍显示最近可用的常规交易时段。请以图中日期为准。缺少完整数据时可切回折线图。

### 自选与搜索

点击「+」输入代码、中文名或英文名，在结果里双击标的，调整顺序后保存。支持 1 至 8 个标的。搜索会查询 TradingView，筛选美国主要交易所股票、ETF 和 Binance USDT 现货。离线可搜索内置常见标的或逐个手动输入代码。BTC、ETH 自动补全为 USDT 交易对。

### 行情条与数据源

右键托盘小猫或行情条选择「行情条与数据源」，或点击弹窗右上角的滑杆图标。

- 取消勾选「仅显示托盘小猫」后，布局可选并排、轮播和双行。轮播默认每 5 秒切换，可设为 2 至 60 秒。
- 选择 TradingView 或腾讯证券作为美股与 ETF 的优先报价来源。该设置不影响币种行情、历史图表或图标。
- 默认开启「图标总是走备用源」，直接通过 images.weserv.nl 获取 TradingView 图标。关闭该项会先尝试原站，失败后再尝试备用源。美股图标也可能回退到 Financial Modeling Prep。图标服务会收到对应的图标地址或代码。关闭「显示品牌图标」可停止发起新的图标请求。

![设置窗口](settings.png)

## 卸载与自选数据

安装版位于 `%LOCALAPPDATA%\Programs\TickDock`，可在 Windows 设置的「应用」中找到 TickDock 并卸载。免安装版退出后删除 EXE 即可。自选与设置保存在 `%LOCALAPPDATA%\TickDock` 下的 `watch.txt` 和 `preferences.json`。升级和卸载均保留这些文件。如需重置，请先退出，再手动删除这两个文件。

## 如何读行情

| 来源 | 更新与口径 |
| --- | --- |
| Binance 公共行情 | WebSocket 推送，断开后用 REST 轮询。以 USDT 计价，涨跌幅为滚动 24 小时。日线按 UTC 划分，当前日线可能变化。 |
| TradingView | 支持美股和 ETF 的匿名 WebSocket 推送。在线搜索添加的标的会保存交易所信息，手动输入的代码使用[内置映射](StockFeed.cs)，未匹配时只取腾讯。此接口没有公开稳定性承诺，部分报价可能延迟。 |
| 腾讯证券 | 每 15 秒更新备用报价，并提供美股分时、日线与扩展时段数据。其他美股使用腾讯代码查询。 |

美股默认首选 TradingView。首选报价缺失、比另一来源落后超过 30 秒，或另一来源有更新时段的报价时，自动使用备用来源。行情和走势图可来自不同来源。1 日图显示美股常规时段分时或币种最近 24 小时走势。较长周期以日线根数近似，折线图的高低值按可见采样点计算。

盘前、盘后和夜盘取决于上游是否提供该标的的扩展报价。时段标签按美东报价时间分类，无法证明当前正在交易。黄色圆点表示来源标记延迟或未确认实时性，超过 5 分钟显示「旧价」。断线时会保留上次价格。公开接口的可用性、覆盖和时效均无保证，交易前请核对券商报价。

## 开发

在安装了 .NET SDK 和 .NET Framework 4.8 Developer Pack 的 Windows 机器上运行 `dotnet build -c Release`。生成的 EXE 位于 `bin/Release/net48`。在可写的临时目录运行 `TickDock.exe --test` 可执行离线断言并生成示例图 preview.png。运行 `TickDock.exe --check` 会用默认标的联网约 22 秒，并将检查结果写入 check.txt。

要生成安装包，请在 Windows 上安装 NSIS 3 和 PowerShell 7，在仓库根目录运行以下命令。打包脚本仅在 GitHub Actions 环境下执行安装与卸载测试。

```powershell
dotnet build -c Release
New-Item -ItemType Directory -Force dist
Copy-Item bin/Release/net48/TickDock.exe dist/
pwsh -File packaging/windows.ps1
```
