param([string]$Runtime = "win-x64")
$ErrorActionPreference = "Stop"
& (Join-Path $PSScriptRoot "Publish-Api.ps1")
if ($LASTEXITCODE -ne 0) { throw "API publish failed." }
& (Join-Path $PSScriptRoot "Publish-Desktop.ps1") -Runtime $Runtime
if ($LASTEXITCODE -ne 0) { throw "Desktop publish failed." }
