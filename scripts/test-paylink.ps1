$ErrorActionPreference = "Continue"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
Set-Location $ProjectRoot

if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET 10 SDK is required to run tests locally. The Docker app can run without the SDK; GitHub Actions also runs the test suite."
}

$log = Join-Path $env:TEMP "paylink-tests.log"
& dotnet test .\PayLink\PayLink.slnx -c Release --collect:"XPlat Code Coverage" --settings .\PayLink\coverlet.runsettings --results-directory .\PayLink\TestResults --logger "console;verbosity=minimal" *> $log
$code = $LASTEXITCODE

$coverageCode = 0
$coverageOutput = @()
if ($code -eq 0) {
    try {
        $coverageOutput = & (Join-Path $ProjectRoot "scripts\\check-domain-coverage.ps1") `
            -CoverageDirectory (Join-Path $ProjectRoot "PayLink\\TestResults") -Threshold 70 2>&1
        $coverageCode = 0
    }
    catch {
        $coverageCode = 1
        $coverageOutput = @($_.Exception.Message)
    }
}

$summary = @(
    "TEST EXIT CODE: $code"
    (Get-Content $log | Select-String 'Passed!|Failed!|error ' | ForEach-Object { $_.Line })
    "DOMAIN COVERAGE CHECK EXIT: $coverageCode"
    ($coverageOutput | Out-String)
) -join "`r`n"

try { Set-Clipboard -Value $summary } catch {}
Write-Host $summary
Write-Host "`nTest summary copied to Clipboard when available."

if ($code -ne 0) { exit $code }
if ($coverageCode -ne 0) { exit $coverageCode }
