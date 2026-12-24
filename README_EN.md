![MathSnap](docs/images/banner.svg)

<p align="center"><b>Windows x64　 ·　 v1.1.2　 ·　 C# / WPF　 ·　 Source available</b></p>

[简体中文](README.md) · **English**　｜　[Download](https://github.com/01Lu/MathSnap/releases/latest) · [Guide](docs/guide.md#english) · [Issues & licensing](https://github.com/01Lu/MathSnap/issues)

# MathSnap

Select an equation in a paper, then press **Ctrl + V** in an open MathType equation editor to paste the recognized TeX. You can also review the result alongside the screenshot or copy LaTeX or Markdown. The desktop UI is in Simplified Chinese.

![Home with synthetic examples](docs/images/home.png)


Move or resize the selection before confirming with Enter. Press Esc to cancel. Improved MathType paste for Chinese cases, subscripts and bold symbols. Select a symbol to apply bold in review. Try sample 51 in Environment Check to switch between two brace layouts.

Run the offline clipboard test in Settings → Environment Check. After confirmation it replaces clipboard contents to test text, TeX and MathML. Save the report before exiting and check process names before sharing. The optional Alipay support card expands on click. No payment is required to use the features.

## Quick start

1. Download the ZIP labeled **Portable** from [Releases](https://github.com/01Lu/MathSnap/releases/latest). Extract it before running `MathSnap.exe`. Alternatively, choose the installer labeled **Setup**. GitHub’s Source code archives require compilation.
2. Open Settings → Environment check (软件设置 → 环境检测). Copy a built-in example and edit the denominator in MathType. This works offline.
3. Configure your own vision provider under 模型管理. Use the shortcut displayed on the home screen and select one equation.

**Privacy and costs**　Remote recognition sends the selected image and prompt to your chosen provider. Bring your own credentials. Requests may cost money. Encrypted local history is on by default and can be disabled. [Privacy details](PRIVACY.md#english)

| Mode | Max requests | Behavior |
| --- | ---: | --- |
| Fast | 1 | Sends the original image |
| Standard (default) | 1 | Applies configured image adjustments |
| High accuracy | 2 | Independently transcribes the original with the same model and flags disagreements |

![Selection example](docs/images/capture.png)

Review signs, scripts and matrix entries before using a result. Two identical responses may still be wrong. MathSnap copies TeX text whose rendering depends on the editor. Features include keyboard shortcuts, tray controls, local previews, favorites, encrypted history, backup and estimated token costs.

## Build and test

Use Windows 10/11 x64, .NET Framework 4.8 and PowerShell. From the repository root run the following commands. Packaging is optional.

```powershell
.\build.ps1
.\build.ps1 -Test | Tee-Object -FilePath build/test-log.txt
.\release.ps1
```

The tests use synthetic images, an isolated clipboard and loopback servers. They temporarily register global shortcuts. Packaging creates files in `dist/` and refuses to overwrite existing packages.

[Guide & FAQ](docs/guide.md#english) · [Contributing](CONTRIBUTING.md) · [Changes](CHANGELOG.md) · [License](LICENSE)

© 2026 01Lu. Source available for free personal noncommercial use, study and noncommercial research. Commercial use requires prior written permission. Independent project, unaffiliated with DeepSeek or MathType.
