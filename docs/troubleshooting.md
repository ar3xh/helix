# Troubleshooting

The activity log in the window (and the CLI output) tells you what happened. The window also
writes unexpected errors to `%TEMP%\helix-error.log`.

## "Administrator rights were not granted"

The extraction codecs create `Global\` shared memory and need administrator rights.
Accept the UAC prompt, or start the program from an administrator terminal.

CLI: do not use `--no-elevate` unless the terminal is already elevated.

## "setup.exe has no unarc.dll. This is not an Inno Setup + FreeArc installer..."

`setup.exe` was read, but it does not contain the expected FreeArc tools. The folder is a different
kind of installer. Helix supports only Inno Setup + FreeArc setups. Nothing was changed.

## "<name> is not a FreeArc archive."

The `.bin` file does not start with `ArC\x01`. Check that the folder holds the right setup files,
or that the download is complete.

## "Not enough free space"

The check uses: free space now + space freed by deleting the archives, against the unpacked size
plus a 400 MB safety margin. Free some space on the target drive or pick another drive.
This check is skipped when an archive index cannot be read.

## "No FreeArc footer was found" / "index not readable"

The archive index could not be read, but extraction can still work. The tool shows
"unpacked size unknown" for that archive and skips the size check for its files. MD5 checking still
works for files listed in `fitgirl.md5`. If extraction also fails, the `.bin` file may be damaged.

## Extraction fails with "unarc error code -1" and "archive data corrupted"

This usually means the codec could not get enough memory.

- Close other programs that use much RAM, then run again.
- Helix already lowers the `CLS.ini` memory limits for the PC it runs on. If it still
  fails, edit the extracted `CLS.ini` is not possible (it is temporary), so instead run again after
  freeing memory.
- Check that the target drive has free space during extraction (the `.helix-tmp` folder
  is on the target drive).

The failed archive is kept. Run the install again to retry.

If the error comes right at the start of the first archive, also check the codec helper programs:
some repacks (for example Grand Theft Auto VI) keep `rpf.exe`, `ttpf.exe`, `awc.exe` or
`xt3a\xtool.exe` from `arc.ini` inside the last `.bin` archive instead of the setup's `tmp` folder.
Helix reads `arc.ini`, unpacks the archive that holds a missing helper first and copies the helper
and the files in its folder into the tools folder before it starts the other archives.
When no archive holds a needed helper, Helix stops before unpacking and names the missing program
("Missing codec helper program(s): ..."). Check that all `.bin` files of the repack are present and
that `setup.exe` and the `.bin` files belong to the same release.

## "check failed for <archive>: N missing, M bad"

A file of that archive is missing, has the wrong size, or its MD5 does not match
`fitgirl.md5`. The archive was kept. Run the install again; if it fails at the same file,
the archive or the disk may be damaged.

## "... file(s) already in place; skipping extraction of <archive>"

This is normal on a retry. Every file of the archive is in the game folder and passed the size
and MD5 check, so Helix skips the extraction and deletes the archive. You can also delete the
archive again only if a file fails the check; Helix then unpacks that archive again.

## The update notice does not show

The window asks GitHub for the latest release on start. No internet, a proxy, or a release
marked as draft or pre-release gives no notice. Open the release page from the README to
check by hand.

## "no progress for 15 minutes; stopped"

The decoder showed no progress for 15 minutes. The host process was stopped and the archive was
kept. Check free space and memory, then run again.

## The window closes and a "could not start" message appears

The error is also written to `%TEMP%\helix-error.log`. Make sure the complete build or
release was unpacked, including the `bin` folder next to `Helix.exe`.

## A stale `bin` folder is missing

Both programs need `innoextract.exe` and `unarc-host-x86.exe` in a `bin` folder next to the
program. Copy the whole release folder, not only the `.exe`.

## Antivirus or SmartScreen warnings

The programs are unsigned, so Windows may show a SmartScreen warning. The tool also starts a
32-bit helper that loads DLLs from `setup.exe`; some antivirus software may inspect this. Only use
setup folders from a source you trust.
