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
dotnet build StreamInstall.sln -c Release
dotnet test tests/StreamInstall.Core.Tests/StreamInstall.Core.Tests.csproj -c Release --no-build
```

The build copies the bundled tools (`assets/tools`) into a `bin` folder next to each program.
The programs look for `innoextract.exe` and `unarc-host-x86.exe` in `<program folder>\bin`.
You can start them from the build folder without extra setup.

## Run

```powershell
# window
.\src\StreamInstall.App\bin\Release\net8.0-windows\StreamInstall.exe

# command line
.\src\StreamInstall.Cli\bin\Release\net8.0-windows\StreamInstall.Cli.exe --help
```

## Publish a self-contained build

The default build needs the .NET 8 Desktop Runtime on the PC. To make folders that run without
.NET installed:

```powershell
dotnet publish src/StreamInstall.App/StreamInstall.App.csproj -c Release -r win-x64 --self-contained true -o publish/gui
dotnet publish src/StreamInstall.Cli/StreamInstall.Cli.csproj -c Release -r win-x64 --self-contained true -o publish/cli
```

Zip the folders and share them. The release workflow does this for every `v*` tag.

## Projects and dependencies

| Project | Target | Packages |
| --- | --- | --- |
| `StreamInstall.Core` | `net8.0-windows` | SharpCompress 0.50.12 (MIT) — raw LZMA1 decoding for archive indexes |
| `StreamInstall.App` | `net8.0-windows`, WPF | none beyond Core |
| `StreamInstall.Cli` | `net8.0-windows` | none beyond Core |
| `StreamInstall.Core.Tests` | `net8.0-windows` | xUnit, Microsoft.NET.Test.Sdk |

Version numbers are in `Directory.Build.props` (`<Version>`). The window shows the value in its
title bar.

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

## CI

`.github/workflows/ci.yml` runs on `windows-latest` for pushes and pull requests: restore, build in
Release, run the tests. `.github/workflows/release.yml` runs on `v*` tags and attaches self-contained
zips for the window and the CLI to a GitHub release.
