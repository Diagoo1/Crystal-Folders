# Builds both files of a release into artifacts\release\.   Needs Visual Studio and Inno Setup 6.7 or later.
# Usage: pwsh tools\release.ps1
param([string]$UpdateFeed = '', [string]$Version = '', [string]$To = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (!$To) { $To = "$root\artifacts\release" }
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" | Where-Object { Test-Path $_ } | Select-Object -First 1
if (!$iscc) { throw 'Inno Setup 6 was not found.' }
& "$PSScriptRoot\build.ps1" -UpdateFeed $UpdateFeed -Version $Version -To $To | Out-Null
$number = (Get-Item "$To\CrystalFolders.exe").VersionInfo.ProductVersion
# A virus scanner may hold the new file for a moment, and then the first try fails
foreach ($try in 1..3) {
    & $iscc /Qp "/DVersion=$number" "/DSource=$To" "/DOutput=$To" "$root\installer\CrystalFolders.iss"
    if (!$LASTEXITCODE) { break }
    Start-Sleep 2
}
if ($LASTEXITCODE) { throw 'The setup was not made.' }
"Version $number"
Get-ChildItem "$To\*.exe" | ForEach-Object { '{0}  {1:n2} MB  SHA-256 {2}' -f $_.Name, ($_.Length / 1MB), (Get-FileHash $_).Hash.ToLowerInvariant() }
