<h3 align="center">☕ <a href="https://buymeacoffee.com/ar3x">BUY ME A COFFEE</a></h3>
<p align="center"><b>You can buy me a coffee to support and develop Helix. Remember, Helix is free and will always remain free!</b></p>

<p align="center">
  <img src="docs/screenshot.png" alt="Helix: install an Inno Setup + FreeArc game setup without doubling the disk use" width="100%">
</p>

<p align="center">
  <b><a href="https://github.com/ar3xh/helix/releases/latest">Download the latest release</a></b> &nbsp;|&nbsp;
  <b><a href="#how-to-use">How to use</a></b> &nbsp;|&nbsp;
  <b><a href="CHANGELOG.md">What's new</a></b>
</p>

<p align="center">
  <a href="https://github.com/ar3xh/helix/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/ar3xh/helix?label=release&labelColor=3a3a3a&color=c42b1c"></a>
  <img alt="Platform: Windows 10/11 x64" src="https://img.shields.io/badge/Windows-10%2F11%20x64-0067c0?labelColor=3a3a3a">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-512bd4?labelColor=3a3a3a">
  <a href="LICENSE"><img alt="License" src="https://img.shields.io/github/license/ar3xh/helix?labelColor=3a3a3a&color=c42b1c"></a>
  <a href="https://buymeacoffee.com/ar3x"><img alt="Buy Me a Coffee" src="https://img.shields.io/badge/Buy%20Me%20a%20Coffee-ar3x-ffdd00?logo=buymeacoffee&logoColor=black&labelColor=3a3a3a"></a>
</p>

<p align="center">
  <a href="docs/troubleshooting.md">Known issues</a> &nbsp;|&nbsp;
  <a href="https://github.com/ar3xh/helix/issues/new/choose">Report a bug</a> &nbsp;|&nbsp;
  <a href="#installation">Installation</a>
</p>

<p align="center">
  Helix unpacks each <code>.bin</code> archive of an Inno Setup + FreeArc game setup with the setup's own decoder, checks every file that came out of it, and then deletes that archive before it starts the next one.
</p>

> [!IMPORTANT]
> Peak disk use stays close to the installed game plus one archive, so a large game can fit on a drive that could not hold the game and all setup files at the same time. Helix works only with setup files that you already have on your PC.

<p align="center">
  <a href="#screenshots">Screenshots</a> ·
  <a href="#installation">Installation</a> ·
  <a href="#features">Features</a> ·
  <a href="#how-to-use">How to use</a> ·
  <a href="#reference">Reference</a> ·
  <a href="#building-from-source">Building from source</a> ·
  <a href="#license">License</a>
</p>

---

## Screenshots

Everything is managed from one window: pick the **setup folder** and the **install folder**, check the install plan, then press **Install and free space**. The install plan shows each archive as Waiting, Extracting, Checked, Deleted or Kept, with the overall progress, installed size, freed space and the activity log.

<p align="center">
  <img src="docs/screenshot.png" alt="Helix window" width="100%">
</p>

## Installation

### What you need

| Requirement | Details |
|---|---|
| **A PC** | Windows 10 or 11 (64-bit) |
| **Disk and network** | Free disk space for the game plus one archive, and an internet connection for the first download |
| **Your own setup files** | The setup folder with `setup.exe` and the `.bin` files of the game you want to install |
| **Administrator rights** | The codecs create `Global\` shared memory. The app asks for them with a UAC prompt when the install starts |

### Install and start

1. Download `Helix-Setup-<version>.exe` from the [Releases](https://github.com/ar3xh/helix/releases/latest).
2. Run the setup file and follow the wizard: choose the install folder, the Start menu folder (or no Start menu entries) and the desktop shortcut. It installs Helix to `C:\Program Files\Helix` and adds an uninstaller.
3. Follow [How to use](#how-to-use): pick your setup folder, pick your install folder and press **Install and free space**.

Helix updates itself: it checks GitHub releases on start and shows a notice when a new version is out. **Update now** downloads the new setup, checks its SHA-256 hash, starts the setup and starts Helix again. The title bar also has a **Check for updates** button.

A download page for GitHub Pages is in `site/index.html` (workflow `.github/workflows/pages.yml`).

## Features

<table>
  <tr>
    <td width="50%" valign="top"><b>📦 One archive at a time</b><br>Unpacks each <code>.bin</code> archive, checks the files, deletes that archive, then starts the next one. Peak disk use stays low.</td>
    <td width="50%" valign="top"><b>✅ Checked files</b><br>Checks every unpacked file (size and <code>fitgirl.md5</code>) before it deletes the archive. A failed or cancelled archive is kept.</td>
  </tr>
  <tr>
    <td valign="top"><b>🔁 Retry without rework</b><br>Skips an archive whose files are already complete in the game folder (size and MD5 pass), so a retry does not redo finished work.</td>
    <td valign="top"><b>🔧 Finds codec helpers</b><br>Finds codec helper programs (<code>rpf.exe</code>, <code>ttpf.exe</code>, <code>awc.exe</code>, <code>xt3a\xtool.exe</code>) inside the archives when the setup's tools folder does not have them, and unpacks that archive first.</td>
  </tr>
  <tr>
    <td valign="top"><b>💾 Free-space check</b><br>Checks free space first: free space now, plus the space the archives will free, against the unpacked size.</td>
    <td valign="top"><b>🧠 CLS.ini tuning</b><br>Lowers the codec memory limits in the setup's <code>CLS.ini</code> to fit this PC.</td>
  </tr>
  <tr>
    <td valign="top"><b>🪟 Live window</b><br>Live install plan, per-archive state, overall progress and an activity log. It follows <a href="docs/design.md">docs/design.md</a>.</td>
    <td valign="top"><b>🔔 Update notice</b><br><b>Check for updates</b> in the title bar, or the notice on start, with an <b>Update now</b> button that downloads and installs the new setup.</td>
  </tr>
  <tr>
    <td valign="top"><b>⌨️ Command line tool</b><br><code>Helix.Cli.exe</code> for scripts and automation. See <a href="#reference">Reference</a>.</td>
    <td valign="top"><b>🛠️ Crash report offer</b><br>After an unexpected error the window offers to open a GitHub issue with the version and error text. The error is also saved to <code>%TEMP%\helix-error.log</code>.</td>
  </tr>
</table>

## How to use

**1. Start Helix.** Open **Helix.exe** from the Start menu, the desktop shortcut or the install folder.

**2. Pick the folders.** Pick the **setup folder** (`setup.exe` and the `.bin` files) and the **install folder**. You can also drop a folder on a picker.

**3. Check the plan.** Check the install plan and the free-space line.

**4. Install.** Click **Install and free space**. Accept the UAC prompt.

The window shows each archive as Waiting, Extracting, Checked, Deleted or Kept, with the overall progress, installed size, freed space and the activity log.

> Keep a backup of your setup files until you know the install worked. Helix deletes archives as it goes; that is its purpose.

## Reference

### Supported setups

Helix works with **Inno Setup + FreeArc** setup folders, such as FitGirl repacks:

- `setup.exe` made with Inno Setup that holds `unarc.dll`, `arc.ini` and `CLS.ini`
- one or more `.bin` files that are FreeArc archives (start with `ArC\x01`; each one is a complete archive)

Other installers (ISO, MSI, 7z/RAR, DODI repacks, ...) are rejected with a clear message.
More: [docs/supported-setups.md](docs/supported-setups.md).

### Use the command line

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
More: [docs/troubleshooting.md](docs/troubleshooting.md).

### How it works

1. `innoextract.exe` reads `unarc.dll`, `arc.ini`, `CLS.ini` and helper files out of `setup.exe`.
2. For each `.bin` (in natural order): the 32-bit host `unarc-host-x86.exe` calls the setup's own `unarc.dll!FreeArcExtract`, which unpacks that archive into the install folder.
3. If every file of that archive is already in the game folder (size and MD5 pass), extraction is skipped. Otherwise the archive is unpacked and its files are checked (size and MD5).
4. Only then is that `.bin` deleted. The next archive starts with its space already free.
5. After the last archive, `setup.exe` is deleted (unless `--keep-setup`).

Details: [docs/architecture.md](docs/architecture.md).

### Repository layout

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

## Building from source

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download) on Windows.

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

## Contributing

Contributions are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) and
[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) first. Small, focused pull requests with tests are best.

## Security

Report security problems privately, as described in [SECURITY.md](SECURITY.md).

## License

MIT — see [LICENSE](LICENSE). Bundled third-party tools keep their own licenses
(see `assets/tools/licenses`).

## Disclaimer

> [!WARNING]
> Helix is an independent open-source project and has **no affiliation, association, authorization, endorsement, or connection whatsoever with FitGirl or the repack authors**. Helix does not include, download or distribute games. Use it only with setup files that you have and have the right to use.
