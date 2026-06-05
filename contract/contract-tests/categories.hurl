# Pion kontraktu: Categories — WZORZEC dla pozostałych zasobów.
# Uruchom: hurl --test --variable base=http://localhost:8080 categories.hurl
#
# Zasady: self-seeding, ID czytane z odpowiedzi (nie hardkodowane),
# unikalny marker {{mark}} przekazywany przy uruchomieniu lub generowany.
# Jeśli nie podasz --variable mark=..., użyj run-curl.sh albo dodaj --variable mark=$(date +%s).

# ─────────────────────────────────────────────────────────────
# CREATE — POST zwraca 201 + CategoryResponse (camelCase, nadane id)
# ─────────────────────────────────────────────────────────────
POST {{base}}/api/categories
Content-Type: application/json
{
  "name": "ct-cat-{{mark}}",
  "description": "kontrakt test"
}
HTTP 201
[Asserts]
jsonpath "$.id" isInteger
jsonpath "$.name" == "ct-cat-{{mark}}"
jsonpath "$.description" == "kontrakt test"
jsonpath "$.createdAt" exists
jsonpath "$.updatedAt" exists
[Captures]
cat_id: jsonpath "$.id"

# ─────────────────────────────────────────────────────────────
# READ by id — 200 + ten sam rekord
# ─────────────────────────────────────────────────────────────
GET {{base}}/api/categories/{{cat_id}}
HTTP 200
[Asserts]
jsonpath "$.id" == {{cat_id}}
jsonpath "$.name" == "ct-cat-{{mark}}"

# ─────────────────────────────────────────────────────────────
# LIST — 200, mój rekord jest obecny (asercja na marker, nie na liczność)
# ─────────────────────────────────────────────────────────────
GET {{base}}/api/categories
HTTP 200
[Asserts]
jsonpath "$[?(@.name=='ct-cat-{{mark}}')].id" count == 1

# ─────────────────────────────────────────────────────────────
# UPDATE — PUT 200, zmiana widoczna
# ─────────────────────────────────────────────────────────────
PUT {{base}}/api/categories/{{cat_id}}
Content-Type: application/json
{
  "name": "ct-cat-{{mark}}-upd",
  "description": "zmienione"
}
HTTP 200
[Asserts]
jsonpath "$.id" == {{cat_id}}
jsonpath "$.name" == "ct-cat-{{mark}}-upd"
jsonpath "$.description" == "zmienione"

# ─────────────────────────────────────────────────────────────
# VALIDATION — pusta nazwa → 400 + fieldErrors (logika z GlobalExceptionHandler,
# NIE opisana w openapi.yaml — dlatego testujemy ręcznie)
# ─────────────────────────────────────────────────────────────
POST {{base}}/api/categories
Content-Type: application/json
{
  "name": "",
  "description": "brak nazwy"
}
HTTP 400
[Asserts]
jsonpath "$.status" == 400
jsonpath "$.fieldErrors.name" exists

# ─────────────────────────────────────────────────────────────
# 404 — nieistniejąca kategoria
# ─────────────────────────────────────────────────────────────
GET {{base}}/api/categories/999999999
HTTP 404
[Asserts]
jsonpath "$.status" == 404

# ─────────────────────────────────────────────────────────────
# 409 — DELETE kategorii, która MA produkty (CategoryHasProductsException)
# Setup: utwórz produkt w tej kategorii, potem próbuj usunąć kategorię.
# ─────────────────────────────────────────────────────────────
POST {{base}}/api/products
Content-Type: application/json
{
  "name": "ct-prod-{{mark}}",
  "price": 9.99,
  "sku": "ct-sku-{{mark}}",
  "categoryId": {{cat_id}}
}
HTTP 201
[Captures]
prod_id: jsonpath "$.id"

DELETE {{base}}/api/categories/{{cat_id}}
HTTP 409
[Asserts]
jsonpath "$.status" == 409

# ─────────────────────────────────────────────────────────────
# CLEANUP — usuń produkt, potem kategoria usuwa się czysto (204)
# ─────────────────────────────────────────────────────────────
DELETE {{base}}/api/products/{{prod_id}}
HTTP 204

DELETE {{base}}/api/categories/{{cat_id}}
HTTP 204

# Potwierdzenie: kategoria znika → 404
GET {{base}}/api/categories/{{cat_id}}
HTTP 404
