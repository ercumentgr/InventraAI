param([Parameter(Mandatory)][string]$OutputPath)
$ErrorActionPreference = "Stop"
$OutputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if (Test-Path $OutputPath) { throw "Output file already exists." }
$temporary = "inventra-" + [Guid]::NewGuid().ToString("N") + ".dump"
$containerPath = "/tmp/$temporary"
$source = "postgres:$containerPath"
Push-Location (Join-Path $PSScriptRoot "..")
try {
    docker compose exec -T postgres pg_dump -U inventra -d inventra -Fc -f $containerPath
    if ($LASTEXITCODE -ne 0) { throw "pg_dump failed." }
    docker compose cp $source $OutputPath
    if ($LASTEXITCODE -ne 0) { throw "Copy failed." }
}
finally {
    docker compose exec -T postgres rm -f $containerPath
    Pop-Location
}
