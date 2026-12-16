# TickDock

[![Windows 构建与安装测试](https://github.com/JaysonNova/TickDock/actions/workflows/windows.yml/badge.svg)](https://github.com/JaysonNova/TickDock/actions/workflows/windows.yml)
[![最新版本](https://img.shields.io/github/v/release/JaysonNova/TickDock)](https://github.com/JaysonNova/TickDock/releases/latest)

在 Windows 任务栏上方同时查看美股、ETF 和加密货币。默认显示 BTC/USDT、IBIT 和 NVDA，单击任一标的即可查看近期走势。无需注册或填写 API 密钥。

**[下载 Windows 安装包](https://github.com/JaysonNova/TickDock/releases/download/v1.0.1/TickDock-1.0.1-Setup.exe)** · [免安装版](https://github.com/JaysonNova/TickDock/releases/latest/download/TickDock.exe) · [全部版本](https://github.com/JaysonNova/TickDock/releases)

![单击 IBIT 展开日线图，底部同时显示 BTC、IBIT 和 NVDA 的价格和涨跌幅](preview.png)

*截图使用示例数据。收起图表后只显示底部行情条。*

## 安装和更新

适用于 Windows 10 / 11，需要 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) 或更高版本。

| 版本 | 文件 | 使用方法 |
| --- | --- | --- |
| 安装版（推荐） | [TickDock-1.0.1-Setup.exe](https://github.com/JaysonNova/TickDock/releases/download/v1.0.1/TickDock-1.0.1-Setup.exe) | 按中文向导安装。仅为当前用户添加开始菜单快捷方式，无需管理员权限。 |
| 免安装版 | [TickDock.exe](https://github.com/JaysonNova/TickDock/releases/latest/download/TickDock.exe) | 保存到常用文件夹，双击启动。 |

更新前请右键单击托盘图标，选择「退出 TickDock」。安装版可直接运行新版安装包，免安装版替换原文件即可。两种版本共用自选列表。

发布文件未做数字签名，Windows 可能显示未知发布者提示。可在下载目录打开 PowerShell，运行以下命令，将输出与同一版本的 [SHA256SUMS](https://github.com/JaysonNova/TickDock/releases/download/v1.0.1/SHA256SUMS) 对照。

```powershell
Get-FileHash .\TickDock-1.0.1-Setup.exe -Algorithm SHA256
```

## 日常操作

- 单击标的展开近 30 根日线，移动鼠标查看日期和价格，再次单击收起。
- 按住左键拖动。右键可刷新、修改自选、切换置顶或回到主屏任务栏上方。
- 双击托盘图标显示或隐藏。完全关闭请右键选择「退出 TickDock」。
- 「编辑自选」接受 1 到 6 个代码，用空格或逗号分隔，例如 `BTCUSDT ETHUSDT IBIT NVDA TSLA SPY`。BTC 和 ETH 自动补全为 USDT 交易对。其他以 USDT 结尾的代码按 Binance 现货处理，其余按腾讯美股代码处理。

## 卸载与自选数据

安装版位于 `%LOCALAPPDATA%\Programs\TickDock`，可在 Windows 设置的「应用」中找到 TickDock 并卸载。免安装版退出后删除 EXE 即可。两种方式均保留 `%LOCALAPPDATA%\TickDock\watch.txt`，需要清空自选时可在退出后手动删除该文件。

## 如何读行情

| 来源 | 更新与口径 |
| --- | --- |
| Binance 公共行情 | WebSocket 推送，断开后用 REST 轮询。以 USDT 计价，涨跌幅为滚动 24 小时。日线按 UTC 划分，当前日线可能变化。 |
| 腾讯证券 | 每 15 秒查询一次。按美东报价时间比较常规行情与扩展报价，选择较新且可用的一条。涨跌幅采用对应接口字段，走势图只显示日线，不含独立的夜盘曲线。 |

展开面板中的时间为本机时间。盘前、盘后和夜盘取决于腾讯能否提供该标的的扩展时段报价。时段标签按报价时间分类，无法证明当前正在交易。黄色圆点表示来源标记延迟，超过 5 分钟显示「旧价」，休市也可能出现。断线时保留上次价格。无报价时请检查代码和网络。公开接口的可用性、覆盖和时效均无保证，交易前请核对券商报价。

## 开发

在安装了 .NET SDK 和 .NET Framework 4.8 Developer Pack 的 Windows 机器上运行 `dotnet build -c Release`。生成的 EXE 位于 `bin/Release/net48`。在可写的临时目录运行 `TickDock.exe --test` 可执行离线断言并生成示例图 preview.png。运行 `TickDock.exe --check` 会用默认标的联网约 22 秒，并将检查结果写入 check.txt。

要生成安装包，请在 Windows 上安装 NSIS 3 和 PowerShell 7，在仓库根目录运行以下命令。打包脚本仅在 GitHub Actions 环境下执行安装与卸载测试。

```powershell
dotnet build -c Release
New-Item -ItemType Directory -Force dist
Copy-Item bin/Release/net48/TickDock.exe dist/
pwsh -File packaging/windows.ps1
```
