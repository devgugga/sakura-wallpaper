param(
    [ValidateSet('update', 'affected', 'explain', 'path', 'query')]
    [string]$Command = 'update',
    [string]$Symbol,
    [string]$Target
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$cli = Join-Path $root '..\.build\sakura-tools\graphify\Scripts\graphify.exe'
$prefix = @()
if (-not (Test-Path -LiteralPath $cli -PathType Leaf)) {
    $cli = (Get-Command graphify -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
    if (-not $cli) {
        $cli = (Get-Command uvx -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
        if (-not $cli) { throw 'Install uv or run pipx install graphifyy==0.9.51 first.' }
        $prefix = @('--from', 'graphifyy==0.9.51', 'graphify')
    }
}

# The update subcommand is the local code parser. Keep queries positional
# so they cannot change the graph path or enable optional integrations.
$commandArgs = switch ($Command) {
    'update' { 'update', '.' }
    'path'   { 'path', $Symbol, $Target }
    default  { $Command.ToLowerInvariant(), $Symbol }
}
foreach ($item in $commandArgs) {
    if ([string]::IsNullOrWhiteSpace($item) -or $item.StartsWith('-')) {
        throw 'Provide one symbol or quoted question, or two symbols for path.'
    }
}
if ($args.Count -or ($Command -eq 'update' -and $Symbol) -or ($Command -ne 'path' -and $Target)) {
    throw 'Unexpected arguments. Quote questions containing spaces.'
}

$previousOutput = $env:GRAPHIFY_OUT
$previousTips = $env:GRAPHIFY_NO_TIPS
Push-Location $root
try {
    $env:GRAPHIFY_OUT = 'graphify-out'
    $env:GRAPHIFY_NO_TIPS = '1'
    & $cli @prefix @commandArgs
    if ($LASTEXITCODE) { throw "Graphify $Command failed ($LASTEXITCODE)." }
}
finally {
    Pop-Location
    $env:GRAPHIFY_OUT = $previousOutput
    $env:GRAPHIFY_NO_TIPS = $previousTips
}
