# Builds the single-file Windows EXE into release\v<version>\
param([string]$Version = "1.0")
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$out = Join-Path $PSScriptRoot "release\v$Version"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null
dotnet publish src\ValheimSaveEditor\ValheimSaveEditor.csproj -c Release -o $out -nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Get-ChildItem $out | Where-Object { $_.Name -ne 'ValheimSaveEditor.exe' } | Remove-Item -Recurse -Force
Compress-Archive -Path (Join-Path $out 'ValheimSaveEditor.exe') -DestinationPath (Join-Path $out "ValheimSaveEditor-v$Version-Windows.zip") -Force
Get-ChildItem $out | ForEach-Object { "{0,-50} {1,8:N1} MB" -f $_.Name, ($_.Length / 1MB) }
