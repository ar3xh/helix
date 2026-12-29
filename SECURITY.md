# Security Policy

## Supported versions

| Version | Supported |
| --- | --- |
| 1.0.x | yes |

## Reporting a vulnerability

Please do not report security problems in public issues. Use the repository's **Security** tab
and click **Report a vulnerability** (GitHub private security advisory), or contact a maintainer
directly. We will reply as soon as possible and keep you informed about the fix.

Please include:

- the version of Stream Install (window: title bar; CLI: `--version`),
- your Windows version,
- a description of the problem and how to reproduce it,
- the lines from the activity log or CLI output that matter.

Never attach game files, setup.exe or `.bin` archives. Describe them instead.

## What counts as a security problem

Stream Install starts a bundled 32-bit host, loads the setup's own `unarc.dll`, runs `innoextract`
on `setup.exe`, and deletes setup files after a successful check. Problems we care about include:

- a path traversal: writing or deleting files outside the target or setup folder,
- deleting a setup file too early (before its files are verified),
- running a wrong program or loading a DLL from an untrusted folder,
- a crafted archive index that crashes the app or uses too much memory.

## Notes about the tool by design

- The tool asks for administrator rights and runs the setup's own decoder DLLs. Only run it with
  setup folders from a source you trust.
- The setup files are deleted on purpose after they are installed and checked. Keep a backup.
