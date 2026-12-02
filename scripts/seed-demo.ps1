$ErrorActionPreference = "Stop"
$prior = $env:INVENTRA_DEMO_SEED
try {
    $env:INVENTRA_DEMO_SEED = "true"
    & (Join-Path $PSScriptRoot "start.ps1")
}
finally { $env:INVENTRA_DEMO_SEED = $prior }
