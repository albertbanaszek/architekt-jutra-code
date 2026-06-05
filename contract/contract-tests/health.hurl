# Smoke test: health endpoint
# Uruchom: hurl --test --variable base=http://localhost:8080 health.hurl

GET {{base}}/api/health
HTTP 200
[Asserts]
jsonpath "$.status" == "UP"
