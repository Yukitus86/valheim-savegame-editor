# Packs tools\gamedata.json (output of gen_gamedata.py + gen_extra.py + gen_custom.py) into the embedded resource.
param([string]$Json = "$PSScriptRoot\gamedata.json")
$dst = Join-Path $PSScriptRoot "..\src\ValheimSaveEditor\Data\gamedata.json.gz"
$in = [IO.File]::OpenRead((Resolve-Path $Json)); $out = [IO.File]::Create([IO.Path]::GetFullPath($dst))
$gz = New-Object IO.Compression.GZipStream($out, [IO.Compression.CompressionLevel]::Optimal)
$in.CopyTo($gz); $gz.Close(); $in.Close()
"packed {0:N0} bytes" -f (Get-Item $dst).Length
