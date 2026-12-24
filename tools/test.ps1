# Builds and runs the engine tests.   Usage: pwsh tools\test.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -prerelease -requires Microsoft.Component.MSBuild -find 'MSBuild\**\amd64\MSBuild.exe' | Select-Object -First 1
$vstest = & $vswhere -latest -prerelease -find 'Common7\IDE\**\vstest.console.exe' | Select-Object -First 1
& $msbuild "$root\tests\CrystalFolders.Tests.csproj" -restore -nodeReuse:false -v:q -nologo -p:RoslynCompilerType=Framework -p:NoWarn=NETSDK1234
if ($LASTEXITCODE) { throw 'The build failed.' }
& $vstest "$root\tests\bin\Debug\net48\CrystalFolders.Tests.dll"
if ($LASTEXITCODE) { throw 'Tests failed.' }
