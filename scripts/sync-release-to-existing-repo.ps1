[CmdletBinding()]
param(
    [string]$TargetRepo = (Join-Path $env:USERPROFILE "OneDrive\Desktop\Assin_SDA")
)

$ErrorActionPreference = "Stop"
$SourceRoot = Split-Path -Parent $PSScriptRoot

if (!(Test-Path (Join-Path $SourceRoot "PayLink\PayLink.slnx"))) {
    throw "Release source root is invalid: $SourceRoot"
}
if (!(Test-Path -LiteralPath $TargetRepo)) {
    throw "Target Git repository was not found: $TargetRepo"
}

$repoRoot = (& git -C $TargetRepo rev-parse --show-toplevel 2>$null)
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($repoRoot)) {
    throw "TargetRepo is not an existing Git repository. It must contain .git metadata."
}
$repoRoot = $repoRoot.Trim()

$dirty = @(& git -C $repoRoot status --porcelain 2>&1)
if ($LASTEXITCODE -ne 0) { throw "Could not read Git status." }
if ($dirty.Count -gt 0) {
    $dirtyText = $dirty -join "`r`n"
    throw "Target Git repository has uncommitted changes. Commit or stash them first; no files were copied.`r`n$dirtyText"
}

$copied = 0
$skipped = 0
$excludeDirs = @(".git", ".vs", ".vscode", "bin", "obj", "node_modules", "TestResults", "coverage", "artifacts")
$files = Get-ChildItem -LiteralPath $SourceRoot -Recurse -File -Force

foreach ($file in $files) {
    $relative = $file.FullName.Substring($SourceRoot.Length).TrimStart('\')
    $parts = $relative -split '[\\/]'

    if ($parts | Where-Object { $excludeDirs -contains $_ }) {
        $skipped++
        continue
    }

    if (($file.Name -eq ".env") -or
        ($file.Name -like ".env.*" -and $file.Name -ne ".env.example") -or
        ($file.Name -match '\.(bak|backup|log|tmp|user|suo)$')) {
        $skipped++
        continue
    }

    $destination = Join-Path $repoRoot $relative
    $parent = Split-Path -Parent $destination
    if (!(Test-Path $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }

    Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
    $copied++
}

$gitStatus = @(& git -C $repoRoot status --short 2>&1)
$branch = (& git -C $repoRoot branch --show-current 2>$null).Trim()

$result = @(
    "RELEASE FILES COPIED: $copied"
    "FILES SKIPPED: $skipped"
    "TARGET REPOSITORY: $repoRoot"
    "CURRENT BRANCH: $branch"
    "GIT STATUS:"
    ($gitStatus -join "`r`n")
    "No commit or push was performed. Review the changes, create a feature branch if needed, then commit and push."
) -join "`r`n"

try { Set-Clipboard -Value $result } catch {}
Write-Host $result
