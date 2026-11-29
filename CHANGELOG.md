# Changelog

John has the ideas, designs and tests; Claude writes the code.

## 0.1.0 (2026-11-28) — read-only save report

- First release. Changes nothing on disk.
- At startup, logs the platform, the save folder path and every file in it (memory card folders listed file by file).
- Each time the title screen's Load (or New game slot) screen opens, waits 2.5 seconds and then logs all 4 memory cards × 6 slots: file name, size, modified date, header and checksum result, hero name, level, play time and save location.
- Reads one file per frame, read-only and shared, so the menu does not stutter and the game can still use the files.
