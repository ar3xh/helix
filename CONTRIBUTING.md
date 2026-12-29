# Contributing to Helix

Thanks for your interest. This page explains how to set up, build, test and send changes.

## Quick start

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10 or 11.
2. Fork the repository and clone your fork.
3. Build and test:

   ```powershell
   dotnet build Helix.sln -c Release
   dotnet test tests/Helix.Core.Tests/Helix.Core.Tests.csproj -c Release
   ```

4. Start the window:

   ```powershell
   .\src\Helix.App\bin\Release\net8.0-windows\Helix.exe
   ```

The solution has four projects:

| Project | Type | Notes |
| --- | --- | --- |
| `src/Helix.Core` | class library | All install logic. No WPF types. |
| `src/Helix.App` | WPF app | Window, view models, theme. |
| `src/Helix.Cli` | console app | Thin wrapper around Core. |
| `tests/Helix.Core.Tests` | xUnit | Tests for Core. |

## Where to change what

- **Install flow, verification, deletion rules** → `src/Helix.Core/Install/Installer.cs`
- **Archive index reading (footer, directory, LZMA)** → `src/Helix.Core/Archive/FreeArcArchiveReader.cs`
- **Talking to `unarc-host-x86.exe`** → `src/Helix.Core/Extraction/UnarcHost.cs`
- **`CLS.ini` memory tuning** → `src/Helix.Core/Cls/ClsIniTuner.cs`
- **MD5 checking** → `src/Helix.Core/Verification/Md5Verifier.cs`
- **Window layout and theme** → `src/Helix.App/MainWindow.xaml`, `Themes/`
- **View state and commands** → `src/Helix.App/ViewModels/MainViewModel.cs`
- **Native host (C)** → `native/unarc-host/unarc-host.c`

## Coding rules

- Follow `.editorconfig` (file-scoped namespaces, 4 spaces, system usings first).
- Warnings are errors (`TreatWarningsAsErrors` is on). Keep the build clean.
- Nullable reference types are enabled. Do not use `!` unless you explain why in a comment.
- Public types and non-obvious methods get a short XML doc comment.
- The window shows no technical details the user does not need; put details in the activity log.
- Keep `Helix.Core` free of WPF dependencies.

## Safety rules (important)

The tool deletes files. Keep these rules in every change:

1. Never delete a `.bin` before its files are unpacked, verified and inside the target folder.
2. Never delete anything on an error, a cancel, a failed check or an unreadable index.
3. Never write outside the target folder. Use `Md5Verifier.ResolveInside` for archive paths.
4. Do not weaken the free-space check or the 400 MB safety margin without a test and a note in the PR.
5. Unit tests must not touch real game files. Build small archives in code (`TestSupport/ArCBuilder.cs`)
   or use `tests/Helix.Core.Tests/TestData`.

## Tests

- Add a test for every logic change in `Core`. Tests must not need administrator rights or network.
- Run them with:

  ```powershell
  dotnet test tests/Helix.Core.Tests/Helix.Core.Tests.csproj -c Release
  ```

- Real installs need a FitGirl-style setup and administrator rights. Test with hard-linked copies
  (for example `ln setup.exe 01.bin 02.bin` in a temp folder) so the original files stay safe.

## Changing the native host

`assets/tools/unarc-host-x86.exe` is built from `native/unarc-host/unarc-host.c` and must be a
32-bit (x86) program. After a change:

1. Build it with TinyCC: `powershell -File native/unarc-host/build.ps1 -Tcc path\to\tcc.exe`
2. Confirm it is 32-bit (for example `file assets/tools/unarc-host-x86.exe` shows `PE32 ... Intel i386`).
3. Run one real install test before you open the pull request.

## Pull requests

- One topic per pull request. Keep it small.
- Write a short "why" in the description and list what you tested (and what you could not test).
- Update `CHANGELOG.md` under `## [Unreleased]` for user-visible changes.
- Update `docs/` when behavior or support changes.
- All CI checks (build + tests on Windows) must pass.

## Commit messages

Use a short first line in the imperative mood, then a blank line and the reason:

```
Lower codec memory limits on small-RAM PCs

The bundled CLS.ini asks for 75% of total RAM for lolz/magic. When other
programs use memory, extraction failed halfway with "archive data corrupted".
```

## Reporting bugs and ideas

Use the issue templates. For bugs, include the Windows version, the app version, the setup type
and the relevant lines from the activity log (or CLI output). Never upload game files.
