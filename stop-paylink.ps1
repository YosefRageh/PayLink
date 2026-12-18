$ErrorActionPreference = "Continue"
$ProjectRoot = $PSScriptRoot
$EnvPath = Join-Path $ProjectRoot ".env"
$ComposePath = Join-Path $ProjectRoot "docker-compose.yml"

if (!(Test-Path $EnvPath)) {
    throw ".env was not found. Run start-paylink.ps1 at least once before stopping the stack."
}

$map = @{}
foreach ($line in Get-Content $EnvPath) {
    if ($line -match '^\s*([^#=\s]+)\s*=(.*)$') {
        $map[$matches[1]] = $matches[2].Trim()
    }
}

$project = [string]$map["PAYLINK_PROJECT_NAME"]
if ([string]::IsNullOrWhiteSpace($project)) { throw "PAYLINK_PROJECT_NAME is missing from .env." }

Set-Location $ProjectRoot
$output = & docker compose --project-name $project --env-file $EnvPath -f $ComposePath stop 2>&1
$code = $LASTEXITCODE

if ($code -ne 0) { throw ($output | Out-String) }

$summary = "PayLink containers stopped. SQL Server volume was preserved.`r`nTo start again, run .\start-paylink.ps1"
try { Set-Clipboard -Value $summary } catch {}
Write-Host $summary
