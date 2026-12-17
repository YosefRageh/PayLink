param(
    [string]$CoverageDirectory = "PayLink/TestResults",
    [double]$Threshold = 70
)

$ErrorActionPreference = "Stop"
$files = Get-ChildItem $CoverageDirectory -Recurse -Filter "coverage.cobertura.xml" -ErrorAction SilentlyContinue

if (!$files) {
    Write-Error "No Cobertura coverage report was found."
    exit 1
}

$reports = @()
foreach ($file in $files) {
    [xml]$xml = Get-Content $file.FullName
    if ($xml.coverage) {
        $reports += [PSCustomObject]@{
            Path = $file.FullName
            Rate = [double]$xml.coverage.GetAttribute("line-rate")
        }
    }
}

if (!$reports) {
    Write-Error "Coverage report does not contain a Cobertura coverage element."
    exit 1
}

$report = $reports | Sort-Object Rate -Descending | Select-Object -First 1
$percent = [math]::Round($report.Rate * 100, 2)
Write-Host "Domain line coverage: $percent% (required: $Threshold%)"
Write-Host "Report: $($report.Path)"

if ($percent -lt $Threshold) {
    Write-Error "Domain coverage is below the required threshold."
    exit 1
}

Write-Host "Domain coverage requirement passed."