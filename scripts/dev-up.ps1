$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

$envFile = Join-Path $repoRoot '.env'
if (-not (Test-Path -LiteralPath $envFile)) {
    throw 'Create .env from .env.example before running the Development environment.'
}

foreach ($line in Get-Content -LiteralPath $envFile) {
    if ([string]::IsNullOrWhiteSpace($line) -or $line.TrimStart().StartsWith('#')) { continue }
    $separator = $line.IndexOf('=')
    if ($separator -lt 1) { continue }
    $name = $line.Substring(0, $separator).Trim()
    $value = $line.Substring($separator + 1).Trim()
    if (($value.StartsWith('"') -and $value.EndsWith('"')) -or ($value.StartsWith("'") -and $value.EndsWith("'"))) {
        $value = $value.Substring(1, $value.Length - 2)
    }
    [Environment]::SetEnvironmentVariable($name, $value, 'Process')
}

$apiPort = if ($env:API_PORT) { $env:API_PORT } else { '5080' }
$apiBaseUrl = "http://127.0.0.1:$apiPort"
$env:API_BASE_URL = $apiBaseUrl
$env:PLATFORM_HOST = 'localhost'

Write-Host 'Starting SQL Server, Mailpit and Azurite...'
docker compose up --detach db mailpit azurite
if ($LASTEXITCODE -ne 0) { throw 'Docker Compose could not start the local dependencies.' }

$dbContainer = (& docker compose ps --quiet db).Trim()
if ([string]::IsNullOrWhiteSpace($dbContainer)) { throw 'Docker Compose did not create the SQL Server container.' }
$dbReady = $false
for ($attempt = 0; $attempt -lt 120; $attempt++) {
    $dbHealth = (& docker inspect --format '{{.State.Health.Status}}' $dbContainer).Trim()
    if ($dbHealth -eq 'healthy') { $dbReady = $true; break }
    $dbState = (& docker inspect --format '{{.State.Status}}' $dbContainer).Trim()
    if ($dbState -eq 'exited' -or $dbState -eq 'dead') {
        docker compose logs --tail=80 db
        throw "SQL Server stopped during startup (state: $dbState)."
    }
    if ($attempt % 6 -eq 0) { Write-Host "Waiting for SQL Server health check ($dbHealth)..." }
    Start-Sleep -Seconds 5
}
if (-not $dbReady) {
    docker compose logs --tail=80 db
    throw 'SQL Server did not become healthy within 10 minutes.'
}

Write-Host 'Applying database migrations...'
& (Join-Path $PSScriptRoot 'db-update.ps1')
if ($LASTEXITCODE -ne 0) { throw 'Database migration failed.' }

Write-Host 'Starting the Development API (migrations and idempotent demo seed run at startup)...'
docker compose up --detach --build api
if ($LASTEXITCODE -ne 0) { throw 'Docker Compose could not start the API.' }

$healthUrl = "$apiBaseUrl/health"
$apiReady = $false
$apiRestarts = 0
$apiContainer = (& docker compose ps --quiet api).Trim()
for ($attempt = 0; $attempt -lt 600; $attempt++) {
    $status = & curl.exe --noproxy '*' --silent --max-time 5 -o NUL -w '%{http_code}' $healthUrl 2>$null
    if ($LASTEXITCODE -eq 0 -and $status -eq '200') { $apiReady = $true; break }
    $containerState = if ($apiContainer) { (& docker inspect --format '{{.State.Status}}' $apiContainer).Trim() } else { 'missing' }
    if (($containerState -eq 'exited' -or $containerState -eq 'dead') -and $apiRestarts -lt 1) {
        Write-Host 'The API exited during its first-run seed. Restarting once; the development seed is idempotent.'
        docker compose logs --tail=40 api
        docker compose up --detach api
        if ($LASTEXITCODE -ne 0) { throw 'Docker Compose could not restart the API after its first-run seed exited.' }
        $apiRestarts++
        $apiContainer = (& docker compose ps --quiet api).Trim()
    }
    Start-Sleep -Seconds 2
}
if (-not $apiReady) {
    docker compose logs --tail=80 api
    throw "API health did not become ready within 20 minutes at $healthUrl."
}

$webRoot = Join-Path $repoRoot 'web'
$webReady = $false
$webCheckFile = Join-Path $env:TEMP 'cakeshop-dev-up-xyz.html'
$webResolve = 'xyz.localhost:3000:127.0.0.1'
$webUrl = 'http://xyz.localhost:3000/'
$listener = Get-NetTCPConnection -LocalPort 3000 -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
$existingWebProcess = if ($listener) { Get-CimInstance Win32_Process -Filter "ProcessId=$($listener.OwningProcess)" } else { $null }
$existingIsDev = $existingWebProcess -and $existingWebProcess.CommandLine -match '(?i)(next.*\bdev\b|dev\.mjs)'
$webStatus = & curl.exe --noproxy '*' --silent --max-time 5 --resolve $webResolve -o $webCheckFile -w '%{http_code}' $webUrl 2>$null
$webContent = if (Test-Path -LiteralPath $webCheckFile) { Get-Content -LiteralPath $webCheckFile -Raw } else { '' }
if ($existingIsDev -and $LASTEXITCODE -eq 0 -and $webStatus -eq '200' -and $webContent.Contains('XYZ')) {
    $webReady = $true
    Write-Host 'Reusing the existing web server on port 3000.'
} else {
    if ($listener -and $existingWebProcess -and $existingWebProcess.CommandLine -match '(?i)(next|next-server|npm-cli\.js)') {
        Write-Host "Stopping stale Next.js server (PID $($listener.OwningProcess)) so the current Development app can start."
        Stop-Process -Id $listener.OwningProcess -Force
        for ($attempt = 0; $attempt -lt 20; $attempt++) {
            if (-not (Get-NetTCPConnection -LocalPort 3000 -State Listen -ErrorAction SilentlyContinue)) { break }
            Start-Sleep -Milliseconds 500
        }
    } elseif ($listener) {
        throw "Port 3000 is occupied by a non-Next process (PID $($listener.OwningProcess)); stop it before starting CakeShop."
    }
    $stdout = Join-Path $env:TEMP 'cakeshop-web.stdout.log'
    $stderr = Join-Path $env:TEMP 'cakeshop-web.stderr.log'
    Start-Process -FilePath $env:ComSpec -ArgumentList '/c', 'npm run dev' -WorkingDirectory $webRoot `
        -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr | Out-Null

    for ($attempt = 0; $attempt -lt 90; $attempt++) {
        $status = & curl.exe --noproxy '*' --silent --max-time 10 --resolve $webResolve -o $webCheckFile -w '%{http_code}' $webUrl 2>$null
        $content = if (Test-Path -LiteralPath $webCheckFile) { Get-Content -LiteralPath $webCheckFile -Raw } else { '' }
        if ($LASTEXITCODE -eq 0 -and $status -eq '200' -and $content.Contains('XYZ')) { $webReady = $true; break }
        Start-Sleep -Seconds 2
    }
}
if (-not $webReady) {
    if (Test-Path -LiteralPath $stderr) { Get-Content -LiteralPath $stderr -Tail 60 }
    throw 'Next.js did not become ready on http://localhost:3000.'
}

Write-Host ''
Write-Host 'CakeShop Development is ready:'
Write-Host '  Master console: http://localhost:3000/'
Write-Host '  XYZ storefront: http://xyz.localhost:3000/'
Write-Host '  ABC storefront: http://abc.localhost:3000/'
Write-Host "  API Swagger:    $apiBaseUrl/swagger"
Write-Host "  API health:     $healthUrl"
Write-Host '  Mailpit:        http://localhost:8025/'
