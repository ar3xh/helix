# Signs Helix binaries with the certificate in SIGN_PFX_BASE64 / SIGN_PFX_PASSWORD.
# Used by .github/workflows/release.yml when the signing secrets are set.
param(
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Files
)

$ErrorActionPreference = "Stop"

if (-not $env:SIGN_PFX_BASE64) {
    throw "SIGN_PFX_BASE64 is not set."
}

if (-not $Files -or $Files.Count -eq 0) {
    throw "Give at least one file to sign."
}

$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter "signtool.exe" -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
    Sort-Object FullName -Descending |
    Select-Object -First 1
if (-not $signtool) {
    throw "signtool.exe was not found in the Windows SDK."
}

$pfx = Join-Path $env:RUNNER_TEMP "helix-sign.pfx"
[IO.File]::WriteAllBytes($pfx, [Convert]::FromBase64String($env:SIGN_PFX_BASE64))
try {
    foreach ($file in $Files) {
        if (-not (Test-Path $file)) {
            throw "File not found: $file"
        }

        & $signtool.FullName sign /fd sha256 /tr "http://timestamp.digicert.com" /td sha256 /f $pfx /p $env:SIGN_PFX_PASSWORD $file
        if ($LASTEXITCODE -ne 0) {
            throw "signtool failed for $file (exit code $LASTEXITCODE)."
        }
    }
} finally {
    Remove-Item $pfx -Force -ErrorAction SilentlyContinue
}
