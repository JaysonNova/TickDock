# TickDock

[![Windows 构建与安装测试](https://github.com/JaysonNova/TickDock/actions/workflows/windows.yml/badge.svg)](https://github.com/JaysonNova/TickDock/actions/workflows/windows.yml)
[![最新版本](https://img.shields.io/github/v/release/JaysonNova/TickDock)](https://github.com/JaysonNova/TickDock/releases/latest)

在 Windows 任务栏上方同时查看美股、ETF 和加密货币。默认显示 BTC/USDT、IBIT 和 NVDA，单击行情条打开自选面板，再点击标的查看走势。无需注册或填写 API 密钥。

**[下载 Windows 安装包](https://github.com/JaysonNova/TickDock/releases/download/v1.1.0/TickDock-1.1.0-Setup.exe)** · [免安装版](https://github.com/JaysonNova/TickDock/releases/latest/download/TickDock.exe) · [全部版本](https://github.com/JaysonNova/TickDock/releases)

![底部行情条](preview.png)

<p><img src="list.png" width="46%" alt="深色自选列表与汇率换算" /> <img src="detail.png" width="46%" alt="浅色 IBIT 行情详情和价格曲线" /></p>

*截图为示例数据。界面与交互参考了 macOS 项目 [Koban](https://github.com/qzz0518/Koban)。TickDock 是独立的 Windows Forms 实现。*

## 安装和更新

适用于 Windows 10 / 11，需要 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) 或更高版本。

| 版本 | 文件 | 使用方法 |
| --- | --- | --- |
| 安装版（推荐） | [TickDock-1.1.0-Setup.exe](https://github.com/JaysonNova/TickDock/releases/download/v1.1.0/TickDock-1.1.0-Setup.exe) | 按中文向导安装。仅为当前用户添加开始菜单快捷方式，无需管理员权限。 |
| 免安装版 | [TickDock.exe](https://github.com/JaysonNova/TickDock/releases/latest/download/TickDock.exe) | 保存到常用文件夹，双击启动。 |

更新前请右键单击托盘图标，选择「退出 TickDock」。安装版可直接运行新版安装包，免安装版替换原文件即可。两种版本共用自选列表。

发布文件未做数字签名，Windows 可能显示未知发布者提示。可在下载目录打开 PowerShell，运行以下命令，将输出与同一版本的 [SHA256SUMS](https://github.com/JaysonNova/TickDock/releases/download/v1.1.0/SHA256SUMS) 对照。

```powershell
Get-FileHash .\TickDock-1.1.0-Setup.exe -Algorithm SHA256
```

## 日常操作

- 单击行情条打开面板，点选一行进入详情。可切换 1 日、1 周、1 月、3 月、1 年，移动鼠标查看曲线上各点的数值。点击「‹ 自选」或按 Esc 返回。点击面板外部收起。
- 点击「亮 / 暗」切换面板配色，点击「+」编辑自选。点击 USD、JPY 或 CNY 卡片，输入金额并回车。参考汇率来自 Frankfurter，日期见卡片下方，离线时可能不可用。
- 详情底部显示实际选用的报价来源和本机时间。迷你图优先使用日内数据，缺少分时数据时使用近期日线。
- 按住左键拖动。右键可刷新、修改自选、切换置顶或回到主屏任务栏上方。
- 双击托盘图标显示或隐藏。完全关闭请右键选择「退出 TickDock」。
- 「编辑自选」接受 1 到 6 个代码，用空格或逗号分隔，例如 `BTCUSDT ETHUSDT IBIT NVDA TSLA SPY`。BTC 和 ETH 自动补全为 USDT 交易对。其他以 USDT 结尾的代码按 Binance 现货处理，其余按腾讯美股代码处理。

## 卸载与自选数据

安装版位于 `%LOCALAPPDATA%\Programs\TickDock`，可在 Windows 设置的「应用」中找到 TickDock 并卸载。免安装版退出后删除 EXE 即可。两种方式均保留 `%LOCALAPPDATA%\TickDock\watch.txt`，需要清空自选时可在退出后手动删除该文件。

## 如何读行情

| 来源 | 更新与口径 |
| --- | --- |
| Binance 公共行情 | WebSocket 推送，断开后用 REST 轮询。以 USDT 计价，涨跌幅为滚动 24 小时。日线按 UTC 划分，当前日线可能变化。 |
| TradingView | IBIT、NVDA 等常见美股和 ETF 使用匿名 WebSocket 推送。覆盖列表见 [StockFeed.cs](StockFeed.cs)。此接口没有公开稳定性承诺，部分报价可能延迟。 |
| 腾讯证券 | 每 15 秒更新备用报价，并提供美股分时、日线与扩展时段数据。其他美股使用腾讯代码查询。 |

美股优先使用新鲜的 TradingView 推送，同时保留腾讯的查询。若推送缺失、滞后或交易时段发生变化，程序会比较时间戳并采用较新的报价。行情和走势图可来自不同来源。1 日图显示美股常规时段分时或币种最近 24 小时走势。较长周期以日线根数近似，图上高低值按可见采样点计算。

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
