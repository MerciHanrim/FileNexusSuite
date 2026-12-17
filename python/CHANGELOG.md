# Changelog of the Python version

**English** · [한국어](./CHANGELOG_KO.md)

The versions 1.0.1 to 1.1.4 of File Nexus Suite, written in Python. Version 2 is a new native Windows app with [its own changelog](../windows/CHANGELOG.md).

These entries were shortened in December 2026. The detailed originals are kept with the source of v1.1.4: [v1.1.1 to v1.1.4](https://github.com/MerciHanrim/FileNexusSuite/blob/v1.1.4/CHANGELOG.md), [v1.0.1 to v1.1.0](https://github.com/MerciHanrim/FileNexusSuite/blob/v1.1.4/docs/changelog/CHANGELOG_archive.md).

## [1.1.4] — 2026-12-17

A maintenance release for defects that could lose a result, overwrite a file, or garble text, plus a few places where the app did not do what its labels said.

### Fixed
- **Bulk Fixer — files with the same name no longer overwrite each other** — When files with the same name from different folders were saved to one output folder, the later file silently replaced the earlier one. They are now numbered (`[Fixed]name (2).txt`), and so are their encoding reports. A file that is itself in the list is never overwritten.
- **Bulk Fixer — "Preserve folder structure" with files on different drives** — Every file failed in this case. The results are now saved directly in the output folder.
- **Text Converter — existing files are never overwritten** — If a file with the same name already exists, or two source files share a name, the result is numbered. Undo therefore only removes files created by the conversion.
- **Text Converter — missing EPUB chapters** — Chapters whose file names are written with escapes such as `%20` were silently skipped.
- **Text Fixer — opening a new file clears the previous result** — The previous result stayed on screen and could be saved under the new file's name. This also covers opening a file while a correction is still running.
- **Encoding detection — slightly damaged UTF-8 files** — A few broken bytes could make the whole file be read as another encoding. Files that are mostly valid UTF-8 are now read as UTF-8, and only the damaged spots are replaced.
- **Damaged files — doubled line breaks** — Corrected copies of damaged files with Windows line breaks were saved with `\r\r\n`.
- **Tag Editor — Undo after a partly failed rename** — Undo could miss files that had been renamed. It now restores exactly the files that were renamed.
- **Tag Editor — several tags** — Only the first of several comma-separated tags was added. All tags are now added in the given order.
- **Tag Editor — "Replace existing tag"** — It only re-added the same tag. It now replaces the tags on the chosen side of the name with the new ones.
- **Help** — DOCX and PDF files are turned into TXT with Text Merger, not Text Converter (all five languages).

### Good to know
- Converting the same file again in Text Converter saves a new file such as `name (2)` instead of overwriting the earlier result.

### For developers
- 12 tests were added; 519 pass. This is the last version written in Python.

## [1.1.3] — 2026-08-20

Converting a damaged EPUB could produce a text file that was far too large.

### Changed
- **Text Converter, TXT to EPUB** — New books use the strongest compression and become slightly smaller.

### Fixed
- **Text Converter, damaged EPUBs** — Some damaged books list images as if they were chapters. Their data was written into the text and inflated it. Such entries are now skipped.

### Good to know
- A text file that is larger than its EPUB is normal: an EPUB is compressed, a text file is not.

## [1.1.2] — 2026-05-14

Text Merger can save its result as Markdown.

### Added
- **Text Merger, output format** — Choose TXT or MD. With MD, every file begins with a `## filename` heading and ends with `---`, and the default name is `merged.md`. The choice is remembered.

### For developers
- The data of the app icon moved into its own file, `fns_icon.py`.

## [1.1.1] — 2026-05-13

The help now appears in all five languages.

### Changed
- **Help** — It follows the language of Windows or the one chosen in Settings, and changes at once when you switch.

### Fixed
- **Text Converter** — With the debug log open, the labels of title, author, language and chapters were hidden behind the input boxes.
- **Translations** — Six texts were still Korean in every language, among them the labels in Settings and the author line in converted texts.

### For developers
- The help uses Qt Linguist like the rest of the app. `audit_hardcoded_korean.py` finds texts that were not prepared for translation.

## [1.1.0] — 2026-05-12

The app chooses its language by itself, handles long lists smoothly and looks more even.

### Added
- **Language at the first start** — The app follows the language of Windows. You can change it in Settings.

### Changed
- **Long file lists** — All lists draw only the rows you can see, so many files no longer slow them down.
- **Side panels** — Cards are set apart more clearly and have coloured titles.
- **Batch Renamer** — The progress window matches the theme of the app.

### Fixed
- **Text Merger** — Selecting many files pushed the right panel out of the window.

### For developers
- Helper functions and themes moved into `fns_utils.py` and `fns_theme.py`, translations into Qt Linguist files. The main file shrank from about 15,660 to 13,270 lines. 513 tests pass; tests that only read the old translation table were removed.

## [1.0.11] — 2026-05-08

Batch Renamer stays responsive with very large folders.

### Added
- **Batch Renamer, tooltips** — Folder rows and new names also show the full path.

### Changed
- **Batch Renamer, many files** — Adding and renaming run in the background, with progress and a cancel button. Tested with 103,716 files in 1,767 folders; before, about 150,000 files froze the window for up to minutes.

### Fixed
- **Batch Renamer, number of digits** — Every folder now uses the digits it needs. Before, the largest folder decided for all.
- **Batch Renamer, empty folders** — They are reported in one message instead of one per folder, which could crash the app.
- **Chinese** — Texts in the wrong script were corrected.

### For developers
- Comments, tests and the main documents are in English. 594 tests pass (+59).

## [1.0.10] — 2026-04-25

File Nexus Suite is open source under the MIT License.

### Added
- **Libraries under the LGPL** — The license page explains how to replace them.
- **README.txt** — A note asks you not to delete the `_internal` folder, which the app needs.

### Changed
- **License** — You may use, change, share and sell the app, as long as the copyright notice stays. Earlier versions did not allow sharing or reselling without permission.

### For developers
- The licenses of all seven dependencies were checked against MIT. 535 tests pass.

## [1.0.9] — 2026-04-25

A maintenance version without changes to the functions.

### Changed
- **Simplified Chinese** — If a text is missing, the app shows the Traditional Chinese one before Korean.

### For developers
- 40 translations that were the same in both Chinese languages are kept once. `build_pyinstaller.py --strict` stops when version numbers differ. 535 tests pass.

## [1.0.8] — 2026-04-25

The Settings window shows the right colours after the theme changes.

### Changed
- **Settings, output folder** — A path that is not saved yet stays when the theme or language changes.

### Fixed
- **Settings, colours** — After a switch between light and dark, some labels and frames kept the old colours until the window was opened again. The problem had been there since v1.0.5.
- **Settings, language** — The buttons of the output folder kept the old language.

### For developers
- The pages of the window are built again after such a change. Three tests guard this; 534 pass.

## [1.0.7] — 2026-04-22

A maintenance version: every change is now tested automatically on GitHub.

### Fixed
- **Version number** — The app, the file properties and the README show the same version.
- **Running from source** — The list of required packages named one that does not exist and lacked `python-hwpx`, which HWPX files need.

### Known issue
- After a switch from a light to a dark theme, parts of the Settings window keep the old colours until it is opened again. Fixed in v1.0.8.

### For developers
- GitHub Actions runs the tests on Windows with Python 3.10. 15 unused translations were removed, and `TEST_MANAGEMENT_POLICY.md` describes how tests are kept. 531 tests pass.

## [1.0.6] — 2026-04-21

Damaged text files are handled with care, and Text Merger reads HWPX.

### Added
- **Damaged files in Bulk Fixer** — Files with up to 5,000 damaged characters are corrected and get a report. Files with more are left alone, and only the report is written.
- **Damaged files in Text Fixer** — The file opens with a warning, and damaged spots appear as `�`.
- **Text Merger, HWPX** — Documents of Hancom Office can be merged. For the older HWP format a message explains that it is not supported.
- **Text Merger, recommended encoding** — The app suggests one that suits the files in the list.

### Changed
- **Text Converter** — New layout with a separate drop zone, like Bulk Fixer.
- **Speed** — Damaged files that took minutes are read in under a second, and previews of very large files appear at once.

### Fixed
- **Text Merger** — Files that had been removed from the list could still end up in the merged text.
- **Lists** — Sorting by a click on the column title works again.
- **Settings** — After a switch from Traditional Chinese, some texts stayed Chinese.
- **Short Korean files** — Files in CP949 show a sensible confidence instead of 0 %.

### Known issue
- After a switch from a light to a dark theme, parts of the Settings window keep the old colours until it is opened again. Fixed in v1.0.8.

### For developers
- 527 tests pass (+25).

## [1.0.5] — 2026-04-19

Choosing an encoding in Text Merger became easier.

### Added
- **Text Merger, encodings** — The list names the language of each encoding, for example Shift-JIS (Japanese), and a hint recommends UTF-8 when you are unsure.

### Fixed
- **Text Merger, messages** — The status line stayed Korean after a switch to another language.

### For developers
- 74 duplicate translations were removed. Commits and tags are signed from this version on. 502 tests pass (+30).

## [1.0.4] — 2026-04-18

Text Merger saves in more encodings and warns before characters are lost.

### Added
- **Text Merger, three more encodings** — Shift-JIS, GBK and Big5.
- **Warning before saving** — If the chosen encoding cannot store some characters, the app shows how many are affected and asks whether to go on.
- **Confidence in colour** — Four colours show how sure the detection of an encoding is.

### Fixed
- **Detection** — Japanese and Chinese files that begin with English text were taken for Korean.
- **Encoding labels** — Shift-JIS, GBK and Big5 have their own colours in the list.

### For developers
- Two functions for detecting encodings became one. 472 tests pass (+21).

## [1.0.3] — 2026-04-18

Text Fixer and Bulk Fixer read files in more encodings correctly.

### Fixed
- **UTF-16** — Files in UTF-16 were garbled in both fixers.
- **Japanese and Chinese** — Files in Shift-JIS, GBK and Big5 were garbled.

### For developers
- Of 25 sample files in five languages and five encodings, all are read correctly; before, 13 were. The tests and their sample files are public.

## [1.0.2] — 2026-04-17

Three corrections in Tag Editor, Bulk Fixer and Text Converter.

### Fixed
- **Tag Editor** — Closing the app while a folder is being read asks for confirmation.
- **Bulk Fixer** — One description was Korean in the Chinese versions.
- **Text Converter** — The first line of a chapter appeared twice in an EPUB, as the title and in the text.

### For developers
- Unused code was removed, and the build copies README.txt by itself.

## [1.0.1] — 2026-04-14

Corrections for languages and encodings.

### Added
- **Help** — Search with Ctrl+F in Text Fixer is explained.

### Changed
- **Text Merger and Text Fixer** — The save window opens in the Output folder.
- **Appearance** — Progress bars look the same in Text Converter and Bulk Fixer, and drop-down lists no longer cut off their text.

### Fixed
- **Languages** — About 100 texts were Korean in the English, Japanese and Chinese versions.
- **Text Fixer and Bulk Fixer, detection** — UTF-8 files with a BOM were garbled.
- **File size** — Files are saved in their original encoding. Before, they were always saved as UTF-8 and could grow from 65 to 125 MB.

[1.1.4]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.1.4
[1.1.3]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.1.3
[1.1.2]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.1.2
[1.1.1]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.1.1
[1.1.0]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.1.0
[1.0.11]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.11
[1.0.10]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.10
[1.0.9]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.9
[1.0.8]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.8
[1.0.7]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.7
[1.0.6]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.6
[1.0.5]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.5
[1.0.4]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.4
[1.0.3]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.3
[1.0.2]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.2
[1.0.1]: https://github.com/MerciHanrim/FileNexusSuite/releases/tag/v1.0.1
