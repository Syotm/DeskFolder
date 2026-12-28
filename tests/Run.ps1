param([string]$Sample, [string]$Scratch = [IO.Path]::GetTempPath())
$ErrorActionPreference='Stop'
$dir = Join-Path $Scratch ('DeskFolder-check-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$bin = Join-Path $PSScriptRoot 'bin\Release\net48'
Copy-Item -LiteralPath "$bin\DeskFolder.exe","$bin\DeskFolder.Tests.exe" -Destination $dir
Write-Output $dir
try {
    if ($Sample) { & "$dir\DeskFolder.Tests.exe" $Sample }
    else { & "$dir\DeskFolder.Tests.exe" }
    if ($LASTEXITCODE) { throw "Checks failed ($LASTEXITCODE)" }
}
finally {
    if ($Sample) {
        foreach ($file in 'config.xml','config.xml.bak','config.xml.v1','config.xml.tmp','config.xml.v1.tmp','config.xml.bak.tmp','error.log') {
            $path = Join-Path $dir "data\$file"
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
        }
    }
}
