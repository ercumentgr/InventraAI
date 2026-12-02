$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "../src/InventraAI.API"
$output = Join-Path $PSScriptRoot "../publish/api"
dotnet publish $project -c Release -o $output /p:UseAppHost=false /p:InventraRuntimePublish=true
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
