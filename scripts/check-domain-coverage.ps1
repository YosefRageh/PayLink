param(
    [Parameter(Mandatory = $true)]
    [string]$CoverageDirectory,
    [double]$Threshold = 70
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $CoverageDirectory)) {
    throw "Coverage directory does not exist: $CoverageDirectory"
}

$report = Get-ChildItem -LiteralPath $CoverageDirectory -Recurse -File -Filter 'coverage.cobertura.xml' |
    Sort-Object LastWriteTimeUtc -Descending |
    Select-Object -First 1

if (-not $report) {
    throw "No coverage.cobertura.xml file was found under $CoverageDirectory"
}

[xml]$coverage = Get-Content -LiteralPath $report.FullName -Raw
$domainPackage = $coverage.SelectSingleNode("/coverage/packages/package[@name='PayLink.Domain']")
if (-not $domainPackage) {
    throw "Coverage report does not contain the PayLink.Domain package: $($report.FullName)"
}

$lineRate = [double]::Parse($domainPackage.GetAttribute('line-rate'), [Globalization.CultureInfo]::InvariantCulture)
$percent = [math]::Round($lineRate * 100, 2)
Write-Host "Domain line coverage: $percent% (required: $Threshold%)"
Write-Host "Coverage report: $($report.FullName)"

if ($percent -lt $Threshold) {
    throw "PayLink.Domain line coverage ($percent%) is below the required threshold ($Threshold%)."
}

Write-Host 'Domain coverage threshold passed.'
