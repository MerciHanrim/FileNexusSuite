# Makes the two packages of a release in windows/artifacts/packages:
#   FileNexusSuite_v<version>_win64_portable.zip   unpack and run
#   FileNexusSuite_v<version>_win64_setup.exe      installer (needs Inno Setup 6.6 or later)
# .NET is inside both, so nothing else has to be installed.
#
#   powershell -ExecutionPolicy Bypass -File tools\package.ps1 [-Iscc <path to ISCC.exe>]

param([string] $Iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe")

$ErrorActionPreference = 'Stop'
$windows = Split-Path $PSScriptRoot
$work = Join-Path $windows 'artifacts\package'
$out = Join-Path $windows 'artifacts\packages'
$app = Join-Path $work 'FileNexusSuite'          # the folder inside the zip
$project = Join-Path $windows 'src\FileNexus.App\FileNexus.App.csproj'

foreach ($d in $work, $out) { if (Test-Path $d) { Remove-Item $d -Recurse -Force } }
New-Item -ItemType Directory $app, $out | Out-Null

# One program file; the five DLLs of WPF stay next to it, so that nothing is unpacked at the start.
dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:DebugType=none '-p:SatelliteResourceLanguages=en%3Bko%3Bja%3Bzh-Hans%3Bzh-Hant' `
    --artifacts-path (Join-Path $work 'build') --disable-build-servers
if ($LASTEXITCODE) { throw 'The build failed.' }
Copy-Item (Join-Path $work 'build\publish\FileNexus.App\release_win-x64\*') $app -Recurse

# The licenses of the program and of everything in it; the installer adds its own
$licenses = New-Item -ItemType Directory (Join-Path $app 'licenses')
Copy-Item (Join-Path (Split-Path $windows) 'LICENSE') (Join-Path $licenses 'FileNexusSuite.txt')
Copy-Item (Join-Path $windows 'THIRD-PARTY-NOTICES.md') $licenses
Copy-Item (Join-Path $windows 'src\FileNexus.App\Assets\Licenses\Apache-2.0.txt') $licenses
$assets = Get-Content (Join-Path $work 'build\obj\FileNexus.App\project.assets.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$packages = @($assets.packageFolders.PSObject.Properties.Name)[0]
$runtime = Get-Content (Join-Path $work 'build\bin\FileNexus.App\release_win-x64\FileNexusSuite.runtimeconfig.json') -Raw | ConvertFrom-Json
$net = ($runtime.runtimeOptions.includedFrameworks | Where-Object name -eq 'Microsoft.NETCore.App').version
$pack = Join-Path $packages "microsoft.netcore.app.runtime.win-x64\$net"
Copy-Item (Join-Path $pack 'LICENSE.TXT') (Join-Path $licenses 'dotnet.txt')
Copy-Item (Join-Path $pack 'THIRD-PARTY-NOTICES.TXT') (Join-Path $licenses 'dotnet-third-party-notices.txt')

$version = (Get-Item (Join-Path $app 'FileNexusSuite.exe')).VersionInfo.ProductVersion
$name = "FileNexusSuite_v${version}_win64"
# tar.exe of Windows, because Compress-Archive of PowerShell 5 writes paths with backslashes
& "$env:SystemRoot\System32\tar.exe" -a -c -f (Join-Path $out "${name}_portable.zip") -C $work 'FileNexusSuite'
if ($LASTEXITCODE) { throw 'The zip file could not be made.' }

if (Test-Path $Iscc) {
    & $Iscc /Qp "/DVersion=$version" "/DApp=$app" "/O$out" "/F${name}_setup" (Join-Path $windows 'installer\FileNexusSuite.iss')
    if ($LASTEXITCODE) { throw 'The installer could not be made.' }
}
else { Write-Warning "Inno Setup was not found ($Iscc): only the portable version was made." }

Get-ChildItem $out -File | ForEach-Object { '{0}  {1:N1} MB  SHA256 {2}' -f $_.Name, ($_.Length / 1MB), (Get-FileHash $_.FullName).Hash }
