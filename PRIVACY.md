# 数据与隐私 · [English](#english)

- 仅截图、内置公式复制与本地排版可离线工作。发起识别时，程序向所选接口发送图片、提示词和模型参数，密钥用于认证。剪贴板识别会发送整张图片。模型连接测试会发送内置示例。请确认你有权发送相关材料，了解服务商的数据留存政策。高精度复核还可能发送原图。
- 程序目录 Data 中的模型配置、历史和用量统计用当前 Windows 账户加密。历史与统计默认开启，可在软件设置关闭，关闭不清除既有数据。历史可含截图、源码和备选结果。用量按日期、接口和模型汇总。
- 偏好和快捷键为明文。截图目录的手工 PNG 未加密。Backup 包含敏感配置和历史副本，清空当前历史不会移除备份。系统剪贴板由 Windows 管理。
- 在设置中清空历史，在用量统计页清空统计。要彻底移除应用本地副本，请先退出并核对旧版、Data、Backup 与导出图片。公开反馈请使用脱敏示例。[GitHub Issues](https://github.com/01Lu/MathSnap/issues)

新增「软件设置 → 环境检测 → 剪贴板自检」。确认后会覆盖剪贴板，离线检查普通文本、TeX 和 MathML 写入与回读。遇到复制异常请在退出前保存报告，分享前检查进程名。侧栏新增自愿赞赏入口，点击可放大支付宝收款码。赞赏不影响功能。

## English

Run the offline clipboard test in Settings → Environment Check. After confirmation it replaces clipboard contents to test text, TeX and MathML. Save the report before exiting and check process names before sharing. The optional Alipay support card expands on click. No payment is required to use the features.

Capture-only mode, built-in copy tests and local rendering work offline. Recognition sends the image, prompt and model parameters to the selected provider using your credentials. Clipboard recognition sends the entire image. The connection test sends a synthetic example. A second transcription may send the original image. Only submit material you may share and check the provider’s retention policy.

Profiles, formula history (including images and alternate results) and usage counters in Data are encrypted for your Windows account. History and usage tracking are on by default. Disabling them does not erase past records. Usage is aggregated by date, endpoint and model.

Preferences, shortcuts and exported PNGs are not encrypted. Backups contain sensitive copies. Windows manages clipboard history. Clear history in Settings and usage in Statistics. To remove all local copies, exit and review Data, Backup, exports and old versions separately. Share only redacted examples in public [Issues](https://github.com/01Lu/MathSnap/issues).
