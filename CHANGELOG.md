# Changelog

All notable changes to this project are recorded here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and
this project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Fixed

- Add `.exe` to codec helper names that `arc.ini` writes without an extension (for example
  `rzw d f2 f1 1023 1023` for `rzw.exe`). Helix reported the helper as missing and stopped
  with `Missing codec helper program(s): rzw` before unpacking (Card Cultivation).

### Removed

- GitHub Pages download page in `site/` (the page is now part of the portfolio site).

## [1.1.0] - 2026-12-31

### Added

- Skip extraction when an archive is already installed. Before unpacking, Helix checks the
  files of the archive in the game folder (size and MD5). When every file is in place, it
  skips the unpacking, deletes the archive and continues. A retry no longer redoes finished
  work.
- Update notice and in-app update. On start the window asks the GitHub API for the latest Helix
  release and shows a notice when a newer version exists. **Update now** downloads the release
  setup (`Helix-Setup-<version>.exe`), checks its SHA-256 hash, starts the setup with
  `/SILENT`, and Helix starts again when the update is done. The title bar has a
  **Check for updates** button that reports "latest version" or a failed check. A network
  error on start is ignored.
- Crash report offer. After an unexpected error the window asks whether to open a GitHub issue
  with the version and error text; the error is also saved to `%TEMP%\helix-error.log`.
- `--check-updates` option for `Helix.Cli`.
- Windows setup installer (`installer/helix.iss`, Inno Setup) built by the release workflow and
  attached to each release as `Helix-Setup-<version>.exe`. The wizard lets the user pick the
  install folder, the Start menu folder (or none) and a desktop shortcut. A download page for
  GitHub Pages is in `site/` with its own workflow.
- Optional code signing in the release workflow with the repository secrets
  `SIGN_PFX_BASE64` and `SIGN_PFX_PASSWORD` (`installer/sign.ps1`).
- CI job that builds the setup installer, installs it silently, checks the files and runs the
  uninstaller.
- Codec helper line in the activity log: which helper program comes from which archive, or
  from the game folder.
- Read the MD5 list from `<target>\_Redist\fitgirl.md5`, `<target>\fitgirl.md5` or the setup
  folder when the first one does not exist.
- Design guide in `docs/design.md`; the window follows its spacing, type, color and state
  rules.

### Changed

- The window shows the file, installed and freed counters live during the install, and counts
  skipped archives in the final numbers.
- New window design: one accent color, neutral surfaces, 8 px spacing grid, no decorative
  gradients, and an update notice in the corner.
- The window saves the activity log of the last run to `%TEMP%\helix-last-run.log`; a new run
  clears the window log, the file stays for diagnosis.
- Version is now 1.1.0.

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
