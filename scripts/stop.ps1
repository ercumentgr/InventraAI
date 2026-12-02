$ErrorActionPreference = "Stop"
Push-Location (Join-Path $PSScriptRoot "..")
try {
    docker compose stop
    if ($LASTEXITCODE -ne 0) { throw "Docker Compose failed." }
}
finally { Pop-Location }
