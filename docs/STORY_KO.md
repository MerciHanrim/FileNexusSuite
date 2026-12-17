# File Nexus Suite 이야기

[English](./STORY.md) · **한국어**

작은 도구 다섯 개가 어떻게 하나의 앱이 되었는지, 그 앱을 어떻게 처음부터 다시 만들었는지, 그리고 처음부터 지켜 온 두 가지 원칙에 대한 이야기입니다.

## 작은 도구 다섯 개

File Nexus Suite는 처음부터 하나의 앱이 아니었습니다. [Hanrim](https://github.com/MerciHanrim)이 직접 쓰려고 한 가지 일만 하는 도구를 하나씩 만들다 보니, 어느새 다섯 개가 되었습니다.

| 처음의 도구 | 지금의 기능 |
|---|---|
| ![Forest of Letters](images/story/forest_of_letters_v1.2.7.png)<br>**Forest of Letters** (활자의 숲) v1.2.7 | Text Merger |
| ![Alchemy of Words](images/story/alchemy_of_words_v2.0.10.png)<br>**Alchemy of Words** (언어 연금술) v2.0.10 | Text Converter |
| ![River of Names](images/story/river_of_names_v2.0.8.png)<br>**River of Names** (흐르는 이름의 강) v2.0.8 | Tag Editor |
| ![Folder & File Batch Renamer](images/story/batch_renamer_v2.1.0.png)<br>**Folder & File Batch Renamer** v2.1.0 | Batch Renamer |
| ![Text Fixer](images/story/text_fixer_v0.1.0.png)<br>**Text Fixer** (Garden of Lines, 줄의 정원) v0.1.0 | Text Fixer |

도구마다 생김새도, 단축키도, 출력 폴더도 달랐습니다. 모두 날마다 쓰다 보니 이 창 저 창을 오가는 일이 점점 번거로워졌습니다. "하나로 합치면 어떨까?" 하는 생각에서 File Nexus Suite가 시작되었습니다.

## 하나의 앱으로

다섯 도구를 한곳에 모으면서 PyQt5에서 PySide6로 옮겼습니다. Folder & File Batch Renamer에서 처음 시도한 색상 테마는 앱 전체의 모습이 되었습니다.

뜻밖의 수확도 있었습니다. Text Fixer가 다른 도구들과 나란히 놓이자 "파일 하나가 아니라 폴더를 통째로 교정할 수 있다면?" 하는 생각이 자연스럽게 떠올랐습니다. 그렇게 여섯 번째 기능 **Bulk Fixer**가 태어났습니다. 여섯 기능 가운데 따로 쓰던 도구가 아니었던 것은 Bulk Fixer뿐입니다.

2026년 4월, 한국어를 읽지 못하는 사람도 쓸 수 있도록 다섯 언어로 공개했습니다.

## 다시 한번, 처음부터

2026년 12월, C#과 WPF로 Windows 네이티브 앱을 새로 만들었습니다. Python 버전은 v1.1.4로 마무리하고 v2.0.0이 그 자리를 이었습니다.

- **이름은 이어 갑니다.** 여섯 기능이 그대로이므로 여전히 File Nexus Suite입니다. 새로 만들었다는 사실은 버전 번호로 나타냈습니다.
- **v1을 기준으로 삼았습니다.** 같은 파일을 넣고 새 코드와 Python 코드의 결과를 비교했습니다. 일부러 다르게 한 점은 [모두 적어 두었습니다](../windows/README_KO.md#v113과-일부러-다르게-한-점).
- **비교는 v1에도 도움이 되었습니다.** 그 과정에서 v1의 결함도 드러났습니다. 결과물이 사라지거나 덮어써질 수 있는 것도 있어서, 끝내기 전에 마지막 업데이트로 고쳤습니다.
- **모습은 새로워졌습니다.** 아홉 가지 색상 테마 대신 밝은 테마와 어두운 테마를 둡니다.

Python 소스는 [`python`](../python) 폴더에 그대로 있습니다.

## 두 가지 원칙

파일 여러 개를 한 번에 바꾸는 도구는 파일 여러 개를 한 번에 망가뜨릴 수도 있습니다. 그래서 v1에서 세운 두 가지 원칙을 지금도 지킵니다.

1. **먼저 보여 줍니다.** 이름을 바꾸기 전에 새 이름이 목록에 나타납니다. Text Fixer는 원본과 결과를 나란히 보여 줍니다.
2. **되돌릴 수 있게 합니다.** 바꾼 이름은 되돌릴 수 있습니다. 병합하거나 변환한 파일은 실행 취소하면 휴지통으로 갑니다.

여기에서 다른 약속도 나옵니다.

- 병합, 변환, 교정은 새 파일을 만듭니다. 같은 이름의 파일이 있으면 먼저 묻습니다.
- 교정한 파일은 이름에 `[Fixed]`가 붙어, 확인할 파일을 바로 알아볼 수 있습니다.
- 손상된 텍스트 파일은 알려 줍니다. Bulk Fixer는 어디가 손상되었는지 리포트를 남기고, 심하게 손상된 파일은 건드리지 않습니다.

많은 파일을 교정할 때는 이 순서를 권합니다. **Text Fixer**로 하나를 먼저 시험하고, 나머지를 **Bulk Fixer**로 처리합니다. 결과를 살펴본 뒤 **Tag Editor**로 이름에서 `[Fixed]`를 지웁니다.

## 만드는 방법

Hanrim이 기획하고, 모습과 동작을 정하고, 직접 써 보며 모든 결정을 승인합니다. 코드는 Anthropic의 AI인 Claude와 함께 쓰며, 분석과 테스트도 Claude가 맡습니다. 전체 소스 코드가 이 저장소에 있어 누구나 확인할 수 있습니다.

질문과 제안은 [Issues](https://github.com/MerciHanrim/FileNexusSuite/issues)에 남겨 주세요.
