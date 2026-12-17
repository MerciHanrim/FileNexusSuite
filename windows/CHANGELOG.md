# Changelog

**English** | [한국어](./CHANGELOG_KO.md)

The changes of the Windows version (v2), version by version. Versions up to v1.1.4 are in the [changelog of the Python version](../python/CHANGELOG.md).

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

---

## [2.0.0] — not released yet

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
