<h3 align="center">☕ <a href="https://buymeacoffee.com/ar3x">BUY ME A COFFEE</a></h3>
<p align="center"><b>You can buy me a coffee to support and develop Helix. Remember, Helix is free and will always remain free!</b></p>

<p align="center">
  <img src="docs/screenshot.png" alt="Helix window" width="100%">
</p>

<p align="center">
  <b><a href="https://github.com/ar3xh/helix/releases/latest">Download the latest release</a></b> &nbsp;|&nbsp;
  <b><a href="#how-to-use">How to use</a></b> &nbsp;|&nbsp;
  <b><a href="CHANGELOG.md">What's new</a></b>
</p>

<p align="center">
  <a href="docs/troubleshooting.md">Known issues</a> &nbsp;|&nbsp;
  <a href="https://github.com/ar3xh/helix/issues/new/choose">Report a bug</a> &nbsp;|&nbsp;
  <a href="#installation">Installation</a>
</p>

---

# Helix

**Install a FitGirl repack without doubling the disk use.**

Helix unpacks each `.bin` archive of a setup with the setup's own decoder,
checks every file that came out of it, and then deletes that archive before it starts the next one.
Peak disk use stays close to the installed game plus one archive, so a large game can fit on a
drive that could not hold the game and all setup files at the same time.

## Installation

- Windows setup: `Helix-Setup-<version>.exe` on the
  [latest release](https://github.com/ar3xh/helix/releases/latest).
- Run the setup file and follow the wizard: choose the install folder, the Start menu folder
  (or no Start menu entries) and the desktop shortcut. It installs Helix to
  `C:\Program Files\Helix` and adds an uninstaller.
- Updates inside the app: Helix checks GitHub releases on start and shows a notice when a new
  version is out. **Update now** downloads the new setup, checks its SHA-256 hash, starts the
  setup and starts Helix again. The title bar also has a **Check for updates** button.

## Features

- Works with any number of `.bin` archives, with any names and sizes (sorted in natural order).
- Checks every unpacked file (size and `fitgirl.md5`) before it deletes the archive.
- Skips an archive whose files are already complete in the game folder (size and MD5 pass), so
  a retry does not redo finished work.
- Finds codec helper programs (`rpf.exe`, `ttpf.exe`, `awc.exe`, `xt3a\xtool.exe`) inside the
  archives when the setup's tools folder does not have them, and unpacks that archive first.
- Deletes a `.bin` only after its files are in place and checked. A failed or cancelled archive is kept.
- Checks free space first: free space now, plus the space the archives will free, against the unpacked size.
- Lowers the codec memory limits in the setup's `CLS.ini` to fit this PC.
- WPF window with a live install plan, per-archive state, overall progress and an activity log.
  It follows [docs/design.md](docs/design.md).
- Updates itself: **Check for updates** in the title bar, or the notice on start, with an
  **Update now** button that downloads and installs the new setup.
- Command line tool for scripts and automation.

## Supported setups

Helix works with FitGirl repacks: a `setup.exe` and one or more `.bin` files.
Other installers (ISO, MSI, 7z/RAR, DODI repacks, ...) are rejected with a clear message.
More: [docs/supported-setups.md](docs/supported-setups.md).

## Requirements

- Windows 10 or 11 (x64)
- Administrator rights for extraction. The app asks for them with a UAC prompt when the install starts.
- To build from source: .NET 8 SDK on Windows

## How to use

1. Start `Helix.exe`.
2. Pick the **setup folder** (`setup.exe` and the `.bin` files) and the **install folder**.
   You can also drop a folder on a picker.
3. Check the install plan and the free-space line.
4. Click **Install and free space**. Accept the UAC prompt.

The window shows each archive as Waiting, Extracting, Checked, Deleted or Kept, with the overall
progress, installed size, freed space and the activity log.

## Use the command line

```powershell
Helix.Cli.exe "D:\Games\Until Then" "C:\Games\Until Then"
```

| Option | What it does |
| --- | --- |
| `--dry-run` | Show the install plan and exit (nothing is changed) |
| `--check-updates` | Ask GitHub for a newer Helix release and exit |
| `--keep-setup` | Keep `setup.exe` after the install |
| `--no-verify` | Skip the MD5 check (sizes are still checked) |
| `--no-elevate` | Do not ask for administrator rights |
| `-h`, `--help` | Show help |
| `--version` | Show the version |

Exit codes: `0` success, `1` failure, `2` bad arguments, `130` cancelled.

> Keep a backup of your setup files until you know the install worked. Helix deletes
> archives as it goes; that is its purpose.

## Build from source

```powershell
git clone https://github.com/ar3xh/helix.git
cd helix
dotnet build Helix.sln -c Release
dotnet test tests/Helix.Core.Tests/Helix.Core.Tests.csproj -c Release
```

Build output:

- `src/Helix.App/bin/Release/net8.0-windows/Helix.exe` — the window
- `src/Helix.Cli/bin/Release/net8.0-windows/Helix.Cli.exe` — the command line tool

Publish a self-contained build that runs on PCs without .NET 8 installed:

```powershell
dotnet publish src/Helix.App/Helix.App.csproj -c Release -r win-x64 --self-contained true -o publish/gui
dotnet publish src/Helix.Cli/Helix.Cli.csproj -c Release -r win-x64 --self-contained true -o publish/cli
```

More: [docs/building.md](docs/building.md).

## How it works

For each `.bin` archive: Helix unpacks it into the install folder and checks the files (size and
MD5). If every file is already in the game folder, it skips the unpacking. Only then is that
`.bin` deleted, so the next archive starts with its space already free. After the last archive,
`setup.exe` is deleted (unless `--keep-setup`).

Details: [docs/architecture.md](docs/architecture.md).

## Repository layout

| Path | What it is |
| --- | --- |
| `src/Helix.Core` | Library: archive reader, installer flow, MD5 check, codec tuning |
| `src/Helix.App` | WPF window |
| `src/Helix.Cli` | Command line tool |
| `tests/Helix.Core.Tests` | xUnit tests for the core library |
| `assets/tools` | Bundled helper programs and their license files |
| `native/unarc-host` | C source of the 32-bit unpack host and its build script |
| `docs` | Architecture, design guide, supported setups, building, troubleshooting |
| `installer` | Script for the Windows setup installer |
| `site` | Download page for GitHub Pages |

## Contributing

Contributions are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) and
[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) first. Small, focused pull requests with tests are best.

## Security

Report security problems privately, as described in [SECURITY.md](SECURITY.md).

## License

MIT — see [LICENSE](LICENSE). Bundled third-party tools keep their own licenses
(see `assets/tools/licenses`).
