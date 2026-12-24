# Builds the one-file CrystalFolders.exe into artifacts\.   Needs Visual Studio.
# Usage: pwsh tools\build.ps1
# For trying the update: -UpdateFeed http://localhost:... -Version 1.1 -To another folder
param([string]$Configuration = 'Release', [string]$UpdateFeed = '', [string]$Version = '', [string]$To = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -prerelease -requires Microsoft.Component.MSBuild -find 'MSBuild\**\amd64\MSBuild.exe' | Select-Object -First 1
if (!$msbuild) { throw 'Visual Studio was not found.' }
$more = @(); if ($UpdateFeed) { $more += "-p:UpdateFeed=$UpdateFeed" }; if ($Version) { $more += "-p:AppVersion=$Version" }
if (!$To) { $To = "$root\artifacts" }
& $msbuild "$root\src\CrystalFolders.csproj" -restore -m:2 -nodeReuse:false -v:q -nologo "-p:Configuration=$Configuration" -p:RoslynCompilerType=Framework -p:NoWarn=NETSDK1234 @more
if ($LASTEXITCODE) { throw 'The build failed.' }
New-Item -ItemType Directory -Force $To | Out-Null
Copy-Item "$root\src\bin\$Configuration\net48\CrystalFolders.exe" $To -Force
Get-Item "$To\CrystalFolders.exe" | Select-Object FullName, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
