$ErrorActionPreference = "Stop"
$ProjectRoot = $PSScriptRoot
$EnvPath = Join-Path $ProjectRoot ".env"
$ComposePath = Join-Path $ProjectRoot "docker-compose.yml"

if (!(Test-Path $EnvPath)) { throw ".env not found. Run .\start-paylink.ps1 first." }

$map = @{}
foreach ($line in Get-Content $EnvPath) {
    if ($line -match '^\s*([^#=\s]+)\s*=(.*)$') { $map[$matches[1]] = $matches[2].Trim() }
}

$project = [string]$map["PAYLINK_PROJECT_NAME"]
$port = [string]$map["PAYLINK_API_PORT"]
Set-Location $ProjectRoot

$compose = @("compose","--project-name",$project,"--env-file",$EnvPath,"-f",$ComposePath)
$containers = & docker @compose ps -a 2>&1

$health = "NOT RESPONDING"
try {
    $response = Invoke-WebRequest "http://localhost:$port/health" -UseBasicParsing -TimeoutSec 5
    $health = "HTTP $($response.StatusCode)"
} catch {}

$result = @(
    "API HEALTH: $health"
    "WEBSITE: http://localhost:$port"
    "CONTAINERS:"
    ($containers | Out-String)
) -join "`r`n"

try { Set-Clipboard -Value $result } catch {}
Write-Host $result
