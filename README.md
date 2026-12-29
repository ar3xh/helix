# Stream Install

**Install an Inno Setup + FreeArc game setup without doubling the disk use.**

![Stream Install window](docs/screenshot.png)

Stream Install unpacks each `.bin` archive of a FitGirl-style setup with the setup's own decoder,
checks every file that came out of it, and then deletes that archive before it starts the next one.
Peak disk use stays close to the installed game plus one archive, so a large game can fit on a
drive that could not hold the game and all setup files at the same time.

## Features

- Works with any number of `.bin` archives, with any names and sizes (sorted in natural order).
- Checks every unpacked file (size and `fitgirl.md5`) before it deletes the archive.
- Deletes a `.bin` only after its files are in place and checked. A failed or cancelled archive is kept.
- Checks free space first: free space now, plus the space the archives will free, against the unpacked size.
- Lowers the codec memory limits in the setup's `CLS.ini` to fit this PC.
- Modern WPF window with a live install plan, per-archive state, overall progress and an activity log.
- Command line tool for scripts and automation.

## Supported setups

Stream Install works with **Inno Setup + FreeArc** setup folders, such as FitGirl repacks:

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

1. Start `StreamInstall.exe`.
2. Pick the **setup folder** (`setup.exe` and the `.bin` files) and the **install folder**.
   You can also drop a folder on a picker.
3. Check the install plan and the free-space line.
4. Click **Install and free space**. Accept the UAC prompt.

The window shows each archive as Waiting, Extracting, Checked, Deleted or Kept, with the overall
progress, installed size, freed space and the activity log.

## Use the command line

```powershell
StreamInstall.Cli.exe "D:\Games\Until Then" "C:\Games\Until Then"
```

| Option | What it does |
| --- | --- |
| `--dry-run` | Show the install plan and exit (nothing is changed) |
| `--keep-setup` | Keep `setup.exe` after the install |
| `--no-verify` | Skip the MD5 check (sizes are still checked) |
| `--no-elevate` | Do not ask for administrator rights |
| `-h`, `--help` | Show help |
| `--version` | Show the version |

Exit codes: `0` success, `1` failure, `2` bad arguments, `130` cancelled.

> Keep a backup of your setup files until you know the install worked. Stream Install deletes
> archives as it goes; that is its purpose.

## Build from source

```powershell
git clone <url of your fork or this repository>
cd StreamInstall
dotnet build StreamInstall.sln -c Release
dotnet test tests/StreamInstall.Core.Tests/StreamInstall.Core.Tests.csproj -c Release
```

Build output:

- `src/StreamInstall.App/bin/Release/net8.0-windows/StreamInstall.exe` — the window
- `src/StreamInstall.Cli/bin/Release/net8.0-windows/StreamInstall.Cli.exe` — the command line tool

Publish a self-contained build that runs on PCs without .NET 8 installed:

```powershell
dotnet publish src/StreamInstall.App/StreamInstall.App.csproj -c Release -r win-x64 --self-contained true -o publish/gui
dotnet publish src/StreamInstall.Cli/StreamInstall.Cli.csproj -c Release -r win-x64 --self-contained true -o publish/cli
```

More: [docs/building.md](docs/building.md).

## How it works

1. `innoextract.exe` reads `unarc.dll`, `arc.ini`, `CLS.ini` and helper files out of `setup.exe`.
2. For each `.bin` (in natural order): the 32-bit host `unarc-host-x86.exe` calls the setup's own
   `unarc.dll!FreeArcExtract`, which unpacks that archive into the install folder.
3. The files of that archive are checked (size and MD5).
4. Only then is that `.bin` deleted. The next archive starts with its space already free.
5. After the last archive, `setup.exe` is deleted (unless `--keep-setup`).

Details: [docs/architecture.md](docs/architecture.md).

## Repository layout

| Path | What it is |
| --- | --- |
| `src/StreamInstall.Core` | Library: archive index reader, installer flow, host runner, MD5 check, CLS.ini tuner |
| `src/StreamInstall.App` | WPF window |
| `src/StreamInstall.Cli` | Command line tool |
| `tests/StreamInstall.Core.Tests` | xUnit tests for the core library |
| `assets/tools` | Bundled `innoextract.exe`, native `unarc-host-x86.exe`, their license files |
| `native/unarc-host` | C source of the 32-bit host and its build script |
| `docs` | Architecture, supported setups, building, troubleshooting |

## Contributing

Contributions are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) and
[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) first. Small, focused pull requests with tests are best.

## Security

Report security problems privately, as described in [SECURITY.md](SECURITY.md).

## License

MIT — see [LICENSE](LICENSE). Bundled third-party tools keep their own licenses
(see `assets/tools/licenses`).
