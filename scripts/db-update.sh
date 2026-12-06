#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

if [[ -f .env ]]; then
  while IFS= read -r line || [[ -n "$line" ]]; do
    [[ -z "$line" || "$line" =~ ^[[:space:]]*# ]] && continue
    [[ "$line" == *=* ]] || continue
    key="${line%%=*}"
    value="${line#*=}"
    export "$key=$value"
  done < .env
fi

: "${SQL_SA_PASSWORD:?Set SQL_SA_PASSWORD in .env or the environment}"
export ASPNETCORE_ENVIRONMENT=Development
export Database__ConnectionStringName=DefaultConnection
export ConnectionStrings__DefaultConnection="Server=localhost,1433;Database=CakeShop;User Id=sa;Password={${SQL_SA_PASSWORD}};Encrypt=True;TrustServerCertificate=True;"
export ConnectionStrings__HangfireConnection="$ConnectionStrings__DefaultConnection"

dotnet ef database update \
  --project src/CakeShop.Infrastructure/CakeShop.Infrastructure.csproj \
  --startup-project src/CakeShop.Api/CakeShop.Api.csproj \
  --context AppDbContext
