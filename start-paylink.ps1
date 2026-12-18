[CmdletBinding()]
param(
    [switch]$NoBrowser
)

$ErrorActionPreference = "Continue"
$ProjectRoot = $PSScriptRoot
$EnvPath = Join-Path $ProjectRoot ".env"
$ComposePath = Join-Path $ProjectRoot "docker-compose.yml"
$Summary = New-Object System.Collections.Generic.List[string]

function New-RandomHex {
    param([int]$ByteCount = 32)
    $bytes = New-Object byte[] $ByteCount
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    return ([BitConverter]::ToString($bytes)).Replace("-", "").ToLowerInvariant()
}

function Test-PortAvailable {
    param([int]$Port)
    $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $Port)
    try {
        $listener.Start()
        return $true
    }
    catch {
        return $false
    }
    finally {
        try { $listener.Stop() } catch {}
    }
}

function Find-FreePort {
    param([int]$StartPort)
    for ($port = $StartPort; $port -lt ($StartPort + 50); $port++) {
        if (Test-PortAvailable -Port $port) { return $port }
    }
    throw "No free local port found starting at $StartPort."
}

function Read-EnvFile {
    param([string]$Path)
    $map = @{}
    if (Test-Path -LiteralPath $Path) {
        foreach ($line in Get-Content -LiteralPath $Path) {
            if ($line -match '^\s*([^#=\s]+)\s*=(.*)$') {
                $map[$matches[1]] = $matches[2].Trim()
            }
        }
    }
    return $map
}

function Is-Placeholder {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value)) { return $true }
    return $Value -match '(?i)^(REPLACE_|CHANGE_ME|YOUR_|REPLACEWITH|replace-with|your-|example|placeholder)'
}

function Ensure-Secret {
    param(
        [hashtable]$Map,
        [string]$Name,
        [string]$GeneratedValue,
        [int]$MinimumLength = 24
    )

    $value = [string]$Map[$Name]
    if ((Is-Placeholder $value) -or $value.Length -lt $MinimumLength -or $value -match '[\s$;"#]') {
        $Map[$Name] = $GeneratedValue
        $Summary.Add("$Name: generated locally")
    }
}

try {
    Set-Location $ProjectRoot

    if (!(Test-Path -LiteralPath $ComposePath)) {
        throw "docker-compose.yml is missing from the project root."
    }

    if (!(Get-Command docker -ErrorAction SilentlyContinue)) {
        throw "Docker CLI was not found. Install Docker Desktop first."
    }

    $dockerInfo = & docker info 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Docker Engine is not running. Open Docker Desktop, wait until it says Engine running, then rerun this script."
    }

    $envMap = Read-EnvFile -Path $EnvPath

    $hostTag = ($env:COMPUTERNAME -replace '[^a-zA-Z0-9-]', '').ToLowerInvariant()
    if ([string]::IsNullOrWhiteSpace($hostTag)) { $hostTag = "local" }
    $suffix = (New-RandomHex -ByteCount 4).Substring(0, 8)

    if ([string]::IsNullOrWhiteSpace([string]$envMap["PAYLINK_PROJECT_NAME"]) -or
        [string]$envMap["PAYLINK_PROJECT_NAME"] -eq "paylink-example" -or
        [string]$envMap["PAYLINK_PROJECT_NAME"] -notmatch '^[a-z0-9][a-z0-9_-]*$') {
        $envMap["PAYLINK_PROJECT_NAME"] = "paylink-$hostTag-$suffix"
        $Summary.Add("Project name: generated")
    }

    if ([string]::IsNullOrWhiteSpace([string]$envMap["PAYLINK_SQL_VOLUME_NAME"]) -or
        [string]$envMap["PAYLINK_SQL_VOLUME_NAME"] -eq "paylink-example-data" -or
        [string]$envMap["PAYLINK_SQL_VOLUME_NAME"] -notmatch '^[a-zA-Z0-9][a-zA-Z0-9_.-]*$') {
        $envMap["PAYLINK_SQL_VOLUME_NAME"] = "paylink-data-$hostTag-$suffix"
        $Summary.Add("SQL volume name: generated")
    }

    $password = [string]$envMap["PAYLINK_DB_PASSWORD"]
    $passwordWasRegenerated = $false
    if ((Is-Placeholder $password) -or $password.Length -lt 18 -or $password -match '[\s$;"#]') {
        $envMap["PAYLINK_DB_PASSWORD"] = "P!a9-" + (New-RandomHex -ByteCount 32)
        $passwordWasRegenerated = $true
        $Summary.Add("SQL password: generated locally")
    }

    if ($passwordWasRegenerated) {
        # A SQL Server SA password is persisted in the master database volume.
        # Use a fresh volume when replacing a missing/placeholder password so
        # an existing volume is never reused with an unrelated new password.
        $envMap["PAYLINK_SQL_VOLUME_NAME"] = "paylink-data-$hostTag-" + (New-RandomHex -ByteCount 4).Substring(0, 8)
        $Summary.Add("SQL volume: new isolated volume selected to preserve any previous volume")
    }

    Ensure-Secret -Map $envMap -Name "PAYLINK_ADMIN_API_KEY" -GeneratedValue ("admin-" + (New-RandomHex -ByteCount 32))
    Ensure-Secret -Map $envMap -Name "PAYLINK_TOPUPNET_CALLBACK_SECRET" -GeneratedValue ("topupnet-" + (New-RandomHex -ByteCount 32))
    Ensure-Secret -Map $envMap -Name "PAYLINK_ELECTROCO_SIGNING_SECRET" -GeneratedValue ("electroco-" + (New-RandomHex -ByteCount 32))

    if ([string]::IsNullOrWhiteSpace([string]$envMap["PAYLINK_DATABASE_NAME"]) -or
        [string]$envMap["PAYLINK_DATABASE_NAME"] -notmatch '^[A-Za-z0-9_]+$') {
        $envMap["PAYLINK_DATABASE_NAME"] = "PayLink"
    }
    if ([string]::IsNullOrWhiteSpace([string]$envMap["PAYLINK_AQUACO_MOCK_BILL_AMOUNT"])) {
        $envMap["PAYLINK_AQUACO_MOCK_BILL_AMOUNT"] = "1000.00"
    }

    if ([string]::IsNullOrWhiteSpace([string]$envMap["PAYLINK_API_PORT"])) {
        $envMap["PAYLINK_API_PORT"] = [string](Find-FreePort -StartPort 18080)
    }
    if ([string]::IsNullOrWhiteSpace([string]$envMap["PAYLINK_SQL_PORT"])) {
        $sqlStart = 11433
        if ([int]$envMap["PAYLINK_API_PORT"] -eq $sqlStart) { $sqlStart++ }
        $envMap["PAYLINK_SQL_PORT"] = [string](Find-FreePort -StartPort $sqlStart)
    }

    foreach ($portName in @("PAYLINK_API_PORT", "PAYLINK_SQL_PORT")) {
        $portNumber = 0
        if (![int]::TryParse([string]$envMap[$portName], [ref]$portNumber) -or
            $portNumber -lt 1024 -or $portNumber -gt 65535) {
            throw "$portName must be a valid TCP port between 1024 and 65535."
        }
    }

    if ([string]$envMap["PAYLINK_API_PORT"] -eq [string]$envMap["PAYLINK_SQL_PORT"]) {
        throw "API and SQL Server ports cannot be the same."
    }

    $orderedKeys = @(
        "PAYLINK_PROJECT_NAME",
        "PAYLINK_API_PORT",
        "PAYLINK_SQL_PORT",
        "PAYLINK_SQL_VOLUME_NAME",
        "PAYLINK_DATABASE_NAME",
        "PAYLINK_DB_PASSWORD",
        "PAYLINK_ADMIN_API_KEY",
        "PAYLINK_TOPUPNET_CALLBACK_SECRET",
        "PAYLINK_ELECTROCO_SIGNING_SECRET",
        "PAYLINK_AQUACO_MOCK_BILL_AMOUNT"
    )

    $envLines = foreach ($key in $orderedKeys) { "$key=$($envMap[$key])" }
    [System.IO.File]::WriteAllLines(
        $EnvPath,
        [string[]]$envLines,
        (New-Object System.Text.UTF8Encoding($false))
    )

    $ProjectName = [string]$envMap["PAYLINK_PROJECT_NAME"]
    $ComposeArgs = @(
        "compose",
        "--project-name", $ProjectName,
        "--env-file", $EnvPath,
        "-f", $ComposePath
    )

    # If this Compose project has not been created yet, avoid colliding with
    # unrelated local applications or an older PayLink demo stack.
    $existingContainers = @(& docker @ComposeArgs ps -q 2>&1 | Where-Object { "$_".Trim() -ne "" })
    if ($LASTEXITCODE -eq 0 -and $existingContainers.Count -eq 0) {
        $apiPortValue = [int]$envMap["PAYLINK_API_PORT"]
        $sqlPortValue = [int]$envMap["PAYLINK_SQL_PORT"]

        if (!(Test-PortAvailable -Port $apiPortValue)) {
            $envMap["PAYLINK_API_PORT"] = [string](Find-FreePort -StartPort 18080)
            $Summary.Add("API port was busy; selected a free port")
        }

        if (!(Test-PortAvailable -Port $sqlPortValue)) {
            $sqlStart = 11433
            if ([int]$envMap["PAYLINK_API_PORT"] -eq $sqlStart) { $sqlStart++ }
            $envMap["PAYLINK_SQL_PORT"] = [string](Find-FreePort -StartPort $sqlStart)
            $Summary.Add("SQL port was busy; selected a free port")
        }

        if ([string]$envMap["PAYLINK_API_PORT"] -eq [string]$envMap["PAYLINK_SQL_PORT"]) {
            $envMap["PAYLINK_SQL_PORT"] = [string](Find-FreePort -StartPort 11433)
        }

        $envLines = foreach ($key in $orderedKeys) { "$key=$($envMap[$key])" }
        [System.IO.File]::WriteAllLines(
            $EnvPath,
            [string[]]$envLines,
            (New-Object System.Text.UTF8Encoding($false))
        )
    }

    $ApiPort = [string]$envMap["PAYLINK_API_PORT"]
    $configOutput = & docker @ComposeArgs config --quiet 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Docker Compose configuration validation failed: $($configOutput | Out-String)"
    }
    $Summary.Add("Compose configuration: valid")

    $upOutput = & docker @ComposeArgs up --build --detach 2>&1
    if ($LASTEXITCODE -ne 0) {
        $Summary.Add(($upOutput | Out-String))
        throw "Docker Compose could not build/start the stack."
    }
    $Summary.Add("Docker services: started")

    $baseUrl = "http://localhost:$ApiPort"
    $health = $false

    for ($attempt = 1; $attempt -le 90; $attempt++) {
        try {
            $response = Invoke-WebRequest -Uri "$baseUrl/health" -UseBasicParsing -TimeoutSec 3
            if ($response.StatusCode -eq 200) {
                $health = $true
                break
            }
        }
        catch {}
        Start-Sleep -Seconds 2
    }

    if (!$health) {
        $Summary.Add("API health: NOT READY")
        $logOutput = & docker @ComposeArgs logs --tail 50 api 2>&1
        $Summary.Add("Recent API logs:")
        $Summary.Add(($logOutput | Out-String))
        throw "The API did not become healthy. The SQL volume was preserved."
    }

    $Summary.Add("API health: HTTP 200")
    $Summary.Add("Website: $baseUrl")
    $Summary.Add("OpenAPI: $baseUrl/openapi/v1.json")
    $Summary.Add("SQL Server host port: $($envMap['PAYLINK_SQL_PORT'])")
    $Summary.Add("Admin key is stored locally in .env; it was not printed.")

    if (!$NoBrowser) {
        Start-Process $baseUrl
    }

    $Summary.Add("SQL data volume: $($envMap['PAYLINK_SQL_VOLUME_NAME'])")
    $Summary.Add("To stop safely, run .\stop-paylink.ps1 (the volume is retained).")
}
catch {
    $Summary.Add("STARTUP RESULT: FAILED")
    $Summary.Add($_.Exception.Message)
}

$Text = $Summary -join "`r`n"
try { Set-Clipboard -Value $Text } catch {}
Write-Host $Text
Write-Host "`nSummary copied to Clipboard when available."
