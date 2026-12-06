#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

if [[ ! -f .env ]]; then
  echo "Create .env from .env.example before running the Development environment." >&2
  exit 1
fi

set -a
# shellcheck disable=SC1091
. ./.env
set +a

api_port="${API_PORT:-5080}"
export API_BASE_URL="http://127.0.0.1:${api_port}"
export PLATFORM_HOST="localhost"

echo "Starting SQL Server, Mailpit and Azurite..."
docker compose up --detach db mailpit azurite

db_container="$(docker compose ps --quiet db)"
if [[ -z "$db_container" ]]; then
  echo "Docker Compose did not create the SQL Server container." >&2
  exit 1
fi
db_ready=false
for attempt in $(seq 1 120); do
  db_health="$(docker inspect --format '{{.State.Health.Status}}' "$db_container")"
  if [[ "$db_health" == healthy ]]; then
    db_ready=true
    break
  fi
  db_state="$(docker inspect --format '{{.State.Status}}' "$db_container")"
  if [[ "$db_state" == exited || "$db_state" == dead ]]; then
    docker compose logs --tail=80 db
    echo "SQL Server stopped during startup (state: ${db_state})." >&2
    exit 1
  fi
  if (( attempt % 6 == 1 )); then
    echo "Waiting for SQL Server health check (${db_health})..."
  fi
  sleep 5
done
if [[ "$db_ready" != true ]]; then
  docker compose logs --tail=80 db
  echo "SQL Server did not become healthy within 10 minutes." >&2
  exit 1
fi

echo "Applying database migrations..."
./scripts/db-update.sh

echo "Starting the Development API (migrations and idempotent demo seed run at startup)..."
docker compose up --detach --build api

health_url="${API_BASE_URL}/health"
ready=false
api_container="$(docker compose ps --quiet api)"
api_restarts=0
for _ in $(seq 1 600); do
  if curl --noproxy '*' --fail --silent --show-error --max-time 5 "$health_url" >/dev/null; then
    ready=true
    break
  fi
  container_state="$(docker inspect --format '{{.State.Status}}' "$api_container" 2>/dev/null || echo missing)"
  if [[ ("$container_state" == exited || "$container_state" == dead) && "$api_restarts" -lt 1 ]]; then
    echo "The API exited during its first-run seed. Restarting once; the development seed is idempotent."
    docker compose logs --tail=40 api
    docker compose up --detach api
    api_container="$(docker compose ps --quiet api)"
    api_restarts=$((api_restarts + 1))
  fi
  sleep 2
done
if [[ "$ready" != true ]]; then
  docker compose logs --tail=80 api
  echo "API health did not become ready within 20 minutes at ${health_url}." >&2
  exit 1
fi

echo
echo "CakeShop Development is ready:"
echo "  Master console: http://localhost:3000/"
echo "  XYZ storefront: http://xyz.localhost:3000/"
echo "  ABC storefront: http://abc.localhost:3000/"
echo "  API Swagger:    ${API_BASE_URL}/swagger"
echo "  API health:     ${health_url}"
echo "  Mailpit:        http://localhost:8025/"
echo
echo "Starting Next.js; press Ctrl+C to stop the web server."
npm --prefix web run dev
