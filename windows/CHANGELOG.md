# Changelog

**English** | [한국어](./CHANGELOG_KO.md)

The changes of the Windows version (v2), version by version. Versions up to v1.1.4 are in the [changelog of the Python version](../python/CHANGELOG.md).

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

---

## [2.1.1] — 2026-12-19

A small update for the list of Batch Renamer, suggested by a reader.

### Added
- **Batch Renamer, taking out one folder** — Each folder in the list has an × button that takes only that folder out. Delete does the same for a selected folder. The folder on the disk stays as it is.

### Changed
- **Batch Renamer, emptying the list** — The button that empties the list had only a picture of a bin. It says “Clear list” now.

---

## [2.1.0] — 2026-12-18

Workflow runs several functions in a row. A review of the whole code also fixed a number of problems, some of which were in v2.0.0.

### Added
- **Workflow** — A seventh function. Add files, switch on the steps (fix line breaks, merge into one, convert to EPUB, add tags to the name) and run them with one click. Each step uses the options last set in its own function. The source files are only read, and nothing is saved when a step fails or the run is stopped. Its shortcut is Ctrl+7.
- **About** — The settings show the version, with buttons that open GitHub, the newest version and the changelog in the browser. The program itself still does not use the network.
- **Save next to the original file** — A setting that makes this the default: Text Converter and Bulk Fixer start with an empty output folder, and the save dialogs of Text Merger and Text Fixer open in the folder of the source.
- **Bulk Fixer, undo** — The corrected texts and reports of the last run go to the recycle bin.

### Changed
- **Bulk Fixer, adding a folder** — Corrected texts of an earlier run that lie next to their source are not added again.

### Fixed
- **EPUB to TXT** — Characters written by name, such as `&hellip;` and `&ldquo;`, were dropped; they are kept now. Books made on Windows no longer get extra blank lines, and books whose pages lie outside the folder of their index are read.
- **Text Merger and TXT to EPUB** — A CP949 file with more than 32 KB of plain letters before the first Korean character was read as UTF-8, with broken characters.
- **Tag Editor** — After a run that was stopped or failed for some files, trying again no longer adds the tag a second time to the files already renamed.
- **Tag Editor and Batch Renamer** — When three or more files take over each other's names and one of them is locked, a file could keep a temporary name. Undo brings it back now.
- **Notification area** — Quitting from there while a job was running could end the program with an error instead of asking.
- **Settings** — A settings file that cannot be opened at the start is kept as `.bad` before it is replaced.
- **Reading XLSX** — A file with a wrong row or column number could use up the memory. It is reported as unreadable now.
- **Damaged UTF-16 files** — A file with a byte order mark is read the right way round when it is damaged.

---

## [2.0.0] — 2026-12-18

File Nexus Suite is written anew as a native Windows app in C# and WPF. The six functions are the same, with a new design. This list names what matters when coming from v1.1.4; every difference is in [README.md](./README.md#deliberate-differences-from-v113).

### Added
- **Installer and portable version** — Both contain .NET, so nothing else has to be installed. The installer needs no administrator rights.
- **Text Converter, cover and images** — An image can be chosen as the cover of an EPUB, and the images of an EPUB can be saved next to the text.
- **Continue with…** — The result files of a job can be opened in another function.
- **Progress of each file** — Text Converter and Bulk Fixer show the progress and the result of every file in its own row.
- **Notification area** — If the setting is on, closing the window leaves the program running there, and a notice tells when a job is done. It is off at first.
- **Window** — It opens in the size and place it had last.

### Changed
- **Design** — New layout, icons and colours. There is a light and a dark theme, and one that follows Windows. The nine themes of v1 are gone.
- **Tag Editor and Batch Renamer** — The new names appear at once, without a [Preview] button. Conflicts are shown in the list with the reason.
- **Text Fixer** — Korean lines are joined with a space, as in Bulk Fixer. Marks show merged, removed, split and added lines, also in long texts.
- **Files with the same name** — Text Converter, Text Fixer and Bulk Fixer ask whether to keep both or to overwrite.
- **After saving** — Explorer no longer opens by itself. **Open in Explorer** shows the result.
- **Undo in Text Merger and Text Converter** — The files go to the recycle bin instead of being deleted.
- **Settings** — They take effect at once, without an [Apply] button.
- **Installed version** — It saves to `Documents\File Nexus Suite` by default. The portable version uses `Output` next to the program, as v1 did.

### Fixed
- **Reading DOCX** — Tables, content controls and text inserted with tracked changes are read.
- **Reading HWPX** — Text after a tab or line break is read, and text deleted with tracked changes is left out.
- **Reading XLSX** — Cells are no longer dropped when the file states a wrong sheet size.
- **Reading PDF** — Emoji, superscripts and characters of another size stay in their line.
- **EPUB to TXT** — A chapter title appears only once, and empty lines are really empty.
- **Bulk Fixer** — Several folders dropped at once are all added.
- **Batch Renamer** — The list follows the new locations after renaming and after undo.

### Removed
- **Welcome window** — It repeated the help.
