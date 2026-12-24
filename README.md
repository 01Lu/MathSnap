![MathSnap](docs/images/banner.svg)

<p align="center"><b>Windows x64　 ·　 v1.1.2　 ·　 C# / WPF　 ·　 Source available</b></p>

**简体中文** · [English](README_EN.md)　｜　[下载最新版](https://github.com/01Lu/MathSnap/releases/latest)　｜　[使用指南](docs/guide.md)　｜　[反馈与商业授权](https://github.com/01Lu/MathSnap/issues)

# MathSnap 公式快截

读论文时遇到想引用的公式，按快捷键框选，识别后切到 MathType 编辑窗口按 **Ctrl + V**。也可以复制 LaTeX 或 Markdown，在粘贴前对照原图逐个检查符号。

![主界面，使用合成样本](docs/images/home.png)


框选后可移动或拖动八个控制点，确认或按 Enter 才提交，Esc 取消。改进了中文分段、上下标和粗体粘贴。校对时可选中符号加粗。分段大括号显示异常时，在「软件设置 → 环境检测」选择样本 51，切换分段括号 A/B 后重新复制。

新增「软件设置 → 环境检测 → 剪贴板自检」。确认后会覆盖剪贴板，离线检查普通文本、TeX 和 MathML 写入与回读。遇到复制异常请在退出前保存报告，分享前检查进程名。侧栏新增自愿赞赏入口，点击可放大支付宝收款码。赞赏不影响功能。

## 第一次使用

1. 从 [Releases](https://github.com/01Lu/MathSnap/releases/latest) 下载带「Portable」的 ZIP，完整解压后运行 `MathSnap.exe`，或选择安装程序。GitHub 自动生成的 Source code 压缩包需要编译。
2. 打开「软件设置 → 环境检测」，复制内置测试公式，在 MathType 中试着修改分母。这个步骤无需联网。
3. 在「模型管理」配置自己的视觉模型，再用首页显示的快捷键截图。请只截取一条公式。

**费用与隐私**　远程识别会发送图片和提示词给你选择的服务商。需要自己的 API 凭据，调用可能收费。高精度模式最多发送两次。历史默认加密保存，可关闭。[了解数据处理](PRIVACY.md)

## 选择识别方式

| 模式 | 请求上限 | 适用情况 |
| --- | ---: | --- |
| 极速 | 1 | 清晰截图，直接发送原图 |
| 标准（默认） | 1 | 日常论文，按设置优化图片 |
| 高精度 | 2 | 复杂公式，用同一模型复核，分歧时手动选取 |

![框选示例](docs/images/capture.png)

支持快捷键、托盘提示、校对与缩放、星标与检索、本机备份和按模型估算费用。识别可能有误，尤其请检查负号、上下标和矩阵。复制的是 TeX 文本，最终可编辑性取决于目标编辑器。

## 构建与验证

Windows 10/11 x64、.NET Framework 4.8、PowerShell。在仓库根目录运行，打包步骤可选。

```powershell
.\build.ps1
.\build.ps1 -Test | Tee-Object -FilePath build/test-log.txt
.\release.ps1
```

编译生成 `MathSnap.exe`。测试使用合成图、隔离剪贴板和本机模拟接口，短暂注册全局快捷键。打包输出到 `dist/`，拒绝覆盖已有包。详见 [贡献指南](CONTRIBUTING.md)。

[操作与常见问题](docs/guide.md) · [更新日志](CHANGELOG.md) · [许可条款](LICENSE_CN.md)

© 2026 01Lu。源码公开，个人非商业使用及非商业科研学习免费。商业使用须事先取得书面授权。项目独立开发，与 DeepSeek、MathType 官方无隶属关系。
