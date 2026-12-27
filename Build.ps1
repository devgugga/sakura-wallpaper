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

    if ($WindowTest -or $GpuTest) {
        $checks = @()
        if ($WindowTest) { $checks += '--check --cpu', '--check --eco --cpu' }
        if ($GpuTest) { $checks += '--check', '--check --eco' }
        foreach ($arguments in $checks) {
            $test = Start-Process -FilePath "$out\Sakura.exe" -ArgumentList $arguments -WindowStyle Hidden -PassThru
            if (-not $test.WaitForExit(15000)) { throw "Window test timed out ($arguments)." }
            if ($test.ExitCode) { throw "Window test failed ($arguments)." }
        }
    }
    $files = @('Sakura.exe','Sakura.Domain.dll','Sakura.Application.dll','Sakura.Rendering.dll','Sakura.bin')
    $paths = @($files | ForEach-Object { Join-Path $out $_ })
    $paths += @('package\Preview.cmd','package\Eco.cmd','package\Stop.cmd','package\Quickstart.txt','LICENSE')
    Compress-Archive -LiteralPath $paths -DestinationPath 'artifacts\Sakura-Windows-x64.zip' -Force
    Write-Output 'Ready: artifacts\Sakura-Windows-x64.zip'
}
finally {
    $env:TEMP, $env:TMP = $originalTemp, $originalTmp
    Pop-Location
}
