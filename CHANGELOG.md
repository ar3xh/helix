# Changelog

All notable changes to this project are recorded here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and
this project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- The window saves the activity log of the last run to `%TEMP%\helix-last-run.log`; a new run
  clears the window log, the file stays for diagnosis.

### Changed

- Renamed the project to Helix: window title, executables (`Helix.exe`, `Helix.Cli.exe`), projects,
  namespaces, temp folder names and documentation.

### Fixed

- Match `fitgirl.md5` hashes by file path instead of file name. A repack can have the same file
  name in different folders with different content (Grand Theft Auto VI has three
  `ttdb_ui.ttpf` files). The old check compared all of them with one hash, marked correct files
  as bad and stopped the install at `fg-02.bin` without deleting it.

- Find the helper programs of external codecs (`rpf.exe`, `ttpf.exe`, `awc.exe`, `xt3a\xtool.exe`
  and other `unpackcmd` programs in `arc.ini`) when they are not in the setup's tools folder. Some
  repacks (for example Grand Theft Auto VI) keep them inside one of the `.bin` archives. Helix now
  finds the helper in any archive (exact path or below a subfolder), unpacks that archive first,
  copies the helper and the files in its folder into the tools folder, and stops before unpacking
  with a clear "Missing codec helper program" message when no archive holds a needed helper.
  Before this fix extraction stopped at the first block with
  `error -11 ERROR: archive data corrupted (decompression fails)`.
- Retry after a failed run when the archive that held the codec helpers is already deleted. The
  helper files stay in the game folder from the earlier run; Helix now copies them (and the files
  in their folder) back into the tools folder instead of stopping with
  "Missing codec helper program(s)".

## [1.0.0] - 2026-12-29

### Added

- WPF desktop app (dark theme) with folder pickers, drag and drop, a live install plan with
  per-archive state, overall progress, installed/freed/file counters and an activity log.
- Command line tool `Helix.Cli` with `--dry-run`, `--keep-setup`, `--no-verify`,
  `--no-elevate`, `--help` and `--version`.
- Core library `Helix.Core`:
  - streaming install: unpack one archive, verify its files, delete it, continue with the next
  - FreeArc index reader (footer, directory block, LZMA and storing blocks)
  - `unarc-host-x86.exe` runner with progress parsing, stall detection and process-tree stop
  - `CLS.ini` memory tuning for the codec helpers
  - MD5 verification against `fitgirl.md5`
  - UAC elevation helpers and Windows command line quoting
- xUnit test project with 63 tests and a small LZMA fixture.
- GitHub Actions CI (build + tests) and release workflow, issue and pull request templates.
- Native host source in `native/unarc-host` with a TinyCC build script.
