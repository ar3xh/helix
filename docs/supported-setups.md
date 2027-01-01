# Supported setups

Helix works with **Inno Setup + FreeArc** setup folders, such as FitGirl repacks.

## What the folder must contain

- `setup.exe` — an Inno Setup installer that embeds `unarc.dll`, `arc.ini` and `CLS.ini`.
- One or more `.bin` files — FreeArc archives (they start with the bytes `ArC\x01`).
  Each `.bin` must be a complete archive that can be unpacked on its own.
- Names and count of the `.bin` files do not matter. They are sorted naturally
  (`01.bin`, `02.bin`, ..., `10.bin`).

The tool checks the `.bin` signature and the embedded `unarc.dll` before it starts. When the
structure is different, it stops with a message and changes nothing.

## What it does with extra setup files

- Files that `setup.exe` installs directly into the game folder (the `app` part, for example
  `_Redist\fitgirl.md5`) are copied to the target folder.
- Components do not need to be selected: all files of every `.bin` are unpacked.

## Not supported

- ISO images, MSI installers, plain Inno Setup without FreeArc archives, 7z/RAR installers.
- DODI and other repacks that do not use Inno Setup + FreeArc archives.
- Subtitles, extra languages or optional packs that are separate downloads or separate installers.
- A `.bin` that is only part of one archive (unpacking it alone is not possible).

## Safety behavior

- An archive is deleted only after its files are unpacked, are inside the target folder, and pass
  the size and MD5 check.
- On a failed extraction, a failed check, cancel or stall, the current archive and all later
  archives are kept. You can run the install again to retry.
- Already deleted archives are skipped on a retry; only the remaining `.bin` files are processed.
- Before an archive is unpacked, its files are checked in the game folder (size and MD5). When
  every file is already in place, the extraction is skipped and the archive is deleted.
- `setup.exe` is deleted only after all archives succeed (use `--keep-setup` to keep it).
- `fitgirl.md5` is read from `_Redist\fitgirl.md5`, the game folder root, or the setup folder.
  When no list is found, sizes are still checked.

## Tested setups

| Game | Setup files | Result |
| --- | --- | --- |
| Until Then | `setup.exe`, `01.bin` (1.8 GB), `02.bin` (18.5 MB) | 16 files unpacked, MD5 checked, all setup files deleted |
| Grand Theft Auto VI | `setup.exe`, `fg-01.bin` .. `fg-06.bin` (codec helpers inside `fg-06.bin`, three `ttdb_*.ttpf` names, 4 GB+ archives) | helper archive unpacked first, MD5 matched by path; retry skips complete archives |
| Card Cultivation | `setup.exe`, `fg-01.bin` (648 MB), `fg-02.bin` (18 MB) | 87 files unpacked, MD5 checked, all setup files deleted |

If you test another game, please add a line to this table in a pull request.
