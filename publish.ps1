# Builds the release binaries into release\v<version>\:
#   Windows\ValheimSaveEditor.exe                       (WPF, self-contained single file)
#   Windows\ValheimSaveEditor-v<version>-Windows.zip
#   Linux\ValheimSaveEditor                             (Avalonia, self-contained single file, linux-x64)
#   Linux\ValheimSaveEditor-v<version>-Linux-x64.tar.gz
# -Edition Windows|Linux builds only that one and leaves the other folder alone.
param([string]$Version = "1.2.1", [ValidateSet('All', 'Windows', 'Linux')][string]$Edition = 'All')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$out = Join-Path $PSScriptRoot "release\v$Version"
$win = Join-Path $out 'Windows'
$lin = Join-Path $out 'Linux'

if ($Edition -ne 'Linux') {
    if (Test-Path $win) { Remove-Item $win -Recurse -Force }
    New-Item -ItemType Directory -Force $win | Out-Null
    dotnet publish src\ValheimSaveEditor\ValheimSaveEditor.csproj -c Release -o $win -nologo
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Get-ChildItem $win | Where-Object { $_.Name -ne 'ValheimSaveEditor.exe' } | Remove-Item -Recurse -Force
    Compress-Archive -Path (Join-Path $win 'ValheimSaveEditor.exe') -DestinationPath (Join-Path $win "ValheimSaveEditor-v$Version-Windows.zip") -Force
}

if ($Edition -ne 'Windows') {
    if (Test-Path $lin) { Remove-Item $lin -Recurse -Force }
    New-Item -ItemType Directory -Force $lin | Out-Null
    dotnet publish src\ValheimSaveEditor.Linux\ValheimSaveEditor.Linux.csproj -c Release -r linux-x64 -o $lin -nologo
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Get-ChildItem $lin | Where-Object { $_.Name -ne 'ValheimSaveEditor' } | Remove-Item -Recurse -Force
    # tar.gz keeps the executable bit for Linux users
    $tgz = Join-Path $lin "ValheimSaveEditor-v$Version-Linux-x64.tar.gz"
    $py = if (Get-Command py -ErrorAction SilentlyContinue) { 'py' } else { 'python' }
    $pyArgs = if ($py -eq 'py') { @('-3', '-I') } else { @('-I') }
    & $py @pyArgs -c "import tarfile,sys; t=tarfile.open(sys.argv[1],'w:gz'); ti=t.gettarinfo(sys.argv[2],'ValheimSaveEditor'); ti.mode=0o755; ti.uid=ti.gid=0; ti.uname=ti.gname=''; t.addfile(ti, open(sys.argv[2],'rb')); t.close()" $tgz (Join-Path $lin 'ValheimSaveEditor')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    # zip for Nexus (no .tar.gz upload there); unix mode 0755 stored in the entry
    $zip = Join-Path $lin "ValheimSaveEditor-v$Version-Linux-x64.zip"
    & $py @pyArgs -c "import zipfile,sys; z=zipfile.ZipFile(sys.argv[1],'w',zipfile.ZIP_DEFLATED,compresslevel=9); zi=zipfile.ZipInfo('ValheimSaveEditor',(2026,1,1,0,0,0)); zi.external_attr=0o100755<<16; zi.create_system=3; zi.compress_type=zipfile.ZIP_DEFLATED; z.writestr(zi, open(sys.argv[2],'rb').read()); z.close()" $zip (Join-Path $lin 'ValheimSaveEditor')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Get-ChildItem $out -Recurse -File | ForEach-Object { "{0,-60} {1,8:N1} MB" -f $_.FullName.Substring($PSScriptRoot.Length + 1), ($_.Length / 1MB) }
