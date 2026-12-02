param([switch]$Desktop)
$ErrorActionPreference = "Stop"
Push-Location (Join-Path $PSScriptRoot "..")
try {
    $usePublished = (Test-Path "publish/api/InventraAI.API.dll") -and
        (-not $Desktop -or (Test-Path "publish/desktop/win-x64/InventraAI.Desktop.exe"))
    & (Join-Path $PSScriptRoot "setup.ps1") -UsePublished:$usePublished
    if (-not (Test-Path "publish/api/InventraAI.API.dll")) { & (Join-Path $PSScriptRoot "Publish-Api.ps1") }
    docker compose up -d --build --wait
    if ($LASTEXITCODE -ne 0) { throw "Docker Compose failed." }
    if ($Desktop) {
        if (-not $IsWindows -and $env:OS -ne "Windows_NT") { throw "Desktop requires Windows." }
        if (Test-Path "publish/desktop/win-x64/InventraAI.Desktop.exe") {
            Start-Process "publish/desktop/win-x64/InventraAI.Desktop.exe"
        } else {
            dotnet run --project src/InventraAI.Desktop
            if ($LASTEXITCODE -ne 0) { throw "Desktop did not start." }
        }
    }
}
finally { Pop-Location }
