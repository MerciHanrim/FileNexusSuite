# File Nexus Suite v2 (Windows, C#)

**English** | [한국어](./README_KO.md)

This folder holds the native Windows version. The core logic, all seven functions, the settings and the help are in place.

| Folder | Contents |
|---|---|
| `src/FileNexus.App` | The window (WPF). The translations `fns_*.ts` come from v1; the help texts `help_*.ts` were adapted to v2 |
| `src/FileNexus.Core` | Encodings, merging, line-break correction, EPUB, reading documents, naming rules |
| `tests/FileNexus.Core.Tests` | Automated tests |
| `installer` | The script of the installer (Inno Setup) |
| `tools` | `package.ps1` makes the packages; the others compare the results with the Python code of v1.x (`../python`) for the same input |

```powershell
dotnet run -c Release --project src/FileNexus.App
dotnet build -c Release
dotnet test -c Release
python tools/make_pdfs.py ..\python <work folder>
python tools/compare.py ..\python <work folder>
```

`compare.py` copies the v1 code into the work folder and runs it there, so the original folder is not changed. The damaged files and EPUB samples are not in the repository; without them, those comparisons are skipped.

## Deliberate differences from v1.1.3

- **Encoding detection:** A character cut in two at the 32 KB boundary no longer lowers the confidence.
- **Shift-JIS, Big5:** The Windows code pages are used. Characters such as `①` and `€` can be saved, and characters that share the same bytes, such as `〜` and `～`, are read as the Windows ones.
- **Damaged files:** Bytes that the Windows code pages do not treat as errors (`0x80` and `0xFF` in CP949, for example) are still reported as damage, as in v1. `0x80` in GBK is read as `€` only in files detected as GBK.
- **Slightly damaged UTF-8 files:** A file that is mostly valid UTF-8 is read as UTF-8, and only the damaged spots are marked. In v1, a few broken bytes could make the whole file be taken for CP949 and garble all of its text.
- **Line breaks of damaged files:** Damaged files with Windows line breaks no longer get doubled ones. v1 saved `\r\r\n` in the corrected copy.
- **PDF:** Characters are grouped into lines by their baseline instead of the top of their boxes, so emoji, superscripts and characters of another size stay in their line.
- **XLSX:** Cells outside the sheet size stated in the file are no longer dropped when that size is wrong.
- **DOCX:** Tables (one line per row, cells separated by tabs), content controls and text inserted with tracked changes are read.
- **HWPX:** Text after a tab or line break is read, and text deleted with tracked changes is left out. Several paragraphs in one table cell are joined with a space.
- **Text Merger, undo:** The merged file goes to the recycle bin instead of being deleted for good.
- **Text Merger, saving:** The result is written to a temporary file first and then swapped in, so an existing file survives an error while saving.
- **Adding files:** The notice about legacy HWP files also appears when a folder is added. Encodings are detected in the background, without freezing the window.
- **Text Converter, saving:** If a file with the same name exists, you are asked (keep both, overwrite, or close to cancel). Files with the same name from different folders are numbered, so all of them are kept in one output folder.
- **EPUB → TXT, chapter titles:** The `<title>` that readers do not show is not put into the text, so a title appears only once. A chapter without a title in its text uses `<title>`, unless that equals the book title or the previous chapter.
- **EPUB → TXT, empty lines:** Empty lines no longer contain a space left over from the source of the book, so the option that reduces blank lines catches them too.
- **Reading EPUB:** Files open whatever the order of the attributes in `container.xml`, and chapters whose file names are written with escapes such as `%20` are not skipped.
- **Text Converter, book title:** A blank title stands for the file name instead of an empty title.
- **Text Converter, result:** It names the files that failed and why, and the files in which characters were replaced with `?`.
- **Text Converter, list and undo:** Each direction keeps its own list of files. Undo moves the files to the recycle bin.
- **Text Converter, stopping:** The files converted until then stay, and undo takes them back too.
- **Adding tags:** All comma-separated tags are added. v1 added only the first one.
- **Replace existing tags:** All tags on the chosen side of the name (front or back) are removed and the new ones added. v1 only re-added the same tag.
- **Tag Editor, renaming:** Files whose names follow on from each other or swap (a→b, b→c) can be renamed too. If a new name would contain characters not allowed in file names, that file is skipped.
- **Tag Editor, undo:** Only the files that were really renamed are restored. In v1 the pairs went out of step when some files had failed.
- **Tag Editor and Batch Renamer, new names:** There is no [Preview] button. The new names appear in the list at once and follow every change of the files and options. Before renaming, they are worked out once more and you are asked.
- **Tag Editor and Batch Renamer, after renaming:** The list stays, with the new names. Nothing more can be renamed until an option or the list changes, so the same tag or number is not added twice by accident. A long renaming can be stopped, and undo takes back what was done until then.
- **Batch Renamer and Explorer:** Explorer windows showing the inside of a folder to be renamed are not closed. They go to the parent folder for a moment and then to the new location. A locked folder is tried again for up to 6 seconds in total.
- **Batch Renamer, name conflicts:** The reason appears in red in the list, not only when you run it. As in v1, nothing is renamed while there is a conflict. Names that differ only in upper and lower case count as a conflict too.
- **Batch Renamer, list:** The list follows the new locations after renaming and after undo. In v1 the paths of inner groups went wrong when the name of a parent folder changed, and undo emptied the list.
- **Batch Renamer, file mode:** Files in folders whose names begin with a dot (such as `.git`) are left alone. v1 went into such folders when the folder itself had no files.
- **Joining lines:** Text Fixer joins Korean lines with a space, as Bulk Fixer does. In v1 it ran the words together. Both join Japanese and Chinese lines without a space.
- **Text Fixer, marks:** Yellow marks merged lines, orange removed blank lines, and green split lines and added blank lines. v1, unlike its own legend, coloured the original only red and the result only green, and showed no marks above 3,000 lines.
- **Text Fixer, previous and next:** The original and the result move to lines that correspond to each other, not to the same line number. Searching does the same. Editing the original hides the marks, and taking the edit back shows them again.
- **Text Fixer, layout:** Options are a row of buttons above the texts. The numbers of the lines are shown, and the bar at the bottom says when the text or the options have changed since the last correction.
- **Text Fixer, search:** Shift+Enter finds the previous match. v1 always went to the next one, despite its hint. Besides Ctrl+F, the magnifier button opens the search.
- **Text Fixer, opening a new file:** The previous result is cleared. In v1 it could be saved under the name of the new file.
- **Text Fixer, saving:** If the `[Fixed]` file exists already, you are asked (keep both, overwrite, or close to cancel).
- **Text Fixer, very long lines:** Lines of more than 4,000 characters are split about every 2,000 characters on the screen only. Saving and copying do not split them.
- **Bulk Fixer, saving:** If a file with the same name exists, you are asked. Files with the same name from different folders are numbered, so all of them are kept in one output folder; in v1 the later file replaced the earlier one. A file that is itself in the list is never overwritten.
- **Bulk Fixer, undo (v2.1):** The corrected texts and reports of the last run go to the recycle bin. Corrected texts of an earlier run that lie next to their source are not added again with a folder.
- **Workflow (v2.1):** A seventh function that runs line-break correction, merging, EPUB conversion and tagging in a row. It works in a temporary folder, reads the source files only, and hands over the results when every step has succeeded.
- **Bulk Fixer, adding folders:** Several folders dropped at once are all added; v1 added only the first. Encoding reports are not picked up from folders.
- **Bulk Fixer, preserving the folder structure:** When the files are on different drives, the results go directly into the output folder. In v1 all of them failed.
- **Bulk Fixer, stopping:** It stops without waiting for the current file to finish and says how many files were processed.
- **Bulk Fixer, result:** It names the files with warnings and the skipped and failed ones, with the reasons.
- **Progress of each file:** In Bulk Fixer and Text Converter, the list shows the progress and the result of every file in its own row. Conversion reports the real progress, chapter by chapter. v1 had a second bar that kept flickering with many small files.
- **Showing the result:** Text Converter, Text Fixer and Bulk Fixer no longer open Explorer by themselves after saving. **Open in Explorer** in the bar at the bottom shows the result.
- **Text Converter, cover and images:** New. An image can be chosen as the cover of the EPUB, and the images of an EPUB can be saved in a folder next to the text.
- **Welcome window:** Left out, because it repeated the help.
- **Continue with…:** New. After a job, the result files can be opened in another function, for example converted texts in Bulk Fixer.
- **Tray:** New, off at first. With the setting, closing the window leaves the program running in the notification area; work goes on, and a notice tells when it is done. Without the icon there, the window is never hidden.
- **Starting it twice:** The window that is open already comes to the front. v1 only showed a message.
- **Settings:** Changes take effect at once, without an [Apply] button, and are saved when the settings window is closed.
- **Window:** It opens in the size and place it had last, and maximized if it was. If that monitor is no longer connected, it opens on the one that is left.
- **Output folder that is gone:** The field says so, and starting offers to choose another folder or to create it again. v1 only said that it does not exist. Text Merger keeps the setting instead of forgetting it. Only the default folder is created without asking.
- **Output folder:** Changing it in the settings also changes Text Converter and Bulk Fixer where they still used the old default folder. A folder chosen in a function itself stays. Folders that cannot be created are not accepted.
- **Shortcuts:** Choosing the shortcut of another function swaps the two. In v1 neither of them worked then. Single letters and keys already in use, such as `Ctrl+C`, are not accepted.
- **Help:** The texts follow the changed behaviour and the real button names, and the shortcuts page shows the keys that are set now.

## Packages

```powershell
powershell -ExecutionPolicy Bypass -File tools\package.ps1
```

- This makes the portable version (zip) and the installer in `artifacts\packages`. The installer needs [Inno Setup](https://jrsoftware.org/isinfo.php) 6.6 or later; `-Iscc <path to ISCC.exe>` if it is not in its usual place.
- .NET is inside both, in the version the SDK brings. The packages therefore have to be made again to pass on a security update of .NET.
- The installer works without administrator rights and installs for the current user. Uninstalling leaves the settings and the results.
- The installed version saves to `Documents\File Nexus Suite` by default, the portable one to `Output` next to the program. Either folder is created when something is first saved.
- `AppId` in `installer/FileNexusSuite.iss` must never change, and `AppMutex` has to match the name in `App.xaml.cs`.

## Copyright year and licences

- The year is written in one place only, `Copyright` in `src/FileNexus.App/FileNexus.App.csproj`. Change it to the form `2026-2027` when something is published in a later year. The `LICENSE` file at the top of the repository has to be changed separately.
- When a library is added or removed, `LicenseList.cs` and `THIRD-PARTY-NOTICES.md` have to follow.

## Kept as in v1.1.3 (to be decided)

- In Batch Renamer, when numbering restarts for each group and the number of digits is automatic, the digits follow the total number of folders, not the number in each group.
