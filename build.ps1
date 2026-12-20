param([string]$Out = 'TetFan.exe')
$ErrorActionPreference = 'Stop'
$d = $PSScriptRoot
New-Item -ItemType Directory -Force "$d\dist" | Out-Null
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$cscArgs = @('/nologo', '/codepage:65001', '/target:winexe', '/optimize+', "/out:$d\dist\$Out",
    '/r:System.Management.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
    "/win32manifest:$d\app.manifest")
$ico = Join-Path $d 'assets\app.ico'
if (Test-Path $ico) { $cscArgs += "/win32icon:$ico"; Write-Host "Ikon gomuluyor: $ico" } else { Write-Host 'assets\app.ico yok, ikonsuz derleniyor.' }
$cscArgs += "$d\TetFan.cs"
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "Derleme basarisiz" }
Write-Host "Derleme tamam: $d\dist\$Out"
