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

# Token autoryzacji wstrzykiwany do każdego żądania (gdy ustawiony). Po zalogowaniu
# admina (sekcja auth) ustawiamy AUTH_TOKEN=admin — admin ma READ+EDIT+PLUGIN_MANAGEMENT,
# więc wszystkie piony przechodzą. Endpointy są chronione (module-3), bez tokenu → 401.
AUTH_TOKEN=""

# http_code METHOD PATH [BODY]
code() {
  local m="$1" p="$2" b="${3:-}"
  local auth=()
  [ -n "$AUTH_TOKEN" ] && auth=(-H "Authorization: Bearer $AUTH_TOKEN")
  if [ -n "$b" ]; then
    curl -s -o /tmp/ct-body.json -w '%{http_code}' -X "$m" "$BASE$p" \
      "${auth[@]}" -H 'Content-Type: application/json' -d "$b"
  else
    curl -s -o /tmp/ct-body.json -w '%{http_code}' -X "$m" "$BASE$p" "${auth[@]}"
  fi
}

# Jak code(), ale z konkretnym tokenem (do testów 403 — viewer/editor). 4. arg = token.
code_as() {
  local m="$1" p="$2" b="${3:-}" t="${4:-}"
  if [ -n "$b" ]; then
    curl -s -o /tmp/ct-body.json -w '%{http_code}' -X "$m" "$BASE$p" \
      -H "Authorization: Bearer $t" -H 'Content-Type: application/json' -d "$b"
  else
    curl -s -o /tmp/ct-body.json -w '%{http_code}' -X "$m" "$BASE$p" \
      -H "Authorization: Bearer $t"
  fi
}

# zaloguj i zwróć token (echo)
login_token() {
  curl -s -X POST "$BASE/api/auth/login" -H 'Content-Type: application/json' \
    -d "{\"username\":\"$1\",\"password\":\"$2\"}" | jq -r '.token'
}

echo "Runner testów kontraktu (curl+jq) → $BASE  [mark=$MARK]"
echo ""

# ── health ──
echo "health:"
c=$(code GET /api/health)
check "GET /api/health → 200" "200" "$c"
check "status == UP" "UP" "$(jq -r '.status' /tmp/ct-body.json 2>/dev/null)"

# ── auth: login (JWT) ── (module-3)
# Userzy seedowani (viewer/editor/admin) z hasłami *123 — te same po obu stronach
# (hashe BCrypt $2b z migracji 008). NIE self-seeding: konta z migracji to część kontraktu.
echo "auth:"
# poprawne dane → 200 + token (sub + permissions w payloadzie)
c=$(code POST /api/auth/login '{"username":"admin","password":"admin123"}')
check "login admin → 200" "200" "$c"
TOKEN=$(jq -r '.token' /tmp/ct-body.json 2>/dev/null)
check "token zwrócony (niepusty)" "true" "$([ -n "$TOKEN" ] && [ "$TOKEN" != "null" ] && echo true || echo false)"
# payload JWT: sub=admin, permissions to lista zawierająca uprawnienia admina
PAYLOAD=$(echo "$TOKEN" | cut -d. -f2 | tr '_-' '/+'); PAYLOAD="${PAYLOAD}$(printf '=%.0s' $(seq $(( (4 - ${#PAYLOAD} % 4) % 4 ))))"
PJSON=$(echo "$PAYLOAD" | base64 -d 2>/dev/null)
check "token.sub == admin" "admin" "$(echo "$PJSON" | jq -r '.sub')"
check "token.permissions to lista" "array" "$(echo "$PJSON" | jq -r '.permissions | type')"
check "admin ma PLUGIN_MANAGEMENT w tokenie" "1" "$(echo "$PJSON" | jq -r '[.permissions[]|select(.=="PLUGIN_MANAGEMENT")]|length')"
# viewer i editor też się logują (BCrypt seedu działa dla wszystkich kont)
check "login viewer → 200" "200" "$(code POST /api/auth/login '{"username":"viewer","password":"viewer123"}')"
check "login editor → 200" "200" "$(code POST /api/auth/login '{"username":"editor","password":"editor123"}')"
# viewer ma tylko READ z uprawnień domenowych (parytet permissionów z seedu).
# UWAGA: Java (Spring Security 7) wstrzykuje do claimu artefakt frameworka FACTOR_PASSWORD
# (każdy user, przy logowaniu hasłem). Nie jest to uprawnienie domenowe — front go nie czyta
# (sprawdza tylko READ/EDIT/PLUGIN_MANAGEMENT). Filtrujemy FACTOR_* → porównujemy realny kontrakt.
code POST /api/auth/login '{"username":"viewer","password":"viewer123"}' >/dev/null
VTOK=$(jq -r '.token' /tmp/ct-body.json); VP=$(echo "$VTOK"|cut -d. -f2|tr '_-' '/+'); VP="${VP}$(printf '=%.0s' $(seq $(( (4 - ${#VP} % 4) % 4 ))))"
check "viewer ma dokładnie [READ] (domenowe)" "READ" "$(echo "$VP"|base64 -d 2>/dev/null|jq -r '[.permissions[]|select(startswith("FACTOR_")|not)]|sort|join(",")')"
# złe hasło → 401 ErrorResponse
c=$(code POST /api/auth/login '{"username":"admin","password":"wrongpassword"}')
check "złe hasło → 401" "401" "$c"
check "401 message" "Invalid username or password" "$(jq -r '.message' /tmp/ct-body.json)"
check "401 status w body" "401" "$(jq -r '.status' /tmp/ct-body.json)"
# nieistniejący user → 401 (nie ujawnia istnienia konta)
c=$(code POST /api/auth/login '{"username":"nobody","password":"x"}')
check "nieistniejący user → 401" "401" "$c"
# brak pola → 400 + fieldErrors
c=$(code POST /api/auth/login '{"username":"admin"}')
check "brak password → 400" "400" "$c"
check "fieldErrors.password istnieje" "true" "$(jq -e '.fieldErrors.password' /tmp/ct-body.json >/dev/null 2>&1 && echo true || echo false)"

# ── authorization: ochrona endpointów (401 brak tokenu, 403 brak uprawnienia) ──
echo "authorization:"
# brak tokenu na chronionym endpoincie → 401 ErrorResponse (AUTH_TOKEN jeszcze pusty)
c=$(code GET /api/categories)
check "GET /api/categories bez tokenu → 401" "401" "$c"
check "401 message = Authentication required" "Authentication required" "$(jq -r '.message' /tmp/ct-body.json)"
# health i login publiczne (bez tokenu → działają)
check "GET /api/health publiczny → 200" "200" "$(code GET /api/health)"
# viewer (tylko READ): GET działa, ale mutacja → 403
VIEWER_TOK=$(login_token viewer viewer123)
check "viewer GET /api/categories → 200" "200" "$(code_as GET /api/categories '' "$VIEWER_TOK")"
check "viewer POST /api/categories → 403" "403" "$(code_as POST /api/categories '{"name":"x"}' "$VIEWER_TOK")"
check "403 message = Access denied" "Access denied" "$(jq -r '.message' /tmp/ct-body.json)"
# editor (READ+EDIT): mutacja OK, ale plugin-management → 403
EDITOR_TOK=$(login_token editor editor123)
check "editor PUT manifest (PLUGIN_MANAGEMENT) → 403" "403" "$(code_as PUT "/api/plugins/zzz/manifest" '{"name":"X","url":"http://x"}' "$EDITOR_TOK")"
# zły token → 401
check "zły token → 401" "401" "$(code_as GET /api/categories '' 'bad.token.here')"

# Od teraz wszystkie żądania jako admin (READ+EDIT+PLUGIN_MANAGEMENT) — piony przechodzą.
AUTH_TOKEN=$(login_token admin admin123)
check "admin token uzyskany" "true" "$([ -n "$AUTH_TOKEN" ] && [ "$AUTH_TOKEN" != "null" ] && echo true || echo false)"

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

# ── plugin-objects (CRUD + entity binding + filtry JSONB) ──
echo "plugin-objects:"
# setup: produkt do entity binding
c=$(code POST /api/categories "{\"name\":\"po-cat-$MARK\"}"); POCAT=$(jq -r '.id' /tmp/ct-body.json)
c=$(code POST /api/products "{\"name\":\"po-prod-$MARK\",\"price\":5,\"sku\":\"po-sku-$MARK\",\"categoryId\":$POCAT}")
POPROD=$(jq -r '.id' /tmp/ct-body.json)

# save (create) → 200
c=$(code PUT "/api/plugins/$PID/objects/warehouse/wh-1" '{"name":"Main","qty":100}')
check "save create → 200" "200" "$c"
check "save echo objectId" "wh-1" "$(jq -r '.objectId' /tmp/ct-body.json)"
check "save echo data.name" "Main" "$(jq -r '.data.name' /tmp/ct-body.json)"
check "save entityType null (brak bindingu)" "null" "$(jq -r '.entityType' /tmp/ct-body.json)"

# get → 200
c=$(code GET "/api/plugins/$PID/objects/warehouse/wh-1")
check "get → 200" "200" "$c"
check "get data.qty" "100" "$(jq -r '.data.qty' /tmp/ct-body.json)"

# upsert (replace) → 200
c=$(code PUT "/api/plugins/$PID/objects/warehouse/wh-1" '{"name":"Main2","qty":200}')
check "upsert → 200" "200" "$c"
check "upsert data.name zmienione" "Main2" "$(jq -r '.data.name' /tmp/ct-body.json)"

# list typu → zawiera wh-1
c=$(code GET "/api/plugins/$PID/objects/warehouse")
check "list typu zawiera wh-1" "1" "$(jq -r '[.[]|select(.objectId=="wh-1")]|length' /tmp/ct-body.json)"

# entity binding: save stock związany z PRODUCT
c=$(code PUT "/api/plugins/$PID/objects/stock/st-1?entityType=PRODUCT&entityId=$POPROD" '{"qty":7}')
check "save z entity binding → 200" "200" "$c"
check "entityType=PRODUCT" "PRODUCT" "$(jq -r '.entityType' /tmp/ct-body.json)"
check "entityId echo" "$POPROD" "$(jq -r '.entityId' /tmp/ct-body.json)"

# list typu z filtrem entity → tylko związane
c=$(code GET "/api/plugins/$PID/objects/stock?entityType=PRODUCT&entityId=$POPROD")
check "list stock dla produktu" "1" "$(jq -r 'length' /tmp/ct-body.json)"

# listByEntity (cross-type): wszystkie obiekty dla produktu
c=$(code GET "/api/plugins/$PID/objects?entityType=PRODUCT&entityId=$POPROD")
check "listByEntity cross-type" "1" "$(jq -r 'length' /tmp/ct-body.json)"

# filtr JSONB: qty>5 (st-1 ma 7)
c=$(code GET "/api/plugins/$PID/objects/stock?filter=qty:gt:5")
check "filtr qty>5 znajduje st-1" "1" "$(jq -r '[.[]|select(.objectId=="st-1")]|length' /tmp/ct-body.json)"
c=$(code GET "/api/plugins/$PID/objects/stock?filter=qty:gt:100")
check "filtr qty>100 pusty" "0" "$(jq -r 'length' /tmp/ct-body.json)"

# walidacja par entityType/entityId (tylko jedno) → 400
c=$(code GET "/api/plugins/$PID/objects/stock?entityType=PRODUCT")
check "tylko entityType → 400" "400" "$c"
# cross-type bez pary → 400
c=$(code GET "/api/plugins/$PID/objects?entityType=PRODUCT")
check "cross-type bez entityId → 400" "400" "$c"

# delete → 204, potem 404
c=$(code DELETE "/api/plugins/$PID/objects/warehouse/wh-1")
check "delete → 204" "204" "$c"
c=$(code GET "/api/plugins/$PID/objects/warehouse/wh-1")
check "get po delete → 404" "404" "$c"

# cleanup plugin-objects setup
code DELETE "/api/plugins/$PID/objects/stock/st-1" >/dev/null
code DELETE "/api/products/$POPROD" >/dev/null
code DELETE "/api/categories/$POCAT" >/dev/null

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
