param([string]$Runtime = "win-x64")
$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "../src/InventraAI.Desktop"
$output = Join-Path $PSScriptRoot "../publish/desktop/$Runtime"
dotnet publish $project -c Release -r $Runtime --self-contained false -o $output
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
