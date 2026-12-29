## What and why

<!-- What does this change do, and why is it needed? -->

## How it was tested

<!-- Commands you ran, what passed, and what you could not test (for example real installs). -->

## Checklist

- [ ] `dotnet build StreamInstall.sln -c Release` passes with no warnings
- [ ] `dotnet test tests/StreamInstall.Core.Tests/StreamInstall.Core.Tests.csproj -c Release` passes
- [ ] Logic changes in `StreamInstall.Core` have tests
- [ ] Deletion rules are kept: a `.bin` is deleted only after its files are unpacked and checked
- [ ] `CHANGELOG.md` is updated under `## [Unreleased]` for user-visible changes
- [ ] `docs/` is updated when behavior or support changes
- [ ] I tested a real install if the change touches extraction, the native host or `CLS.ini`
