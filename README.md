# TickDock

Windows 上的小型行情条，默认显示 BTC/USDT、IBIT 和 NVDA。启动后停在主屏任务栏上方，可拖动，不占用任务栏按钮位置。

![Windows 预览，使用示例数据](preview.png)

## 使用

从 [Releases](https://github.com/JaysonNova/TickDock/releases/latest) 下载 `TickDock.exe`，双击即可运行，无需管理员权限。适用于装有 .NET Framework 4.8 或更高版本的 Windows 10 / 11。程序未签名，Windows 可能显示信誉提示。可用 PowerShell 执行 `Get-FileHash .\TickDock.exe`，与同一版本的 SHA256SUMS 核对。

- 单击标的展开近 30 根日线，移动鼠标查看日期和价格，再次单击收起。
- 按住左键拖动。右键可刷新、修改自选、切换置顶或回到主屏任务栏上方。
- 双击托盘图标显示或隐藏。完全关闭请右键选择「退出 TickDock」。
- 「编辑自选」接受 1 到 6 个代码，用空格或逗号分隔，例如 `BTCUSDT ETHUSDT IBIT NVDA TSLA SPY`。BTC 和 ETH 自动补全为 USDT 交易对。其他以 USDT 结尾的代码按 Binance 现货处理，其余按腾讯美股代码处理。

自选列表保存在 `%LOCALAPPDATA%\TickDock\watch.txt`。应用只向对应行情服务查询代码，不需要账号或 API 密钥。退出后可直接删除程序和上述配置文件。

## 如何读行情

| 来源 | 更新与口径 |
| --- | --- |
| Binance 公共行情 | WebSocket 推送，断开后用 REST 轮询。以 USDT 计价，涨跌幅为滚动 24 小时。日线按 UTC 划分，当前日线可能变化。 |
| 腾讯证券 | 每 15 秒查询一次。按美东报价时间比较常规行情与扩展报价，选择较新且可用的一条。涨跌幅采用对应接口字段，走势图只显示日线，不含独立的夜盘曲线。 |

展开面板中的时间为本机时间。盘前、盘后和夜盘取决于腾讯能否提供该标的的扩展时段报价。时段标签按报价时间分类，无法证明当前正在交易。黄色圆点表示来源标记延迟，超过 5 分钟显示「旧价」，休市也可能出现。断线时保留上次价格。无报价时请检查代码和网络。公开接口的可用性、覆盖和时效均无保证，交易前请核对券商报价。

## 开发

在安装了 .NET SDK 和 .NET Framework 4.8 Developer Pack 的 Windows 机器上运行 `dotnet build -c Release`。生成的 EXE 位于 `bin/Release/net48`。在可写的临时目录运行 `TickDock.exe --test` 可执行离线断言并生成示例图 preview.png。运行 `TickDock.exe --check` 会用默认标的联网约 22 秒，并将检查结果写入 check.txt。
