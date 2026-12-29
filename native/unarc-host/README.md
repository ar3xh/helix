# unarc-host (32-bit host)

`unarc-host.c` compiles to `assets/tools/unarc-host-x86.exe`.

## Why it exists

A FitGirl-style `setup.exe` embeds `unarc.dll` (32-bit x86) and its codec helpers. `unarc.dll` does
the whole extraction of one `.bin` archive with a single exported call, `FreeArcExtract`.
Because the DLL is 32-bit, only a 32-bit process can load it. This small C program is that process.

It does four things:

1. Loads `<tools_dir>\unarc.dll` with the working folder set to `<tools_dir>` (the DLL finds
   `cls-*.dll`, `arc.ini` and helpers next to itself).
2. Creates the `Init_MapFile_` file mapping with the text `Global\`. The `cls-srep` proxy DLL reads
   this mapping to learn the shared-memory prefix; the real installer creates it too.
3. Calls `FreeArcExtract` with the installer callback, so overwrite is answered with `y`, password
   with `n`, and progress is printed.
4. Prints progress lines on stdout for Stream Install:

```
read <mb> <total_mb> <write_mb>
write <mb> <total_mb> <write_mb>
file <name>
error <code> <text>
result <code>
```

Exit code: `0` when `result` is `0`, `1` when the decoder failed, `2` for usage or load errors.

## Usage

```
unarc-host-x86.exe <tools_dir> <x|t|l> <archive> [extra unarc options...]
```

Stream Install runs it as:

```
unarc-host-x86.exe <tools_dir> x <archive> -o+ -cfg<tools_dir>\arc.ini -dp<target> -w<work_tmp>
```

## Build

TinyCC (win32 build):

```powershell
powershell -File build.ps1 -Tcc C:\tools\tcc\tcc.exe
```

MinGW-w64 (i686):

```bash
gcc -m32 -O2 -o ..\..\assets\tools\unarc-host-x86.exe unarc-host.c
```

The output must be a 32-bit PE (`PE32 ... Intel i386`). Run one real install test before committing
a rebuilt `unarc-host-x86.exe`.
