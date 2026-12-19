<div align="center">

<img src="./docs/images/icon.png" width="88" alt="">

# File Nexus Suite

**合并、转换、整理文件，批量重命名，一个窗口全部完成。**

![Windows](https://img.shields.io/badge/Windows-native-2F5FD0)
![C#](https://img.shields.io/badge/C%23-.NET%2010-2F5FD0)
[![License](https://img.shields.io/badge/license-MIT-2F5FD0)](./LICENSE)

[English](./README.md) · [한국어](./README_KO.md) · [日本語](./README_JA.md) · **简体中文** · [繁體中文](./README_ZH_TW.md)

<img src="./docs/images/zh_cn/demo.gif" width="860" alt="28 秒演示：拖入八个文件并合并，修复换行，为文件名添加标签，从列表中移除一个文件夹并重命名其余照片，最后用 Workflow 把七章制作成电子书">

</div>

File Nexus Suite 是一款 Windows 应用，适合经常处理大量文本文件的人：书稿、笔记、字幕、扫描文档、电子书。它把通常需要六个软件才能完成的工作集中到了一起。所有处理都在您自己的电脑上进行，不会上传任何文件。

## 下载

请从 [Releases](https://github.com/MerciHanrim/FileNexusSuite/releases/latest) 页面获取最新版本。面向 64 位 Windows 10 和 11 提供两种形式，都不需要另外安装其他软件。

| 文件 | 说明 |
|---|---|
| `FileNexusSuite_…_setup.exe` | 安装到您的用户账户，并添加到开始菜单。不需要管理员权限 |
| `FileNexusSuite_…_portable.zip` | 解压后运行 `FileNexusSuite.exe`，也可以放在 U 盘里使用。设置和结果保存在该文件夹中 |

安装版默认保存到 `文档\File Nexus Suite`，您也可以选择其他文件夹。卸载后，结果文件会保留在原处。

> [!NOTE]
> **首次启动时，可能会出现“Windows 已保护你的电脑”。** File Nexus Suite 是一个没有代码签名证书的小型免费项目，Windows 无法确认制作者，因此会显示这条提示。这并不表示发现了有害内容。
>
> 如果文件是从上述页面下载的，请点击**更多信息**，然后选择**仍要运行**。想确认是否为原始文件，可以在 PowerShell 中运行 `Get-FileHash <文件>`，将得到的 SHA-256 值与该页面上的值进行比较。全部源代码都在本仓库中公开。

## 七项功能

| | |
|---|---|
| **Text Merger** | 将多个文件合并为一个文本 |
| **Text Converter** | 将 TXT 转换为 EPUB，或将 EPUB 转换为 TXT |
| **Text Fixer** | 修复单个文本中错乱的换行，并标出每一处更改 |
| **Bulk Fixer** | 一次修复多个文件的换行 |
| **Tag Editor** | 添加或删除文件名中的 `[标签]` |
| **Batch Renamer** | 按规则重命名文件夹和文件并编号 |
| **Workflow** | 一键依次运行多项功能 |

## Text Merger

拖入文件，排好顺序，即可保存为一个文本。除了 TXT、Markdown、CSV、HTML 等文本文件，还能读取 DOCX、PDF、XLSX 和 HWPX。每个文件的编码都会自动识别，并在合并前显示出来。

<p align="center"><img src="./docs/images/zh_cn/text-merger.png" width="800" alt="显示八个文件及其编码的 Text Merger"></p>

## Text Converter

用文本文件制作电子书：填写书名和作者，并按分隔线或空行划分章节。选择一张图片，它就会成为封面。也可以反过来将 EPUB 转换为 TXT，并把书中的图片与文本一起保存。每个文件都会单独显示进度和结果。

<p align="center"><img src="./docs/images/zh_cn/text-converter.png" width="800" alt="将七个文件转换为 EPUB 后的 Text Converter"></p>

## Text Fixer 与 Bulk Fixer

从 PDF 或旧文档中复制的文字，常常会在句子中间断行。这两项功能可以把断开的行接起来，减少多余的空行，并拆分过长的段落。提供普通文档和小说两种预设；合并规则可以选择“韩语·其他”或“English”，也可以交给程序自动判断。

想对比一篇文字修复前后的差别，请使用 Text Fixer；要处理整个文件夹，请使用 Bulk Fixer。修复后的文字会保存为新文件，点击**继续处理**即可在下一项功能中直接打开，例如进行合并。

<p align="center"><img src="./docs/images/zh_cn/text-fixer.png" width="800" alt="并排显示原始文本与修复后的文本并标出更改的 Text Fixer"></p>

<p align="center"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="./docs/images/zh_cn/bulk-fixer-dark.png">
  <img src="./docs/images/zh_cn/bulk-fixer.png" width="800" alt="Bulk Fixer 修复七个文件后的界面，以及选项和预览">
</picture></p>

## Tag Editor

添加标签、删除标签，或用新标签替换旧标签。输入时，新名称会立即显示在原名称旁边，执行之前就能看到结果。

<p align="center"><img src="./docs/images/zh_cn/tag-editor.png" width="800" alt="并排显示原文件名与新名称的 Tag Editor"></p>

## Batch Renamer

用文件夹名加编号为照片命名，或者直接重命名文件夹。重复的名称会标为红色，在解决之前不会更改任何名称。误加的文件夹可以用 × 按钮逐个从列表中移除。

<p align="center"><img src="./docs/images/zh_cn/batch-renamer.png" width="800" alt="用文件夹名和编号为照片命名的 Batch Renamer"></p>

## Workflow

一键依次运行多项功能。添加书稿的各个章节后，它会校正换行、合并为一个文本，并制作成电子书，最后还可以给文件名加上标签。每个步骤都使用您在对应功能中最后设置的选项。原始文件只会被读取；如果某个步骤失败或您中途停止，则不会保存任何内容。

<p align="center"><img src="./docs/images/zh_cn/workflow.png" width="800" alt="用三个步骤把七个章节制作成一本电子书的 Workflow"></p>

## 放心使用

- **文件只保留在您的电脑上。** 本应用不使用网络。
- **合并、转换和修复都会生成新文件。** 如果已有同名文件，会先询问您。
- **重命名可以撤销**，中途停止时也一样。
- **遇到损坏的文件会提示您**，不会悄悄改动。

## 语言与主题

支持简体中文、繁体中文、英语、韩语和日语。主题有浅色和深色，也可以跟随 Windows 的设置。快捷键可以更改。

本文档和应用中的中文尚未经过母语者校对。如果发现不自然的表达，欢迎在 [Issues](https://github.com/MerciHanrim/FileNexusSuite/issues) 中告诉我们。

## 从源代码构建

需要 Windows 和 [.NET 10 SDK](https://dotnet.microsoft.com/download)。

```powershell
cd windows
dotnet run -c Release --project src/FileNexus.App
```

测试方法、代码结构以及与 v1 的区别，请参阅 [windows/README.md](./windows/README.md)（英文）。

## 仓库结构

| 文件夹 | 版本 | 状态 |
|---|---|---|
| [`windows/`](./windows) | v2，用 C# 和 WPF 编写的 Windows 原生应用 | 当前版本 |
| [`python/`](./python) | v1.1.4，Python 和 PySide6 | 已停止开发 |

更多内容（英文）：[项目的起源](./docs/STORY.md) · [v2 更新日志](./windows/CHANGELOG.md) · [v1 更新日志](./python/CHANGELOG.md) · [安全政策](./SECURITY.md)

## 许可证

[MIT 许可证](./LICENSE)。Copyright © 2026 Hanrim

本应用使用 .NET、AvalonEdit、PdfPig 和 UTF.Unknown 构建，安装程序使用 Inno Setup 制作。各自的许可证见[第三方声明](./windows/THIRD-PARTY-NOTICES.md)以及应用中的**设置 → 许可证**。
