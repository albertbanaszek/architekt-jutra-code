#!/usr/bin/env bash
#
# Generuje contract/openapi.yaml z działającego backendu Java (springdoc).
# To "źródło prawdy" kontraktu API dla migracji na .NET (patrz
# .maister/docs/dotnet-backend-rewrite-plan.md, rozdz. 13).
#
# Użycie:
#   ./contract/generate-openapi.sh                 # backend na http://localhost:8080
#   BACKEND_URL=http://localhost:8081 ./contract/generate-openapi.sh
#
# Wymaga: uruchomionego backendu + curl. (Nie startuje aplikacji samodzielnie.)
#
set -euo pipefail

BACKEND_URL="${BACKEND_URL:-http://localhost:8080}"
SPEC_PATH="${SPEC_PATH:-/v3/api-docs.yaml}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OUT_FILE="${OUT_FILE:-$SCRIPT_DIR/openapi.yaml}"

URL="${BACKEND_URL}${SPEC_PATH}"

echo "Pobieranie kontraktu OpenAPI z: $URL"

# Pobierz do pliku tymczasowego, sprawdź kod HTTP i treść zanim nadpiszemy docelowy plik.
TMP_FILE="$(mktemp)"
trap 'rm -f "$TMP_FILE"' EXIT

HTTP_CODE="$(curl -fsS -o "$TMP_FILE" -w '%{http_code}' "$URL" || true)"

if [ "$HTTP_CODE" != "200" ]; then
  echo "BŁĄD: backend zwrócił HTTP $HTTP_CODE dla $URL" >&2
  echo "Czy backend działa? Spróbuj: ./mvnw spring-boot:run" >&2
  exit 1
fi

# Walidacja: to musi być spec OpenAPI (YAML), a NIE index.html przechwycony przez SPA-forward.
if head -c 200 "$TMP_FILE" | grep -qiE '<!doctype html|<html'; then
  echo "BŁĄD: otrzymano HTML zamiast OpenAPI YAML." >&2
  echo "Prawdopodobnie SpaForwardController przechwytuje $SPEC_PATH — sprawdź wykluczenia." >&2
  exit 1
fi

if ! head -c 200 "$TMP_FILE" | grep -qiE '^openapi:'; then
  echo "BŁĄD: treść nie zaczyna się od 'openapi:' — to nie jest poprawny spec." >&2
  echo "Pierwsze linie:" >&2
  head -5 "$TMP_FILE" >&2
  exit 1
fi

mv "$TMP_FILE" "$OUT_FILE"
trap - EXIT

echo "OK: zapisano kontrakt do $OUT_FILE"
echo "Wersja OpenAPI: $(head -1 "$OUT_FILE")"
echo "Liczba ścieżek (paths): $(grep -cE '^\s{2,}/api/' "$OUT_FILE" 2>/dev/null || echo '?')"
echo ""
echo "Commituj ten plik. Diff przy kolejnej generacji = lista zmian do przeniesienia do .NET."
