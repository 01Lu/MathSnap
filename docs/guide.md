# 安装、使用与常见问题 · [English](#english)

## v1.1.2

新增「软件设置 → 环境检测 → 剪贴板自检」。确认后会覆盖剪贴板，离线检查普通文本、TeX 和 MathML 写入与回读。遇到复制异常请在退出前保存报告，分享前检查进程名。侧栏新增自愿赞赏入口，点击可放大支付宝收款码。赞赏不影响功能。

Run the offline clipboard test in Settings → Environment Check. After confirmation it replaces clipboard contents to test text, TeX and MathML. Save the report before exiting and check process names before sharing. The optional Alipay support card expands on click. No payment is required to use the features.

## v1.1.1

框选后可移动或拖动八个控制点，确认或按 Enter 才提交，Esc 取消。改进了中文分段、上下标和粗体粘贴。校对时可选中符号加粗。分段大括号显示异常时，在「软件设置 → 环境检测」选择样本 51，切换分段括号 A/B 后重新复制。

Move or resize the selection before confirming with Enter. Press Esc to cancel. Improved MathType paste for Chinese cases, subscripts and bold symbols. Select a symbol to apply bold in review. Try sample 51 in Environment Check to switch between two brace layouts.



## 安装

在 [发行页](https://github.com/01Lu/MathSnap/releases/latest) 下载便携 ZIP 或安装程序，选择有写入权限的目录。也可下载 SHA256.txt，使用 PowerShell 的 `Get-FileHash -Algorithm SHA256 -LiteralPath '.\MathSnap-v1.1.2-Portable.zip'` 与对应文件的摘要比对。程序未签名。安装器在所选父目录下新建 MathSnap，拒绝覆盖已有目录。升级前退出并备份，保留 Data、Backup 和截图。

## 识别

1. 「模型管理」选择 DeepSeek 模板或自定义接口。填入服务商提供的匹配密钥、视觉模型 ID 和 HTTPS 地址，如 `https://example.com/v1`。保留服务要求的路径。支持 OpenAI 兼容的非流式 Chat Completions 和 Base64 图片。仅回环地址允许 HTTP 或无密钥。
2. 「测试图片识别」可能收费。核对圆方程后保存。Alt + Q 框选识别，Alt + W 先校对，Alt + E 发送剪贴板图片，Alt + R 查看上次结果。冲突时以软件显示为准。
3. 在 MathType 编辑窗口粘贴。若只显示文字，在环境检测切换美元符号或行间模式。Ctrl + Enter 可在校对页复制。备份在「软件设置 → 数据与隐私」，恢复后需重新启动。

![通用设置](images/settings.png)

### 常见问题

- **401？** 检查服务地址和密钥是否匹配，勿把密钥发到 Issues。
- **没有自动复制？** 检查校对模式、剪贴板是否在等待期间改变、两次识别是否冲突。
- **为什么两次结果不同？** 优化副本和原图可能产生不同写法。逐项对照，确认后再复制。

![两次识别有差异的模拟案例](images/review.png)

[完整说明](../使用说明.md) · [隐私](../PRIVACY.md)

## English

Download the portable ZIP or installer from [Releases](https://github.com/01Lu/MathSnap/releases/latest). Compare the SHA-256 digest with SHA256.txt using PowerShell Get-FileHash. The builds are unsigned. Extract to a writable folder or select a parent folder for a new MathSnap installation. Exit and back up before upgrading. Keep Data, Backup and 截图.

In 模型管理, use the DeepSeek preset or an OpenAI-compatible non-streaming Chat Completions endpoint with Base64 vision support. Use the provider’s HTTPS base URL (include /v1 if required), matching key and vision model ID. Only loopback may use HTTP or omit authentication. The sample image test may incur fees. Check the circle equation and save.

Alt + Q captures, Alt + W opens review, Alt + E submits the clipboard image, Alt + R recalls the last result. Check the displayed bindings if a shortcut is taken. Use Ctrl + Enter to copy in review, then Ctrl + V in MathType. Backups are under 软件设置 → 数据与隐私. Restart after restoring.

**FAQ**　For 401, check the endpoint and credentials privately. If TeX appears as text, try dollar signs or display delimiters in 环境检测. Automatic copying may pause during review, after clipboard changes or when two results disagree. Check symbols before copying.
