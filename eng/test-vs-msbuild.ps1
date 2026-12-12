$ErrorActionPreference = 'Stop'

# Windows-only: verifies the net472 consumer with Visual Studio MSBuild.
# CI runs this script only in the windows-latest vs-msbuild job.

$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'tests/consumers/msbuild-vs/Consumer.csproj'
$consumerDir = Split-Path $project -Parent
$config = Join-Path $consumerDir 'NuGet.Config'
$output = Join-Path $consumerDir 'Resources/settings.resx'

dotnet restore $project --configfile $config --force
if ($LASTEXITCODE -ne 0) { throw 'dotnet restore failed.' }

$msbuild = $env:MSBUILD_EXE_PATH
if (-not $msbuild) {
    $command = Get-Command msbuild -ErrorAction SilentlyContinue
    if ($command) { $msbuild = $command.Source }
}

if (-not $msbuild) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    if (Test-Path $vswhere) {
        $msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
    }
}

if (-not $msbuild) { throw 'MSBuild.exe was not found.' }

& $msbuild $project /t:Rebuild /v:minimal /nologo
if ($LASTEXITCODE -ne 0) { throw "MSBuild failed with exit code $LASTEXITCODE." }
if (-not (Test-Path $output)) { throw 'The generated RESX file was not found.' }

'Visual Studio MSBuild consumer passed.'
