param([switch]$UnitOnly)
$ErrorActionPreference = "Stop"
Push-Location (Join-Path $PSScriptRoot "..")
try {
    if ($UnitOnly) {
        dotnet test tests/InventraAI.UnitTests -c Release
    } else {
        if (-not $env:INVENTRA_TEST_DB) { throw "Set INVENTRA_TEST_DB to a disposable PostgreSQL server with CREATEDB." }
        dotnet test InventraAI.sln -c Release
    }
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
}
finally { Pop-Location }
