# The story of File Nexus Suite

**English** · [한국어](./STORY_KO.md)

How five small tools became one app, how that app came to be written a second time, and the two rules it has kept from the start.

## Five small tools

File Nexus Suite did not begin as one app. [Hanrim](https://github.com/MerciHanrim) had made small tools for personal use, each for a single task, and one day there were five of them.

| The tool | What it became |
|---|---|
| ![Forest of Letters](images/story/forest_of_letters_v1.2.7.png)<br>**Forest of Letters** v1.2.7 | Text Merger |
| ![Alchemy of Words](images/story/alchemy_of_words_v2.0.10.png)<br>**Alchemy of Words** v2.0.10 | Text Converter |
| ![River of Names](images/story/river_of_names_v2.0.8.png)<br>**River of Names** v2.0.8 | Tag Editor |
| ![Folder & File Batch Renamer](images/story/batch_renamer_v2.1.0.png)<br>**Folder & File Batch Renamer** v2.1.0 | Batch Renamer |
| ![Text Fixer](images/story/text_fixer_v0.1.0.png)<br>**Text Fixer** (Garden of Lines) v0.1.0 | Text Fixer |

Each had its own look, its own shortcuts and its own output folder. All of them were in daily use, and switching between them became tiresome. "What if they were one?" was the thought that started File Nexus Suite.

## One app

The tools moved under one roof, from PyQt5 to PySide6. The colour themes first tried in Folder & File Batch Renamer became the look of the whole app.

Something unexpected came out of it. With Text Fixer next to the other tools, the next question was obvious: what if it could correct a whole folder instead of one file? That became **Bulk Fixer**, the sixth function and the only one that never was a tool of its own.

The app was published in April 2026, in five languages, so that people who do not read Korean could use it too.

## Written a second time

In December 2026 the app was written anew as a native Windows app in C# and WPF. The Python version ended with v1.1.4, and v2.0.0 took its place.

- **The name stayed.** The six functions are the same, so it is still File Nexus Suite. The version number shows the break.
- **v1 was the yardstick.** For the same files, the results of the new code were compared with those of the Python code. Where the two differ on purpose, the difference is [written down](../windows/README.md#deliberate-differences-from-v113).
- **The comparison helped both.** It brought faults of v1 to light. Some of them could lose or overwrite results, so v1 received one last update before it ended.
- **The look is new.** Nine colour themes gave way to a light and a dark one.

The Python source stays in the [`python`](../python) folder.

## Two rules

A tool that changes many files at once can also damage many files at once. Two rules from v1 still hold:

1. **See it first.** New file names appear in the list before anything is renamed. Text Fixer shows the original and the result side by side.
2. **Be able to go back.** Renaming can be undone. Merged and converted files go to the recycle bin when you undo them.

More follows from these:

- Merging, converting and correcting create new files. If a file with the same name exists, you are asked first.
- Corrected files carry `[Fixed]` in their name, so you can see which ones to check.
- Damaged text files are pointed out. Bulk Fixer writes a report that says where the damage is, and leaves badly damaged files alone.

A good way to correct many files is to try one in **Text Fixer**, run **Bulk Fixer** on the rest, look at the results, and then remove `[Fixed]` from the names with **Tag Editor**.

## How it is made

Hanrim plans the app, decides how it looks and works, tries it out and approves every decision. The code is written together with Claude, the AI of Anthropic, which also does the analysis and the tests. All of the source code is in this repository, so anyone can check it.

Questions and ideas are welcome in the [issues](https://github.com/MerciHanrim/FileNexusSuite/issues).
