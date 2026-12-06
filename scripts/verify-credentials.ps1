param(
    [string]$ApiBaseUrl = $(if ($env:API_BASE_URL) { $env:API_BASE_URL } else { "http://127.0.0.1:5080" })
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$credentialsPath = Join-Path $root 'TESTCREDENTIALS.md'
$developmentSettingsPath = Join-Path $root 'src/CakeShop.Api/appsettings.Development.json'
$apiKey = $env:Tenancy__InternalApiKey
if ([string]::IsNullOrWhiteSpace($apiKey)) {
    $settings = Get-Content -LiteralPath $developmentSettingsPath -Raw | ConvertFrom-Json
    $apiKey = $settings.Tenancy.InternalApiKey
}
if ([string]::IsNullOrWhiteSpace($apiKey)) { throw 'Tenancy internal API key is missing.' }

$rows = foreach ($line in Get-Content -LiteralPath $credentialsPath) {
    if ($line -notmatch '^\s*\|') { continue }
    $cells = @($line.Trim().Trim('|').Split('|') | ForEach-Object { $_.Trim().Trim('`') })
    if ($cells.Count -lt 5 -or $cells[3] -notmatch '^[^@\s]+@[^@\s]+$') { continue }
    [pscustomobject]@{ Host = $cells[0]; Type = $cells[1]; Role = $cells[2]; Email = $cells[3]; Password = $cells[4] }
}
if (-not $rows -or $rows.Count -eq 0) { throw 'No credential rows found in TESTCREDENTIALS.md.' }

$baseCandidates = @($ApiBaseUrl.TrimEnd('/'))
if ($ApiBaseUrl -eq 'http://127.0.0.1:5080') { $baseCandidates += 'http://[::1]:5080' }
$successCount = 0
$rowIndex = 0
foreach ($row in $rows) {
    $path = if ($row.Type -eq 'customer') { '/api/v1/auth/customer/login' } else { '/api/v1/auth/staff/login' }
    $body = if ($row.Type -eq 'customer') {
        @{ identifier = $row.Email; password = $row.Password }
    } else {
        @{ email = $row.Email; password = $row.Password }
    }
    $authenticated = $false
    $lastError = ''
    $candidateIndex = $rowIndex % $baseCandidates.Count
    while (-not $authenticated) {
        $candidate = $baseCandidates[$candidateIndex % $baseCandidates.Count]
        $candidateIndex++
        try {
            $response = Invoke-RestMethod -Method Post -Uri "$candidate$path" -Headers @{
                'X-Tenant-Host' = $row.Host
                'X-Internal-Api-Key' = $apiKey
            } -ContentType 'application/json' -Body ($body | ConvertTo-Json -Compress) -TimeoutSec 20
            if ([string]::IsNullOrWhiteSpace($response.AccessToken)) { throw 'Login response did not contain an access token.' }
            $authenticated = $true
        } catch {
            $statusCode = 0
            $retryAfter = 0
            if ($_.Exception.Response) {
                try { $statusCode = [int]$_.Exception.Response.StatusCode } catch { }
                try { $retryAfter = [int]$_.Exception.Response.Headers['Retry-After'] } catch { }
            }
            if ($statusCode -eq 429 -or $statusCode -eq 503) {
                if ($retryAfter -le 0) { $retryAfter = 300 }
                Write-Host "Rate limit reached for $($row.Host); retrying in $retryAfter seconds."
                Start-Sleep -Seconds $retryAfter
                continue
            }
            if ($candidateIndex -lt $baseCandidates.Count -and $_.Exception.Message -match 'connect|refused|unable to connect|name resolution') {
                $lastError = $_.Exception.Message
                continue
            }
            $lastError = $_.Exception.Message
            throw "FAIL $($row.Host) $($row.Role) $($row.Email): $lastError"
        }
    }
    $successCount++
    $rowIndex++
    Write-Host "PASS $($row.Host) | $($row.Role) | $($row.Email)"
}

Write-Host "Verified $successCount of $($rows.Count) credential logins."
