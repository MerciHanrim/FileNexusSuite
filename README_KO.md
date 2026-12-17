<div align="center">

<img src="./docs/images/icon.png" width="88" alt="">

# File Nexus Suite

**파일을 합치고, 변환하고, 다듬고, 이름까지 바꾸는 일을 한 창에서.**

![Windows](https://img.shields.io/badge/Windows-native-2F5FD0)
![C#](https://img.shields.io/badge/C%23-.NET%2010-2F5FD0)
[![License](https://img.shields.io/badge/license-MIT-2F5FD0)](./LICENSE)

[English](./README.md) · **한국어**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="./docs/images/ko/bulk-fixer-dark.png">
  <img src="./docs/images/ko/bulk-fixer.png" width="860" alt="파일 일곱 개를 교정한 Bulk Fixer 화면과 옵션, 미리보기">
</picture>

</div>

File Nexus Suite는 원고, 메모, 자막, 스캔 문서, 전자책처럼 텍스트 파일을 많이 다루는 분을 위한 Windows 앱입니다. 프로그램 여섯 개를 오가며 하던 일을 하나로 모았습니다. 모든 작업은 내 컴퓨터에서 이루어지며 파일을 어디에도 올리지 않습니다.

> [!NOTE]
> 버전 2는 새로 만든 Windows 네이티브 앱이며 아직 개발 중입니다. 출시 전까지 [Releases](https://github.com/MerciHanrim/FileNexusSuite/releases) 페이지에서는 Python으로 만든 마지막 버전 v1.1.4를 받을 수 있습니다.

## 여섯 가지 기능

| | |
|---|---|
| **Text Merger** | 여러 파일을 텍스트 하나로 병합 |
| **Text Converter** | TXT를 EPUB으로, EPUB을 TXT로 변환 |
| **Text Fixer** | 글 하나의 깨진 줄바꿈을 교정하고 바뀐 곳을 표시 |
| **Bulk Fixer** | 여러 파일의 줄바꿈을 한꺼번에 교정 |
| **Tag Editor** | 파일명의 `[태그]`를 추가하거나 제거 |
| **Batch Renamer** | 폴더와 파일의 이름을 규칙에 따라 바꾸고 번호 매기기 |

## Text Merger

파일을 끌어다 놓고 순서를 정하면 텍스트 하나로 저장합니다. TXT, Markdown, CSV, HTML 같은 텍스트 파일은 물론 DOCX, PDF, XLSX, HWPX도 읽습니다. 파일마다 인코딩을 찾아내 병합하기 전에 보여줍니다.

<p align="center"><img src="./docs/images/ko/text-merger.png" width="800" alt="파일 여덟 개와 각각의 인코딩이 보이는 Text Merger"></p>

## Text Converter

텍스트 파일로 전자책을 만듭니다. 제목과 저자를 넣고, 구분선이나 빈 줄을 기준으로 챕터를 나눌 수 있습니다. 이미지를 고르면 표지로 들어갑니다. 반대로 EPUB을 TXT로 바꿀 수도 있고, 이때 책 속 이미지를 텍스트 옆에 함께 저장할 수 있습니다. 진행 상황과 결과는 파일마다 따로 표시됩니다.

<p align="center"><img src="./docs/images/ko/text-converter.png" width="800" alt="파일 일곱 개를 EPUB으로 변환한 Text Converter"></p>

## Text Fixer와 Bulk Fixer

PDF나 오래된 문서에서 옮겨 온 글은 문장 중간에서 줄이 끊어지곤 합니다. 두 기능은 끊어진 줄을 잇고, 지나친 빈 줄을 줄이고, 너무 긴 단락을 나눕니다. 일반 문서와 소설에 맞춘 프리셋이 있고, 한국어와 영어의 규칙을 따로 적용합니다.

글 하나를 교정 전후로 비교하려면 Text Fixer를, 폴더째 처리하려면 Bulk Fixer를 쓰세요. 교정한 글은 새 파일로 저장하고, **이어서 작업**을 누르면 병합 같은 다음 기능에서 바로 열립니다.

<p align="center"><img src="./docs/images/ko/text-fixer.png" width="800" alt="원본과 교정본을 나란히 놓고 바뀐 곳을 표시한 Text Fixer"></p>

## Tag Editor

태그를 붙이고, 떼고, 새 태그로 바꿉니다. 입력하는 동안 바뀔 이름이 원래 이름 옆에 바로 나타나므로 결과를 확인한 뒤에 실행할 수 있습니다.

<p align="center"><img src="./docs/images/ko/tag-editor.png" width="800" alt="원래 이름과 바뀔 이름을 나란히 보여주는 Tag Editor"></p>

## Batch Renamer

사진에 폴더 이름과 번호를 붙이거나 폴더 이름 자체를 바꿉니다. 겹치는 이름은 빨갛게 표시하며, 해결하기 전에는 아무것도 바꾸지 않습니다.

<p align="center"><img src="./docs/images/ko/batch-renamer.png" width="800" alt="사진에 폴더 이름과 번호를 붙이는 Batch Renamer"></p>

## 안심하고 쓸 수 있게

- **파일은 내 컴퓨터에만 있습니다.** 앱은 네트워크를 쓰지 않습니다.
- **병합, 변환, 교정은 새 파일을 만듭니다.** 같은 이름의 파일이 있으면 먼저 물어봅니다.
- **이름 변경은 되돌릴 수 있습니다.** 중간에 멈췄을 때도 마찬가지입니다.
- **손상된 파일은 알려줍니다.** 말없이 바꾸지 않습니다.

## 언어와 테마

한국어, 영어, 일본어, 중국어 간체, 중국어 번체를 지원합니다. 테마는 화이트와 다크가 있고 Windows 설정을 따라가게 할 수도 있습니다. 단축키도 바꿀 수 있습니다.

## 직접 빌드하기

Windows와 [.NET 10 SDK](https://dotnet.microsoft.com/download)가 필요합니다.

```powershell
cd windows
dotnet run -c Release --project src/FileNexus.App
```

테스트 방법과 코드 구조, v1과 다른 점은 [windows/README_KO.md](./windows/README_KO.md)에 있습니다.

## 저장소 구성

| 폴더 | 버전 | 상태 |
|---|---|---|
| [`windows/`](./windows) | v2, C#과 WPF로 만든 Windows 네이티브 앱 | 개발 중 |
| [`python/`](./python) | v1.1.4, Python과 PySide6 | 개발 종료 |

더 읽을거리: [프로젝트의 시작](./python/docs/STORY.md) · [v1의 변경 기록](./python/CHANGELOG_KO.md) · [보안 정책](./SECURITY_KO.md)

## 라이선스

[MIT 라이선스](./LICENSE). Copyright © 2026 Hanrim
