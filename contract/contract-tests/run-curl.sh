#!/usr/bin/env bash
#
# Fallback runner testów kontraktu (curl + jq) — bez instalacji Hurla.
# Pokrywa smoke + kluczową logikę Categories. Docelowo źródłem prawdy są pliki *.hurl.
#
# Użycie:
#   BASE=http://localhost:8080 ./contract/contract-tests/run-curl.sh   # Java
#   BASE=http://localhost:8081 ./contract/contract-tests/run-curl.sh   # .NET (później)
#
set -uo pipefail

BASE="${BASE:-http://localhost:8080}"
MARK="$(date +%s)-$$"
PASS=0
FAIL=0

green() { printf '\033[32m%s\033[0m\n' "$1"; }
red()   { printf '\033[31m%s\033[0m\n' "$1"; }

# check NAME EXPECTED ACTUAL
check() {
  if [ "$2" = "$3" ]; then
    PASS=$((PASS+1)); green "  ✓ $1"
  else
    FAIL=$((FAIL+1)); red "  ✗ $1 (oczekiwano: '$2', otrzymano: '$3')"
  fi
}

# http_code METHOD PATH [BODY]
code() {
  local m="$1" p="$2" b="${3:-}"
  if [ -n "$b" ]; then
    curl -s -o /tmp/ct-body.json -w '%{http_code}' -X "$m" "$BASE$p" \
      -H 'Content-Type: application/json' -d "$b"
  else
    curl -s -o /tmp/ct-body.json -w '%{http_code}' -X "$m" "$BASE$p"
  fi
}

echo "Runner testów kontraktu (curl+jq) → $BASE  [mark=$MARK]"
echo ""

# ── health ──
echo "health:"
c=$(code GET /api/health)
check "GET /api/health → 200" "200" "$c"
check "status == UP" "UP" "$(jq -r '.status' /tmp/ct-body.json 2>/dev/null)"

# ── categories: CRUD + 409 + 404 + walidacja ──
echo "categories:"
c=$(code POST /api/categories "{\"name\":\"ct-cat-$MARK\",\"description\":\"x\"}")
check "POST → 201" "201" "$c"
CAT_ID=$(jq -r '.id' /tmp/ct-body.json 2>/dev/null)
check "id isInteger" "true" "$([[ "$CAT_ID" =~ ^[0-9]+$ ]] && echo true || echo false)"
check "name camelCase echo" "ct-cat-$MARK" "$(jq -r '.name' /tmp/ct-body.json)"
check "createdAt exists" "true" "$(jq -e 'has("createdAt")' /tmp/ct-body.json >/dev/null 2>&1 && echo true || echo false)"

c=$(code GET "/api/categories/$CAT_ID")
check "GET by id → 200" "200" "$c"

c=$(code GET /api/categories)
present=$(jq -r --arg n "ct-cat-$MARK" '[.[]|select(.name==$n)]|length' /tmp/ct-body.json 2>/dev/null)
check "LIST zawiera mój rekord (1)" "1" "$present"

c=$(code PUT "/api/categories/$CAT_ID" "{\"name\":\"ct-cat-$MARK-upd\",\"description\":\"u\"}")
check "PUT → 200" "200" "$c"
check "nazwa zaktualizowana" "ct-cat-$MARK-upd" "$(jq -r '.name' /tmp/ct-body.json)"

c=$(code POST /api/categories "{\"name\":\"\",\"description\":\"x\"}")
check "POST pusta nazwa → 400" "400" "$c"
check "fieldErrors.name istnieje" "true" "$(jq -e '.fieldErrors.name' /tmp/ct-body.json >/dev/null 2>&1 && echo true || echo false)"

c=$(code GET /api/categories/999999999)
check "GET nieistniejący → 404" "404" "$c"

# 409: kategoria z produktem
c=$(code POST /api/products "{\"name\":\"ct-prod-$MARK\",\"price\":9.99,\"sku\":\"ct-sku-$MARK\",\"categoryId\":$CAT_ID}")
check "POST product → 201" "201" "$c"
PROD_ID=$(jq -r '.id' /tmp/ct-body.json 2>/dev/null)
check "product camelCase (sku)" "ct-sku-$MARK" "$(jq -r '.sku' /tmp/ct-body.json)"

c=$(code DELETE "/api/categories/$CAT_ID")
check "DELETE kategorii z produktem → 409" "409" "$c"

# cleanup
c=$(code DELETE "/api/products/$PROD_ID")
check "DELETE product → 204" "204" "$c"
c=$(code DELETE "/api/categories/$CAT_ID")
check "DELETE kategorii (pusta) → 204" "204" "$c"
c=$(code GET "/api/categories/$CAT_ID")
check "GET po usunięciu → 404" "404" "$c"

# ── plugins (descriptor: manifest, enable/disable, list-only-enabled) ──
echo "plugins:"
PID="ct-plugin-$MARK"
MANIFEST="{\"name\":\"CT Plugin\",\"version\":\"1.0.0\",\"url\":\"http://localhost:9999\",\"description\":\"ct\",\"extensionPoints\":[{\"type\":\"menu.main\",\"label\":\"CT\",\"path\":\"/\"}]}"

c=$(code PUT "/api/plugins/$PID/manifest" "$MANIFEST")
check "PUT manifest → 200" "200" "$c"
check "id echo" "$PID" "$(jq -r '.id' /tmp/ct-body.json)"
check "name z manifestu" "CT Plugin" "$(jq -r '.name' /tmp/ct-body.json)"
check "enabled domyślnie true" "true" "$(jq -r '.enabled' /tmp/ct-body.json)"
check "extensionPoints[0].type" "menu.main" "$(jq -r '.extensionPoints[0].type' /tmp/ct-body.json)"

c=$(code GET "/api/plugins/$PID")
check "GET by id → 200" "200" "$c"

c=$(code GET "/api/plugins")
check "LIST zawiera mój plugin" "1" "$(jq -r --arg id "$PID" '[.[]|select(.id==$id)]|length' /tmp/ct-body.json)"

# PATCH enabled=false → znika z listy (tylko enabled)
c=$(code PATCH "/api/plugins/$PID/enabled" '{"enabled":false}')
check "PATCH enabled=false → 200" "200" "$c"
check "enabled=false w odpowiedzi" "false" "$(jq -r '.enabled' /tmp/ct-body.json)"
c=$(code GET "/api/plugins")
check "LIST NIE zawiera wyłączonego" "0" "$(jq -r --arg id "$PID" '[.[]|select(.id==$id)]|length' /tmp/ct-body.json)"
# GET by id nadal działa (findById nie filtruje po enabled)
c=$(code GET "/api/plugins/$PID")
check "GET by id wyłączonego → 200" "200" "$c"

# walidacje manifestu → 400
c=$(code PUT "/api/plugins/zły%20id/manifest" "$MANIFEST")
check "zły pluginId → 400" "400" "$c"
c=$(code PUT "/api/plugins/ct-noname-$MARK/manifest" '{"url":"http://x"}')
check "brak name → 400" "400" "$c"
c=$(code PUT "/api/plugins/ct-badurl-$MARK/manifest" '{"name":"X","url":"ftp://x"}')
check "zły url → 400" "400" "$c"

# upsert: ponowny PUT aktualizuje
c=$(code PUT "/api/plugins/$PID/manifest" "$MANIFEST")
check "PUT ponownie (upsert) → 200" "200" "$c"

# ── plugin-data (namespacing JSONB per produkt) ──
echo "plugin-data:"
# $PID był wyłączony w teście PATCH powyżej — włącz z powrotem (potrzebny enabled).
code PATCH "/api/plugins/$PID/enabled" '{"enabled":true}' >/dev/null
# setup: druga wtyczka + kategoria + produkt
PID2="ct-plugin2-$MARK"
code PUT "/api/plugins/$PID2/manifest" "{\"name\":\"CT P2\",\"url\":\"http://localhost:9998\"}" >/dev/null
c=$(code POST /api/categories "{\"name\":\"pd-cat-$MARK\"}"); PDCAT=$(jq -r '.id' /tmp/ct-body.json)
c=$(code POST /api/products "{\"name\":\"pd-prod-$MARK\",\"price\":5,\"sku\":\"pd-sku-$MARK\",\"categoryId\":$PDCAT}")
PDPROD=$(jq -r '.id' /tmp/ct-body.json)

# getData gdy brak → pusty obiekt
c=$(code GET "/api/plugins/$PID/products/$PDPROD/data")
check "getData brak → 200" "200" "$c"
check "getData brak → pusty obiekt" "{}" "$(jq -c '.' /tmp/ct-body.json)"

# setData → 200, echo
c=$(code PUT "/api/plugins/$PID/products/$PDPROD/data" '{"length":10,"width":20}')
check "setData → 200" "200" "$c"
check "setData echo length" "10" "$(jq -r '.length' /tmp/ct-body.json)"

# getData → odczytuje zapisane
c=$(code GET "/api/plugins/$PID/products/$PDPROD/data")
check "getData length" "10" "$(jq -r '.length' /tmp/ct-body.json)"
check "getData width" "20" "$(jq -r '.width' /tmp/ct-body.json)"

# namespacing: druga wtyczka NIE widzi danych pierwszej
c=$(code GET "/api/plugins/$PID2/products/$PDPROD/data")
check "namespacing: P2 nie widzi danych P1" "{}" "$(jq -c '.' /tmp/ct-body.json)"

# disabled plugin → 404 (autoryzacja serwerowa)
code PATCH "/api/plugins/$PID2/enabled" '{"enabled":false}' >/dev/null
c=$(code GET "/api/plugins/$PID2/products/$PDPROD/data")
check "disabled plugin getData → 404" "404" "$c"
code PATCH "/api/plugins/$PID2/enabled" '{"enabled":true}' >/dev/null

# removeData → 204, potem getData pusty
c=$(code DELETE "/api/plugins/$PID/products/$PDPROD/data")
check "removeData → 204" "204" "$c"
c=$(code GET "/api/plugins/$PID/products/$PDPROD/data")
check "getData po remove → pusty" "{}" "$(jq -c '.' /tmp/ct-body.json)"

# cleanup plugin-data setup
code DELETE "/api/products/$PDPROD" >/dev/null
code DELETE "/api/categories/$PDCAT" >/dev/null
code DELETE "/api/plugins/$PID2" >/dev/null

# cleanup plugin
c=$(code DELETE "/api/plugins/$PID")
check "DELETE plugin → 204" "204" "$c"
c=$(code GET "/api/plugins/$PID")
check "GET po usunięciu → 404" "404" "$c"

rm -f /tmp/ct-body.json
echo ""
echo "─────────────────────────────"
echo "PASS: $PASS   FAIL: $FAIL"
[ "$FAIL" -eq 0 ] && { green "WSZYSTKIE TESTY PRZESZŁY"; exit 0; } || { red "SĄ BŁĘDY"; exit 1; }
