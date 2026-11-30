<#
.SYNOPSIS
  Build the Alien Skies Windows installer, AlienSkies-<version>-windows-setup.exe.

.DESCRIPTION
  1. Publishes a self-contained AlienSkies.scr (publish.ps1 -SelfContained), so users need no .NET runtime.
  2. Signs it, when a code-signing certificate is given.
  3. Compiles AlienSkies.iss with Inno Setup 6 (winget install JRSoftware.InnoSetup, or choco install innosetup).
  4. Signs the installer, when a certificate is given.

  -Stamp YYddd.hhmm   release number (default: the build time)
  -PfxFile / -PfxPassword, or the WINDOWS_PFX_BASE64 / WINDOWS_PFX_PASSWORD environment variables (as GitHub
  Actions secrets supply them): Authenticode certificate. Without one, everything is built unsigned and Windows
  SmartScreen shows "Windows protected your PC" (More info > Run anyway) the first time the installer is run.

  Output: artifacts\installers\AlienSkies-<version>-windows-setup.exe and artifacts\installers\AlienSkies-<version>.scr
#>
param(
    [string]$Stamp = "",
    [string]$PfxFile = "",
    [string]$PfxPassword = ""
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
Set-Location $root

if (-not $Stamp) {
    $now = Get-Date
    $Stamp = "{0:yy}{1:000}.{0:HHmm}" -f $now, $now.DayOfYear
}
if ($Stamp -notmatch '^\d{5}\.\d{4}$') { throw "Stamp must look like 26331.0718, not '$Stamp'." }
# Windows file versions are four numbers up to 65535: 26331.0718 -> 26331.718.0.0
$parts = $Stamp.Split('.')
$fileVersion = "{0}.{1}.0.0" -f [int]$parts[0], [int]$parts[1]

$out = Join-Path $root "artifacts\installers"
New-Item -ItemType Directory -Force -Path $out | Out-Null

Write-Host "==> publish AlienSkies.scr ($Stamp)"
& (Join-Path $root "publish.ps1") -SelfContained -Stamp $Stamp
$scr = Join-Path $root "artifacts\AlienSkies.scr"

# Optional Authenticode signing.
if (-not $PfxFile -and $env:WINDOWS_PFX_BASE64) {
    $PfxFile = Join-Path ([IO.Path]::GetTempPath()) "alienskies-signing.pfx"
    [IO.File]::WriteAllBytes($PfxFile, [Convert]::FromBase64String($env:WINDOWS_PFX_BASE64))
    $PfxPassword = $env:WINDOWS_PFX_PASSWORD
}
function Sign-File([string]$path) {
    if (-not $PfxFile) { return }
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $signtool) { throw "signtool.exe not found (install the Windows SDK)." }
    Write-Host "==> sign $path"
    & $signtool.FullName sign /fd SHA256 /td SHA256 /tr http://timestamp.digicert.com /f $PfxFile /p $PfxPassword $path
    if ($LASTEXITCODE -ne 0) { throw "signtool failed on $path" }
}
Sign-File $scr

$iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { $iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source }
if (-not $iscc) { throw "Inno Setup 6 not found: winget install JRSoftware.InnoSetup" }

Write-Host "==> Inno Setup"
& $iscc /Q "/DAppVersion=$Stamp" "/DFileVersion=$fileVersion" "/DScrFile=$scr" "/DOutDir=$out" `
    (Join-Path $PSScriptRoot "AlienSkies.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed" }

$setup = Join-Path $out "AlienSkies-$Stamp-windows-setup.exe"
Sign-File $setup
Copy-Item $scr (Join-Path $out "AlienSkies-$Stamp.scr") -Force

if ($env:WINDOWS_PFX_BASE64) { Remove-Item $PfxFile -Force -ErrorAction SilentlyContinue }
Write-Host "Built $setup"
