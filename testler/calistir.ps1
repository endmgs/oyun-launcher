# Cekirdek testlerini derleyip calistirir (Python gerekir). Her sey gecici klasorde olur.
$ErrorActionPreference = 'Stop'
$kok = Split-Path $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$t = Join-Path ([IO.Path]::GetTempPath()) ("endmgs-test-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory "$t\site" | Out-Null
$port = Get-Random -Minimum 20000 -Maximum 40000
$sunucu = $null
try {
    & "$fx\csc.exe" /nologo /codepage:65001 "/out:$t\test.exe" /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\WindowsBase.dll" /r:System.Xaml.dll "$kok\src\Cekirdek.cs" "$kok\src\Logo.cs" "$kok\src\Tema.cs" "$PSScriptRoot\Testler.cs"
    if ($LASTEXITCODE) { throw 'Testler derlenemedi.' }
    $sunucu = Start-Process python -ArgumentList "`"$PSScriptRoot\sunucu.py`"", $port, "`"$t\site`"" -PassThru -WindowStyle Hidden
    Start-Sleep -Milliseconds 1200
    & "$t\test.exe" $t "http://127.0.0.1:$port/"
    $sonuc = $LASTEXITCODE
} finally {
    if ($sunucu) { Stop-Process -Id $sunucu.Id -Force }
    Start-Sleep -Milliseconds 300
    Remove-Item $t -Recurse -Force -ErrorAction SilentlyContinue
}
exit $sonuc
