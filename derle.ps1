# EndmgsLauncher.exe'yi derler. Windows'un kendi derleyicisini kullanir, kurulum gerekmez.
$ErrorActionPreference = 'Stop'
$kok = $PSScriptRoot
$fx  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
New-Item -ItemType Directory -Force "$kok\cikti" | Out-Null
$ref = @("$fx\WPF\PresentationFramework.dll", "$fx\WPF\PresentationCore.dll", "$fx\WPF\WindowsBase.dll",
         'System.Xaml.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'System.Security.dll', 'System.Web.Extensions.dll',
         'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll',
         'System.Core.dll', 'Microsoft.CSharp.dll') | ForEach-Object { "/r:$_" }
& "$fx\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 /utf8output `
    "/out:$kok\cikti\EndmgsLauncher.exe" "/win32icon:$kok\src\ikon.ico" "/win32manifest:$kok\src\app.manifest" `
    "/res:$kok\src\Ana.xaml,Ana.xaml" "/res:$kok\src\ikon.ico,ikon.ico" $ref `
    "$kok\src\Cekirdek.cs" "$kok\src\Logo.cs" "$kok\src\Tema.cs" "$kok\src\Sosyal.cs" "$kok\src\Pencere.cs" "$kok\src\Arkadaslar.cs" "$kok\src\Program.cs"
if ($LASTEXITCODE -ne 0) { throw 'Derleme başarısız.' }
Get-Item "$kok\cikti\EndmgsLauncher.exe" | Select-Object Name, Length
