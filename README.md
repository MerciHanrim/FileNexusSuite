<div align="center">

<img src="./docs/images/icon.png" width="88" alt="">

# File Nexus Suite

**Merge, convert, tidy up and rename files, all in one window.**

![Windows](https://img.shields.io/badge/Windows-native-2F5FD0)
![C#](https://img.shields.io/badge/C%23-.NET%2010-2F5FD0)
[![License](https://img.shields.io/badge/license-MIT-2F5FD0)](./LICENSE)

**English** · [한국어](./README_KO.md) · [日本語](./README_JA.md) · [简体中文](./README_ZH_CN.md) · [繁體中文](./README_ZH_TW.md)

<img src="./docs/images/en/demo.gif" width="860" alt="A 28-second demo: eight files are dropped and merged, line breaks are fixed, tags are added to file names, one folder is taken out of the list and the photos of the others are renamed, and a workflow makes an e-book of seven chapters">

</div>

File Nexus Suite is a Windows app for people who work with many text files: manuscripts, notes, subtitles, scans, e-books. It does six jobs that usually take six programs, and it does them on your own computer. Nothing is uploaded.

## Download

Get the newest version from the [Releases](https://github.com/MerciHanrim/FileNexusSuite/releases/latest) page. There are two forms for 64-bit Windows 10 and 11, and nothing else has to be installed for either:

| File | For whom |
|---|---|
| `FileNexusSuite_…_setup.exe` | Installs the app for your user account and adds it to the Start menu. No administrator rights needed |
| `FileNexusSuite_…_portable.zip` | Unpack it and start `FileNexusSuite.exe`, also from a USB drive. Settings and results stay in its folder |

The installed app saves to `Documents\File Nexus Suite` unless you choose another folder. Uninstalling it leaves your results where they are.

> [!NOTE]
> **Windows may show "Windows protected your PC" at the first start.** File Nexus Suite is a small free project without a code signing certificate, so Windows does not know who made it. The message does not mean that something harmful was found.
>
> If you downloaded the file from the page above, choose **More info** and then **Run anyway**. To be sure that it is the original, compare its SHA-256 value with the one on that page: `Get-FileHash <file>` in PowerShell shows it. The complete source code is in this repository.

## What it does

| | |
|---|---|
| **Text Merger** | Joins many files into one text |
| **Text Converter** | Turns TXT into EPUB, and EPUB back into TXT |
| **Text Fixer** | Repairs broken lines in one text and shows every change |
| **Bulk Fixer** | Repairs broken lines in many files at once |
| **Tag Editor** | Adds or removes `[tags]` in file names |
| **Batch Renamer** | Renames and numbers folders and files by a rule |
| **Workflow** | Runs several of these in a row with one click |

## Text Merger

Drop in files in any order, arrange them and save one text. It reads TXT, Markdown, CSV, HTML and other text files as well as DOCX, PDF, XLSX and HWPX. The encoding of every file is detected and shown before you merge.

<p align="center"><img src="./docs/images/en/text-merger.png" width="800" alt="Text Merger with eight files and their encodings"></p>

## Text Converter

Make an e-book from a text file, with a title, an author and chapters split by separator lines or blank lines. Choose an image and it becomes the cover. The other direction works too, and can save the images of the book next to the text. Every file shows its own progress and result.

<p align="center"><img src="./docs/images/en/text-converter.png" width="800" alt="Text Converter after converting seven files to EPUB"></p>

## Text Fixer and Bulk Fixer

Text copied from a PDF or an old document often breaks in the middle of a sentence. The fixers join those lines, reduce extra blank lines and split paragraphs that are too long. There are presets for documents and for novels, and rules for Korean and for English.

Use Text Fixer to compare one text before and after, and Bulk Fixer for a whole folder. The corrected texts are saved as new files, and **Continue with…** opens them in the next function, for example to merge them.

<p align="center"><img src="./docs/images/en/text-fixer.png" width="800" alt="Text Fixer showing the original and the fixed text side by side with the changes marked"></p>

<p align="center"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="./docs/images/en/bulk-fixer-dark.png">
  <img src="./docs/images/en/bulk-fixer.png" width="800" alt="Bulk Fixer with seven corrected files, the options and a preview">
</picture></p>

## Tag Editor

Add tags, remove them or replace old ones with new ones. The new names appear next to the old ones while you type, so you see the result before anything is renamed.

<p align="center"><img src="./docs/images/en/tag-editor.png" width="800" alt="Tag Editor showing the old and new file names side by side"></p>

## Batch Renamer

Give photos the name of their folder and a number, or rename the folders themselves. Names that would collide are marked in red, and nothing is renamed until they are solved. A folder added by mistake can be taken out of the list with its × button.

<p align="center"><img src="./docs/images/en/batch-renamer.png" width="800" alt="Batch Renamer numbering photos by the name of their folder"></p>

## Workflow

Run several functions in a row with one click. Add the chapters of a manuscript, and Workflow fixes the line breaks, merges them into one text and makes an e-book of it. A tag can be added to the name at the end. Each step uses the options you last set in its own function. Your files are only read, and nothing is saved if a step fails or you stop.

<p align="center"><img src="./docs/images/en/workflow.png" width="800" alt="Workflow after turning seven chapters into one e-book in three steps"></p>

## Made to be safe

- **Your files stay on your computer.** The app does not use the network.
- **Merging, converting and correcting create new files.** If a file with the same name exists, you are asked first.
- **Renaming can be undone**, also when you stopped it halfway.
- **Damaged files are reported**, not silently changed.

## Languages and themes

The app speaks English, Korean, Japanese, Simplified Chinese and Traditional Chinese. It comes in light and dark and can follow the setting of Windows. The shortcuts can be changed.

## Building from source

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
cd windows
dotnet run -c Release --project src/FileNexus.App
```

Tests, the structure of the code and everything that differs from v1 are described in [windows/README.md](./windows/README.md).

## In this repository

| Folder | Version | Status |
|---|---|---|
| [`windows/`](./windows) | v2, native Windows app in C# and WPF | Current version |
| [`python/`](./python) | v1.1.4, Python and PySide6 | Finished, no further development |

More to read: [how the project began](./docs/STORY.md) · [changes in v2](./windows/CHANGELOG.md) · [changes in v1](./python/CHANGELOG.md) · [security policy](./SECURITY.md)

## License

[MIT License](./LICENSE). Copyright © 2026 Hanrim

The app is built with .NET, AvalonEdit, PdfPig and UTF.Unknown, and its installer with Inno Setup. Their licenses are in the [third-party notices](./windows/THIRD-PARTY-NOTICES.md) and in the app under **Settings → License**.
