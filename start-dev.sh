#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"

# --- Wybór backendu: --backend=java (domyślnie) | dotnet ---
BACKEND=java
for arg in "$@"; do
  case "$arg" in
    --backend=java)   BACKEND=java ;;
    --backend=dotnet) BACKEND=dotnet ;;
    *) echo "Nieznany argument: $arg (użyj --backend=java|dotnet)"; exit 1 ;;
  esac
done

if [ "$BACKEND" = "dotnet" ]; then
  export BACKEND_PORT=8081
else
  export BACKEND_PORT=8080
fi
# Origin hosta (backend), z którym gadają pluginy. Wywodzony z wybranego backendu,
# więc przełączenie java <-> dotnet automatycznie przekierowuje wszystkie pluginy.
HOST_ORIGIN="http://localhost:${BACKEND_PORT}"
# Pluginy Vite (warehouse, box-size): podstawiają %VITE_HOST_ORIGIN% w index.html (ładowanie /assets/*).
export VITE_HOST_ORIGIN="$HOST_ORIGIN"
# Plugin Next.js (ai-description): frontend ładuje SDK z NEXT_PUBLIC_HOST_ORIGIN,
# a jego backend (server-sdk) woła host API pod HOST_BASE_URL.
export NEXT_PUBLIC_HOST_ORIGIN="$HOST_ORIGIN"
export HOST_BASE_URL="$HOST_ORIGIN"
echo "Backend: $BACKEND (port $BACKEND_PORT)"

# --- Docker Compose ---
echo "Ensuring docker-compose services are up..."
if docker compose ps --status running 2>/dev/null | grep -q postgres; then
  echo "  Services already running."
else
  docker compose up -d --wait
  echo "  Postgres started."
fi

# --- Cleanup on exit ---
cleanup() {
  echo ""
  echo "Shutting down..."
  kill 0 2>/dev/null
  wait 2>/dev/null
}
trap cleanup EXIT INT TERM

# --- Backend ---
if [ "$BACKEND" = "dotnet" ]; then
  echo "Starting .NET host app (port 8081)..."
  (cd src/main/dotnet/Aj.Api && dotnet run --urls "http://localhost:8081") &
  # Frontend hosta w trybie dev (Vite) z proxy /api -> 8081
  echo "Starting host frontend (Vite dev, proxy -> :8081)..."
  (cd src/main/frontend && npm install && npm run dev) &
else
  echo "Starting Java host app (Spring Boot, port 8080)..."
  ./mvnw -q spring-boot:run &
fi

# --- Plugins ---
for dir in plugins/*/; do
  if [ -f "$dir/package.json" ]; then
    name=$(basename "$dir")
    echo "Starting plugin: $name"
    (cd "$dir" && npm install && npm run dev) &
  fi
done

echo ""
echo "All services starting. Press Ctrl+C to stop everything."
wait
