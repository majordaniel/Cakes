$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

$envFile = Join-Path $repoRoot '.env'
if (Test-Path -LiteralPath $envFile) {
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
}

if ([string]::IsNullOrWhiteSpace($env:SQL_SA_PASSWORD)) {
    throw 'Set SQL_SA_PASSWORD in .env or the environment.'
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Database__ConnectionStringName = 'DefaultConnection'
# The development password is generated without connection-string delimiters.
# Avoid brace-quoting here: SQL Server's Docker health check and Compose both
# consume the raw .env value, so EF must send that same value as-is.
$env:ConnectionStrings__DefaultConnection = "Server=localhost,1433;Database=CakeShop;User Id=sa;Password=$($env:SQL_SA_PASSWORD);Encrypt=True;TrustServerCertificate=True;"
$env:ConnectionStrings__HangfireConnection = $env:ConnectionStrings__DefaultConnection

dotnet ef database update `
    --project src/CakeShop.Infrastructure/CakeShop.Infrastructure.csproj `
    --startup-project src/CakeShop.Api/CakeShop.Api.csproj `
    --context AppDbContext
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
