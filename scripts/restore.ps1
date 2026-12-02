param(
    [Parameter(Mandatory)][string]$InputPath,
    [Parameter(Mandatory)][ValidatePattern('^inventra_restore_[a-z0-9_]{1,32}$')][string]$NewDatabase
)
$ErrorActionPreference = "Stop"
$source = (Resolve-Path $InputPath).Path
$containerPath = "/tmp/inventra-" + [Guid]::NewGuid().ToString("N") + ".dump"
Push-Location (Join-Path $PSScriptRoot "..")
try {
    docker compose cp $source "postgres:$containerPath"
    if ($LASTEXITCODE -ne 0) { throw "Could not copy backup." }
    docker compose exec -T postgres createdb -U inventra $NewDatabase
    if ($LASTEXITCODE -ne 0) { throw "Could not create restore database. Select an unused database name." }
    docker compose exec -T postgres pg_restore -U inventra -d $NewDatabase --single-transaction --exit-on-error $containerPath
    if ($LASTEXITCODE -ne 0) { throw "Restore failed. The newly-created database is empty." }
}
finally {
    docker compose exec -T postgres rm -f $containerPath
    Pop-Location
}
