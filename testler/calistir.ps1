# Cekirdek testlerini derleyip calistirir (Python gerekir). Her sey gecici klasorde olur.
$ErrorActionPreference = 'Stop'
$kok = Split-Path $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$t = Join-Path ([IO.Path]::GetTempPath()) ("endmgs-test-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory "$t\site" | Out-Null
$port = Get-Random -Minimum 20000 -Maximum 40000
$sunucu = $null
$sahte = $null
try {
    & "$fx\csc.exe" /nologo /codepage:65001 "/out:$t\test.exe" /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Security.dll "$kok\src\Cekirdek.cs" "$kok\src\Sosyal.cs" "$kok\src\Logo.cs" "$kok\src\Tema.cs" "$PSScriptRoot\Testler.cs"
    if ($LASTEXITCODE) { throw 'Testler derlenemedi.' }
    $sunucu = Start-Process python -ArgumentList "`"$PSScriptRoot\sunucu.py`"", $port, "`"$t\site`"" -PassThru -WindowStyle Hidden
    $sahte = Start-Process python -ArgumentList "`"$PSScriptRoot\sahte_supabase.py`"", ($port + 1) -PassThru -WindowStyle Hidden
    Start-Sleep -Milliseconds 1200
    & "$t\test.exe" $t "http://127.0.0.1:$port/" "http://127.0.0.1:$($port + 1)"
    $sonuc = $LASTEXITCODE
} finally {
    foreach ($s in $sunucu, $sahte) { if ($s) { Stop-Process -Id $s.Id -Force } }
    Start-Sleep -Milliseconds 300
    Remove-Item $t -Recurse -Force -ErrorAction SilentlyContinue
}
exit $sonuc
