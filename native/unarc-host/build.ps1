param(
    [string]$Tcc = "tcc"
)

# Builds the 32-bit host that loads the setup's unarc.dll.
# Tcc is the path to TinyCC (32-bit build), for example C:\tools\tcc\tcc.exe.
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = Join-Path $root "unarc-host.c"
$output = Join-Path $root "..\..\assets\tools\unarc-host-x86.exe"

& $Tcc -m32 -O2 -o $output $source
if ($LASTEXITCODE -ne 0) {
    throw "TinyCC failed with exit code $LASTEXITCODE"
}

Write-Host "Built $output"
