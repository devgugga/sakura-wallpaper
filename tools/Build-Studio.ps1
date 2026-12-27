param([string]$OutDir, [switch]$Proof)
$ErrorActionPreference='Stop'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('System.Device.dll','System.dll','System.Core.dll','System.Windows.Forms.dll','System.Drawing.dll','System.Net.Http.dll','System.Runtime.Serialization.dll','System.Xml.dll','System.Xaml.dll',
    "$fw\WPF\PresentationCore.dll","$fw\WPF\PresentationFramework.dll","$fw\WPF\WindowsBase.dll",
    "$OutDir\Sakura.Domain.dll","$OutDir\Sakura.Application.dll","$OutDir\Sakura.Rendering.dll")
$flags = @($refs | ForEach-Object { "/reference:$_" })
$src = @(Get-ChildItem src/Studio/*.cs | ForEach-Object { $_.FullName })
$src += (Resolve-Path src/Windows/Notice.cs).Path
$assets = Split-Path $OutDir -Parent
& "$fw\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 "/out:$OutDir\Sakura.Icon.exe" @flags tools\Setup\Icon.cs src\Studio\Artwork.cs
if ($LASTEXITCODE) { throw 'Icon compiler failed.' }
& "$OutDir\Sakura.Icon.exe" $assets
if ($LASTEXITCODE) { throw 'Icon generation failed.' }
$src += (Resolve-Path src/Windows/ProductInfo.cs).Path
$flags += '/define:STUDIO',"/win32icon:$assets\Sakura.ico", "/resource:$PSScriptRoot\..\data\Cities.gz,Sakura.Cities.gz"
$name = 'Sakura.Studio'
if ($Proof) {
    $name = 'Sakura.Proof'
    $flags += '/define:PROOF','/target:exe'
} else {
    $src = @($src | Where-Object { (Split-Path $_ -Leaf) -ne 'Proof.cs' })
    $flags += '/target:winexe'
}
& "$fw\csc.exe" /nologo /platform:x64 /optimize+ /codepage:65001 /win32manifest:src/Windows/Sakura.manifest "/out:$OutDir\$name.exe" @flags @src
if ($LASTEXITCODE) { throw 'Studio compilation failed.' }
