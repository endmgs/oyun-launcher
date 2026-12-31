# Simgeyi yeniden çizer (src\ikon.ico).
$ErrorActionPreference = 'Stop'
$kok = Split-Path $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$exe = Join-Path ([IO.Path]::GetTempPath()) ("ikon-" + [guid]::NewGuid().ToString('N') + ".exe")
& "$fx\csc.exe" /nologo /codepage:65001 /utf8output "/out:$exe" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationFramework.dll" /r:System.Xaml.dll "$kok\src\Logo.cs" "$PSScriptRoot\Ikon.cs"
if ($LASTEXITCODE) { throw 'Derlenemedi.' }
& $exe "$kok\src\ikon.ico"
$kod = $LASTEXITCODE
Remove-Item $exe
if ($kod) { throw 'Çizilemedi.' }
Get-Item "$kok\src\ikon.ico" | Select-Object Name, Length
