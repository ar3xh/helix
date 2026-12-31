# Building

## Requirements

- Windows 10 or 11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Git

Check the SDK:

```powershell
dotnet --version
```

It must print an `8.0.x` version. The runtime alone is not enough; you need the SDK.

## Build and test

```powershell
dotnet build Helix.sln -c Release
dotnet test tests/Helix.Core.Tests/Helix.Core.Tests.csproj -c Release --no-build
```

The build copies the bundled tools (`assets/tools`) into a `bin` folder next to each program.
The programs look for `innoextract.exe` and `unarc-host-x86.exe` in `<program folder>\bin`.
You can start them from the build folder without extra setup.

## Run

```powershell
# window
.\src\Helix.App\bin\Release\net8.0-windows\Helix.exe

# command line
.\src\Helix.Cli\bin\Release\net8.0-windows\Helix.Cli.exe --help
```

## Publish a self-contained build

The default build needs the .NET 8 Desktop Runtime on the PC. To make folders that run without
.NET installed:

```powershell
dotnet publish src/Helix.App/Helix.App.csproj -c Release -r win-x64 --self-contained true -o publish/gui
dotnet publish src/Helix.Cli/Helix.Cli.csproj -c Release -r win-x64 --self-contained true -o publish/cli
```

Zip the folders and share them. The release workflow does this for every `v*` tag.

## Projects and dependencies

| Project | Target | Packages |
| --- | --- | --- |
| `Helix.Core` | `net8.0-windows` | SharpCompress 0.50.12 (MIT) — raw LZMA1 decoding for archive indexes |
| `Helix.App` | `net8.0-windows`, WPF | none beyond Core |
| `Helix.Cli` | `net8.0-windows` | none beyond Core |
| `Helix.Core.Tests` | `net8.0-windows` | xUnit, Microsoft.NET.Test.Sdk |

Version numbers are in `Directory.Build.props` (`<Version>`). The window shows the value in its
title bar and compares it with the latest GitHub release for the update notice. Bump `<Version>`
and `CHANGELOG.md` before a release tag.

## Native host

`assets/tools/unarc-host-x86.exe` is the compiled `native/unarc-host/unarc-host.c`. It is 4.6 KB and
must stay 32-bit (x86), because the setup's `unarc.dll` is 32-bit.

Rebuild it with TinyCC:

```powershell
# tcc.exe is 32-bit TinyCC (tcc-0.9.27-win32-bin)
powershell -File native/unarc-host/build.ps1 -Tcc C:\tools\tcc\tcc.exe
```

or with MinGW-w64 (i686):

```powershell
gcc -m32 -O2 -o assets\tools\unarc-host-x86.exe native\unarc-host\unarc-host.c
```

Check the result is x86 (`file` prints `PE32 ... Intel i386`), then run a real install test.

## Bundled tools

| File | Source | License |
| --- | --- | --- |
| `assets/tools/innoextract.exe` | [innoextract](https://constexpr.org/innoextract/) 1.9 (Windows build) | zlib (see `assets/tools/licenses`) |
| `assets/tools/unarc-host-x86.exe` | built from `native/unarc-host/unarc-host.c` | MIT (this project) |

License files for innoextract's bundled libraries (Boost, liblzma, libstdc++) are in
`assets/tools/licenses`.

## Build the Windows setup installer

`installer/helix.iss` is an [Inno Setup](https://jrsoftware.org/isinfo.php) 6 script. It is not
the setup itself: the Inno Setup compiler (`ISCC.exe`) builds the setup program
`Helix-Setup-<version>.exe` from it. Install Inno Setup 6 first:

```powershell
winget install -e --id JRSoftware.InnoSetup
```

Then publish the window app and compile the script:

```powershell
dotnet publish src/Helix.App/Helix.App.csproj -c Release -r win-x64 --self-contained true -o publish/gui
$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
& $iscc "/DMyAppVersion=1.1.0" installer\helix.iss
```

The result is `dist\Helix-Setup-1.1.0.exe` (about 70 MB, self-contained). The wizard lets the
user pick the install folder, the Start menu folder (or none) and a desktop shortcut. It
installs into `Program Files\Helix` and registers an uninstaller.

The release workflow attaches this file to every `v*` release. Keep the asset name
`Helix-Setup-<version>.exe`: the in-app updater downloads it and runs it with `/SILENT`.

## Code signing

The release is unsigned by default, so Windows SmartScreen can show a warning. To sign the
programs and the setup, add two repository secrets:

| Secret | Value |
| --- | --- |
| `SIGN_PFX_BASE64` | Base64 text of a `.pfx` code signing certificate |
| `SIGN_PFX_PASSWORD` | Password of that `.pfx` file |

When both exist, the release workflow signs `Helix.exe`, `Helix.Cli.exe` and the setup with
`signtool.exe` (SHA-256, DigiCert timestamp) using `installer/sign.ps1`. Without them the signing
steps are skipped.

## Download page

`site/index.html` is a static page for GitHub Pages. Set **Settings > Pages > Source** to
**GitHub Actions** once; after that every push to `site/` deploys it with
`.github/workflows/pages.yml`. The download button asks the GitHub API for the newest
`Helix-Setup-*.exe` and falls back to the releases page.

## CI

`.github/workflows/ci.yml` runs on `windows-latest` for pushes and pull requests: restore, build in
Release, run the tests, and in a second job publish the window app, build the setup installer,
install it silently into a temp folder, check `Helix.exe` and the bundled tools, and run the
uninstaller. `.github/workflows/release.yml` runs on `v*` tags, signs when the signing secrets
are set, and attaches the setup exe and self-contained zips for the window and the CLI to a
GitHub release.
