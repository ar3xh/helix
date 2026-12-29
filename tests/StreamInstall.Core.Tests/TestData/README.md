# Test data

`sample-lzma.bin` is a tiny FreeArc-style archive used by `FreeArcArchiveReaderTests`.
It has no game data blocks; it only has a directory block and a footer, both compressed with
LZMA (`lzma:d1m:lc=3:lp=0:pb=2`). The index lists:

| Path | Size | Type |
| --- | ---: | --- |
| `game` | 0 | folder |
| `game/data` | 0 | folder |
| `game/data/level1.pak` | 123456 | file |
| `game/data/level2.pak` | 654321 | file |
| `readme.txt` | 42 | file |

Total unpacked size: 777819 bytes.

The other tests build "storing" (uncompressed) archives in code with `TestSupport/ArCBuilder.cs`.
