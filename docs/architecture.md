# Architecture

## Parts

```
Helix.App (WPF window) ─┐
                                ├──> Helix.Core ──> unarc-host-x86.exe (32-bit C host, launched)
Helix.Cli (console)   ──┘                         ──> innoextract.exe (process)
                                                          ──> setup's unarc.dll + codecs (inside the host)
```

- **Core** (`src/Helix.Core`) holds all logic and no UI types. It targets `net8.0-windows`.
- **App** (`src/Helix.App`) is a WPF app with a dark theme. `MainViewModel` binds to
  `Installer` callbacks and moves them to the UI thread with the dispatcher.
- **Cli** (`src/Helix.Cli`) parses arguments, prints a progress bar and calls Core.
- **Native host** (`native/unarc-host/unarc-host.c`, built as `assets/tools/unarc-host-x86.exe`) is a
  32-bit program. `unarc.dll` in the setup is 32-bit x86, so it can only be loaded by a 32-bit process.

## Install flow

`Installer.RunAsync` runs these steps:

1. **Discover** — find `setup.exe`, find all `*.bin` files, sort them naturally (`2.bin` before
   `10.bin`), and check the `ArC\x01` signature of each `.bin`.
2. **Plan** — read each archive's index (`FreeArcArchiveReader`): file names, sizes, unpacked total.
   When an index cannot be read, the archive is still processed, but size checks for it are skipped.
3. **Space check** — `free now + size of all .bin files >= unpacked total + 400 MB`.
4. **Tools** — run `innoextract.exe -e -d <work>\setup --silent setup.exe`; copy
   `unarc-host-x86.exe` next to the extracted `unarc.dll`; copy files from `setup/app` into the
   target folder (for example `_Redist`).
5. **Temp and codec settings** — create `<target>\.helix-tmp`; tune `CLS.ini`
   (see below).
6. **For each archive** (`ArchiveOrder` order):
   - **already installed check** — when the archive index is readable, `CheckArchiveFiles`
     checks every file in the target folder (size, and MD5 when enabled). When none is missing
     or bad, the extraction is skipped: helpers are copied from the game folder, the archive is
     deleted and `ArchiveSkipped` is raised;
   - some repacks keep the helper programs of external codecs (`rpf.exe`, `xt3a\xtool.exe`, ...
     named in `arc.ini`) inside one of the `.bin` archives instead of the setup's tools folder.
     `ArchiveOrder` reads the block methods of every archive, lists the helpers the tools folder
     lacks, finds the archive that holds each helper (exact path or below a subfolder), and moves
     that archive to the front. After it passes the check, the helper and the files in its folder
     are copied into the tools folder. A helper that no archive holds stops the install before
     unpacking starts, with a "Missing codec helper program" message;
   - run `unarc-host-x86.exe <tools> x <archive> -o+ -cfg<tools>\arc.ini -dp<target> -w<worktmp>`
     with the working folder set to `<tools>`;
   - read the host's stdout lines to show progress; stop the process tree on cancel or when no
     progress line arrives for 15 minutes;
   - check the files of this archive (size, and MD5 against `fitgirl.md5`);
   - on success, delete this `.bin` and update counters; on any problem, keep it and stop.
7. **Finish** — delete `setup.exe` unless `--keep-setup`, then remove the temp folders.

The deletion unit is one `.bin`. Every `.bin` in a FitGirl setup is a complete archive, so it can
be removed on its own right after its files are in place.

## Host protocol

`unarc-host-x86.exe <tools_dir> <x|t|l> <archive> [unarc options...]` loads `<tools_dir>\unarc.dll`,
creates the `Init_MapFile_` mapping (the `cls-srep` proxy reads the `Global\` prefix from it), calls
`FreeArcExtract`, and prints:

| Line | Meaning |
| --- | --- |
| `read <mb> <total_mb> <write_mb>` | read progress in MiB |
| `write <mb> <total_mb> <write_mb>` | write progress in MiB |
| `file <name>` | a file was written |
| `error <code> <text>` | decoder error |
| `result <code>` | return code of `FreeArcExtract` (0 = OK) |

`UnarcHost.ComputeArchiveFraction` turns the MiB counters into a fraction of the archive's unpacked
size. When the index is unreadable, progress stays at the per-file level and the status shows MiB read.

## Why the host must run this way

- Working folder and DLL folder must be the tools folder: `unarc.dll` loads `cls-*.dll` and
  `rzw.exe`/`arc.ini` from there.
- The process must be elevated: the codecs create `Global\` shared memory for `cls-srep.dll` and
  `cls-magic2.dll`.
- A pure .NET host hung inside `LoadLibrary` on `unarc.dll`; the small C host works.

## `CLS.ini` tuning

The bundled `CLS.ini` can ask for 75% of the PC's total RAM (`MaxMemoryUsage=75%-10m`). When other
programs use memory, the codec cannot allocate that and extraction stops with
`ERROR: archive data corrupted (decompression fails)`.

`ClsIniTuner` never raises a value. It:

- replaces `{app}` with the target temp folder,
- caps `[srep] Memory` at `max(512, min(2048, availableMB / 4))`,
- caps `MaxMemoryUsage` in `[magic]`, `[magic2]`, `[lolly]`, `[lollypop]` and related sections at
  `max(1024, min(4096, availableMB / 3))` (the lollypop sections get 5/4 of that),
- adds a missing cap to a lolz section,
- sets `MaxThreadsUsage=16` in lolz sections (old helpers hang above 16 threads).

## FreeArc index reading

`FreeArcArchiveReader` reads only the end of the archive:

- a footer descriptor (control kind 4, method `storing` or `lzma`) sits at the end of the file and
  lists the control blocks;
- control blocks of kind 3 are directory blocks; they list folders, file names, sizes, times and a
  directory flag;
- numbers use FreeArc's variable-length integer encoding; sizes of the footer/directory blocks can
  use raw LZMA1 (decoded with SharpCompress `LzmaStream`) or `storing`.

The reader holds no state and does not unpack data blocks.

## Updates and distribution

- `UpdateChecker` asks `https://api.github.com/repos/ar3xh/helix/releases/latest` on start. A
  newer, non-draft, non-prerelease tag shows the update notice; the download button opens the
  release page. Errors are ignored.
- The release workflow publishes the app and CLI, builds `Helix-Setup-<version>.exe` with Inno
  Setup (`installer/helix.iss`) and attaches it plus the two zips to the GitHub release.
- `site/` is a static download page, deployed to GitHub Pages by `pages.yml`.

## Elevation

- Core `Elevation.IsAdministrator()` checks the current Windows identity.
- CLI: when not elevated and not `--no-elevate`, it starts itself again with `Verb=runas`, waits,
  and returns the child's exit code.
- App: the window starts as a normal user (`asInvoker`). The install button opens a new elevated
  copy of the window with the same folders and options (`--elevated`) and closes the old one.

## Verification

`Md5Verifier` checks each file of the finished archive, in order:

1. the file exists inside the target folder and has the size from the archive index;
2. when `fitgirl.md5` has an entry for the file path, the MD5 must match. The list uses paths
   from another root (for example `..\game\data\ttdb\ui\x.ttpf`), so the file path is matched
   as the end of the list path. The same file name in different folders keeps its own hash.

Paths from the archive are resolved with `ResolveInside`, which rejects anything that would leave
the target folder. Only files that pass are followed by the deletion of the archive.
