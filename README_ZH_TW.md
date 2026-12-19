<div align="center">

<img src="./docs/images/icon.png" width="88" alt="">

# File Nexus Suite

**合併、轉換、整理檔案，批次重新命名，一個視窗全部完成。**

![Windows](https://img.shields.io/badge/Windows-native-2F5FD0)
![C#](https://img.shields.io/badge/C%23-.NET%2010-2F5FD0)
[![License](https://img.shields.io/badge/license-MIT-2F5FD0)](./LICENSE)

[English](./README.md) · [한국어](./README_KO.md) · [日本語](./README_JA.md) · [简体中文](./README_ZH_CN.md) · **繁體中文**

<img src="./docs/images/zh_tw/demo.gif" width="860" alt="28 秒示範：拖入八個檔案並合併，修復換行，為檔名加上標籤，從清單中移除一個資料夾並重新命名其餘照片，最後用 Workflow 把七章製作成電子書">

</div>

File Nexus Suite 是一款 Windows 應用程式，適合經常處理大量文字檔的人：書稿、筆記、字幕、掃描文件、電子書。它把通常需要六個軟體才能完成的工作集中在一起。所有處理都在您自己的電腦上進行，不會上傳任何檔案。

## 下載

請從 [Releases](https://github.com/MerciHanrim/FileNexusSuite/releases/latest) 頁面取得最新版本。針對 64 位元 Windows 10 和 11 提供兩種形式，都不需要另外安裝其他軟體。

| 檔案 | 說明 |
|---|---|
| `FileNexusSuite_…_setup.exe` | 安裝到您的使用者帳戶，並加入開始功能表。不需要系統管理員權限 |
| `FileNexusSuite_…_portable.zip` | 解壓縮後執行 `FileNexusSuite.exe`，也可以放在隨身碟中使用。設定和結果會保存在該資料夾中 |

安裝版預設儲存到 `文件\File Nexus Suite`，您也可以選擇其他資料夾。解除安裝後，結果檔案會保留在原處。

> [!NOTE]
> **第一次啟動時，可能會出現「Windows 已保護您的電腦」。** File Nexus Suite 是一個沒有程式碼簽章憑證的小型免費專案，Windows 無法確認製作者，因此會顯示這則訊息。這並不表示發現了有害內容。
>
> 如果檔案是從上述頁面下載的，請點選**其他資訊**，然後選擇**仍要執行**。想確認是否為原始檔案，可以在 PowerShell 中執行 `Get-FileHash <檔案>`，將得到的 SHA-256 值與該頁面上的值互相比對。全部原始碼都在本儲存庫中公開。

## 七項功能

| | |
|---|---|
| **Text Merger** | 將多個檔案合併為一個文字檔 |
| **Text Converter** | 將 TXT 轉換為 EPUB，或將 EPUB 轉換為 TXT |
| **Text Fixer** | 修復單一文字中錯亂的換行，並標出每一處變更 |
| **Bulk Fixer** | 一次修復多個檔案的換行 |
| **Tag Editor** | 新增或移除檔名中的 `[標籤]` |
| **Batch Renamer** | 依規則重新命名資料夾和檔案並編號 |
| **Workflow** | 一鍵依序執行多項功能 |

## Text Merger

拖入檔案，排好順序，即可儲存為一個文字檔。除了 TXT、Markdown、CSV、HTML 等文字檔，還能讀取 DOCX、PDF、XLSX 和 HWPX。每個檔案的編碼都會自動辨識，並在合併前顯示出來。

<p align="center"><img src="./docs/images/zh_tw/text-merger.png" width="800" alt="顯示八個檔案及其編碼的 Text Merger"></p>

## Text Converter

用文字檔製作電子書：填寫書名和作者，並依分隔線或空行劃分章節。選擇一張圖片，它就會成為封面。也可以反過來將 EPUB 轉換為 TXT，並把書中的圖片與文字一起儲存。每個檔案都會個別顯示進度和結果。

<p align="center"><img src="./docs/images/zh_tw/text-converter.png" width="800" alt="將七個檔案轉換為 EPUB 後的 Text Converter"></p>

## Text Fixer 與 Bulk Fixer

從 PDF 或舊文件複製的文字，常常會在句子中間斷行。這兩項功能可以把斷開的行接起來，減少多餘的空行，並拆分過長的段落。提供一般文件和小說兩種預設；合併規則可以選擇「韓語·其他」或「English」，也可以交給程式自動判斷。

想比較一篇文字修復前後的差別，請使用 Text Fixer；要處理整個資料夾，請使用 Bulk Fixer。修復後的文字會儲存為新檔案，點選**繼續處理**即可在下一項功能中直接開啟，例如進行合併。

<p align="center"><img src="./docs/images/zh_tw/text-fixer.png" width="800" alt="並排顯示原始文字與修復後文字並標出變更的 Text Fixer"></p>

<p align="center"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="./docs/images/zh_tw/bulk-fixer-dark.png">
  <img src="./docs/images/zh_tw/bulk-fixer.png" width="800" alt="Bulk Fixer 修復七個檔案後的畫面，以及選項和預覽">
</picture></p>

## Tag Editor

新增標籤、移除標籤，或用新標籤取代舊標籤。輸入時，新名稱會立即顯示在原名稱旁邊，執行之前就能看到結果。

<p align="center"><img src="./docs/images/zh_tw/tag-editor.png" width="800" alt="並排顯示原檔名與新名稱的 Tag Editor"></p>

## Batch Renamer

用資料夾名稱加編號為照片命名，或者直接重新命名資料夾。重複的名稱會標為紅色，在解決之前不會變更任何名稱。誤加的資料夾可以用 × 按鈕逐一從清單中移除。

<p align="center"><img src="./docs/images/zh_tw/batch-renamer.png" width="800" alt="用資料夾名稱和編號為照片命名的 Batch Renamer"></p>

## Workflow

一鍵依序執行多項功能。加入書稿的各個章節後，它會校正換行、合併為一個文字檔，並製作成電子書，最後還可以為檔名加上標籤。每個步驟都使用您在對應功能中最後設定的選項。原始檔案只會被讀取；如果某個步驟失敗或您中途停止，則不會儲存任何內容。

<p align="center"><img src="./docs/images/zh_tw/workflow.png" width="800" alt="用三個步驟把七個章節製作成一本電子書的 Workflow"></p>

## 放心使用

- **檔案只保留在您的電腦上。** 本應用程式不使用網路。
- **合併、轉換和修復都會產生新檔案。** 如果已有同名檔案，會先詢問您。
- **重新命名可以復原**，中途停止時也一樣。
- **遇到損壞的檔案會通知您**，不會默默更動。

## 語言與主題

支援繁體中文、簡體中文、英文、韓文和日文。主題有淺色和深色，也可以跟隨 Windows 的設定。快速鍵可以變更。

本文件和應用程式中的中文尚未經過母語人士校對。如果發現不自然的用語，歡迎在 [Issues](https://github.com/MerciHanrim/FileNexusSuite/issues) 中告訴我們。

## 從原始碼建置

需要 Windows 和 [.NET 10 SDK](https://dotnet.microsoft.com/download)。

```powershell
cd windows
dotnet run -c Release --project src/FileNexus.App
```

測試方法、程式碼結構以及與 v1 的差異，請參閱 [windows/README.md](./windows/README.md)（英文）。

## 儲存庫結構

| 資料夾 | 版本 | 狀態 |
|---|---|---|
| [`windows/`](./windows) | v2，以 C# 和 WPF 撰寫的 Windows 原生應用程式 | 目前版本 |
| [`python/`](./python) | v1.1.4，Python 和 PySide6 | 已停止開發 |

更多內容（英文）：[專案的起源](./docs/STORY.md) · [v2 變更記錄](./windows/CHANGELOG.md) · [v1 變更記錄](./python/CHANGELOG.md) · [安全性政策](./SECURITY.md)

## 授權

[MIT 授權](./LICENSE)。Copyright © 2026 Hanrim

本應用程式使用 .NET、AvalonEdit、PdfPig 和 UTF.Unknown 建置，安裝程式使用 Inno Setup 製作。各自的授權條款請見[第三方聲明](./windows/THIRD-PARTY-NOTICES.md)以及應用程式中的**設定 → 授權**。
