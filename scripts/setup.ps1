param([switch]$UsePublished)
$ErrorActionPreference = "Stop"
if (-not $UsePublished) {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw "Install the .NET 10 SDK." }
    if (-not ((dotnet --list-sdks) -match '^10\.')) { throw "Install the .NET 10 SDK." }
}
if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { throw "Install Docker and Docker Compose." }
docker compose version
if ($LASTEXITCODE -ne 0) { throw "Docker Compose is unavailable." }
docker info --format '{{.ServerVersion}}'
if ($LASTEXITCODE -ne 0) { throw "Start Docker." }
$root = Join-Path $PSScriptRoot ".."
$envFile = Join-Path $root ".env"
if (-not (Test-Path $envFile)) {
    Copy-Item (Join-Path $root ".env.example") $envFile
    Write-Output "Fill in the local .env file before starting Inventra."
}
