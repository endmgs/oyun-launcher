# Arka plan manzarasını ve simgeyi yeniden çizer (src\manzara.jpg, src\ikon.ico).
$ErrorActionPreference = 'Stop'
$kok = Split-Path $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$exe = Join-Path ([IO.Path]::GetTempPath()) ("gorunum-" + [guid]::NewGuid().ToString('N') + ".exe")
& "$fx\csc.exe" /nologo /codepage:65001 /utf8output "/out:$exe" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationFramework.dll" /r:System.Xaml.dll "$PSScriptRoot\Gorunum.cs"
if ($LASTEXITCODE) { throw 'Derlenemedi.' }
& $exe "$kok\src"
$kod = $LASTEXITCODE
Remove-Item $exe
if ($kod) { throw 'Çizilemedi.' }
Get-Item "$kok\src\manzara.jpg", "$kok\src\ikon.ico" | Select-Object Name, Length
