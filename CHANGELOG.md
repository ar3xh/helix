# Changelog

All notable changes to this project are recorded here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and
this project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed

- Renamed the project to Helix: window title, executables (`Helix.exe`, `Helix.Cli.exe`), projects,
  namespaces, temp folder names and documentation.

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
