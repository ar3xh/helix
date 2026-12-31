# Helix

**Install an Inno Setup + FreeArc game setup without doubling the disk use.**

![Helix window](docs/screenshot.png)

Helix unpacks each `.bin` archive of a FitGirl-style setup with the setup's own decoder,
checks every file that came out of it, and then deletes that archive before it starts the next one.
Peak disk use stays close to the installed game plus one archive, so a large game can fit on a
drive that could not hold the game and all setup files at the same time.

## Download

- Windows setup: `Helix-Setup-<version>.exe` on the
  [latest release](https://github.com/ar3xh/helix/releases/latest).
- Run the setup file and follow the wizard: choose the install folder, the Start menu folder
  (or no Start menu entries) and the desktop shortcut. It installs Helix to
  `C:\Program Files\Helix` and adds an uninstaller.
- Download page for GitHub Pages: `site/index.html` (workflow `.github/workflows/pages.yml`).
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

Helix works with **Inno Setup + FreeArc** setup folders, such as FitGirl repacks:

- `setup.exe` made with Inno Setup that holds `unarc.dll`, `arc.ini` and `CLS.ini`
- one or more `.bin` files that are FreeArc archives (start with `ArC\x01`; each one is a complete archive)

Other installers (ISO, MSI, 7z/RAR, DODI repacks, ...) are rejected with a clear message.
More: [docs/supported-setups.md](docs/supported-setups.md).

## Requirements

- Windows 10 or 11 (x64)
- Administrator rights for extraction (the codecs create `Global\` shared memory). The app asks
  for them with a UAC prompt when the install starts.
- To build from source: .NET 8 SDK on Windows

## Use the window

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

1. `innoextract.exe` reads `unarc.dll`, `arc.ini`, `CLS.ini` and helper files out of `setup.exe`.
2. For each `.bin` (in natural order): the 32-bit host `unarc-host-x86.exe` calls the setup's own
   `unarc.dll!FreeArcExtract`, which unpacks that archive into the install folder.
3. If every file of that archive is already in the game folder (size and MD5 pass), extraction
   is skipped. Otherwise the archive is unpacked and its files are checked (size and MD5).
4. Only then is that `.bin` deleted. The next archive starts with its space already free.
5. After the last archive, `setup.exe` is deleted (unless `--keep-setup`).

Details: [docs/architecture.md](docs/architecture.md).

## Repository layout

| Path | What it is |
| --- | --- |
| `src/Helix.Core` | Library: archive index reader, installer flow, host runner, MD5 check, CLS.ini tuner |
| `src/Helix.App` | WPF window |
| `src/Helix.Cli` | Command line tool |
| `tests/Helix.Core.Tests` | xUnit tests for the core library |
| `assets/tools` | Bundled `innoextract.exe`, native `unarc-host-x86.exe`, their license files |
| `native/unarc-host` | C source of the 32-bit host and its build script |
| `docs` | Architecture, design guide, supported setups, building, troubleshooting |
| `installer` | Inno Setup script for the Windows setup installer |
| `site` | Download page for GitHub Pages |

## Contributing

Contributions are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) and
[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) first. Small, focused pull requests with tests are best.

## Security

Report security problems privately, as described in [SECURITY.md](SECURITY.md).

## License

MIT — see [LICENSE](LICENSE). Bundled third-party tools keep their own licenses
(see `assets/tools/licenses`).
