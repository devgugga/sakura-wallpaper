[CmdletBinding()]
param([switch]$Stress, [switch]$Benchmark, [switch]$WindowTest, [switch]$GpuTest)

$ErrorActionPreference = 'Stop'
$originalTemp, $originalTmp = $env:TEMP, $env:TMP
Push-Location $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $msbuild = Join-Path $framework 'MSBuild.exe'
    $out = Join-Path $PSScriptRoot 'artifacts\Release'
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    # Keep legacy MSBuild's temporary files out of the user's global temp folder.
    $env:TEMP = $env:TMP = (Resolve-Path artifacts).Path

    & $msbuild Sakura.sln /nologo /v:minimal /p:Configuration=Release /p:Platform=x64 "/p:FrameworkPathOverride=$framework"
    if ($LASTEXITCODE) { throw 'Solution build failed.' }

    & "$out\Sakura.Landscape.exe"
    if ($LASTEXITCODE) { throw 'Could not generate the landscape.' }

    $options = @()
    if ($Stress) { $options += '--stress' }
    if ($GpuTest) { $options += '--gpu' }
    if ($Benchmark) { $options += '--benchmark' }
    & "$out\Sakura.Tests.exe" @options
    if ($LASTEXITCODE) { throw 'Simulation tests failed.' }

    # The native tray loads the small blossom icon from the Studio executable.
    & .\tools\Build-Studio.ps1 -OutDir $out
    if ($WindowTest -or $GpuTest) {
        $checks = @()
        if ($WindowTest) { $checks += '--check --cpu', '--check --eco --cpu', '--check-layouts --cpu', '--check-layouts --eco --cpu' }
        if ($GpuTest) { $checks += '--check', '--check --eco', '--check-layouts', '--check-layouts --eco' }
        foreach ($arguments in $checks) {
            $test = Start-Process -FilePath "$out\Sakura.exe" -ArgumentList $arguments -WindowStyle Hidden -PassThru
            if (-not $test.WaitForExit(15000)) { throw "Window test timed out ($arguments)." }
            if ($test.ExitCode) { throw "Window test failed ($arguments)." }
        }
    }
    $files = @('Sakura.exe','Sakura.Studio.exe','Sakura.Domain.dll','Sakura.Application.dll','Sakura.Rendering.dll','Sakura.bin')
    $paths = @($files | ForEach-Object { Join-Path $out $_ })
    $license = Join-Path $out 'LICENSE'
    Get-Content -LiteralPath 'LICENSE','data/Notices.txt' -Encoding UTF8 | Set-Content -LiteralPath $license -Encoding UTF8
    $paths += @('package\Preview.cmd','package\Eco.cmd','package\Stop.cmd','package\Quickstart.txt',$license)
    Compress-Archive -LiteralPath $paths -DestinationPath 'artifacts\Sakura-Windows-x64.zip' -Force
    & "$framework\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
        /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll `
        /win32manifest:src/Windows/Sakura.manifest /win32icon:artifacts/Sakura.ico /out:artifacts/Sakura-Setup.exe `
        /define:SETUP /resource:artifacts/Sakura-Windows-x64.zip,Sakura.zip tools\Setup\Bootstrap.cs src\Windows\ProductInfo.cs src\Application\Ui.cs src\Application\BlossomMark.cs src\Windows\Notice.cs
    if ($LASTEXITCODE) { throw 'Setup compilation failed.' }
    $studioInfo = (Get-Item "$out\Sakura.Studio.exe").VersionInfo
    $notes = Get-Content -Raw src/Application/WhatsNew.cs
    if ($notes -notmatch 'const string NotesVersion = "([^"]+)"' -or $Matches[1] -ne $studioInfo.ProductVersion) {
        throw 'Update the localized Studio release notes for this version.'
    }
    if ($studioInfo.FileDescription -ne 'Sakura Studio' -or $studioInfo.ProductName -ne 'Sakura') {
        throw 'Missing Windows app identity.'
    }
    if ($WindowTest) {
        $test = Start-Process -FilePath .\artifacts\Sakura-Setup.exe -ArgumentList '--check' -WindowStyle Hidden -PassThru
        if (-not $test.WaitForExit(25000) -or $test.ExitCode) { throw 'Isolated setup test failed.' }
    }
    Write-Output 'Ready: artifacts\Sakura-Windows-x64.zip and artifacts\Sakura-Setup.exe'
}
finally {
    $env:TEMP, $env:TMP = $originalTemp, $originalTmp
    Pop-Location
}
