# Testy kontraktu API

Jeden zestaw testów weryfikujący, że backend zachowuje się zgodnie z kontraktem.
Uruchamiany przeciw **obu** backendom (Java teraz, .NET później) — to mechanizm
utrzymania parytetu w migracji (patrz `.maister/docs/dotnet-backend-rewrite-plan.md`,
rozdz. 13).

## Format: Hurl

Testy pisane w [Hurl](https://hurl.dev) (`*.hurl`) — pliki tekstowe z żądaniami
i asercjami, język-agnostyczne, CI-friendly exit codes. Hurl to pojedynczy binarny
plik (instalacja: `https://hurl.dev/docs/installation.html`).

Fallback bez instalacji Hurla: `./run-curl.sh` (runner oparty na curl+jq) odpala
podzbiór smoke-testów. Docelowo źródłem prawdy są pliki `.hurl`.

## Uruchamianie

```bash
# Backend Java (domyślnie 8080)
hurl --test --variable base=http://localhost:8080 contract/contract-tests/*.hurl

# Backend .NET (gdy powstanie, np. 8081)
hurl --test --variable base=http://localhost:8081 contract/contract-tests/*.hurl

# Fallback (curl+jq, smoke subset)
BASE=http://localhost:8080 ./contract/contract-tests/run-curl.sh
```

## Zasady (izolacja od stanu bazy — KRYTYCZNE)

Testy biegną na osobnych bazach (Java→`aj`, .NET→`aj_dotnet`). Muszą dać ten sam
wynik niezależnie od stanu bazy. Dlatego:

- **Self-seeding** — każdy test tworzy własne dane przez API i operuje tylko na nich.
- **Zero hardkodowanych ID** — ID czytane z odpowiedzi POST (`jsonpath "$.id"` →
  zmienna), nigdy zakładane z góry. ID różnią się między bazami.
- **Unikalne markery** — `name`/`sku`/`pluginId` z unikalnym sufiksem per uruchomienie
  (np. timestamp), by uniknąć kolizji 409 i odnajdywać własne rekordy na listach.
- **Asercje na kształt i logikę**, nie na liczność/pozycję tła (nie "lista ma 7").
- **Sprzątanie** — testy usuwają to, co utworzyły (DELETE na końcu), gdy to możliwe.
- **Timestampy** — sprawdzać "istnieje i jest poprawny", nie konkretną wartość.

## Co pokrywają (a czego NIE ma w openapi.yaml)

springdoc generuje tylko happy-path. Kody błędów (404/409/400) pochodzą z
`GlobalExceptionHandler` i NIE są w specu — dlatego pokrywamy je tu ręcznie:
- 409 przy DELETE kategorii z produktami
- 404 dla nieistniejących zasobów
- 400 + `fieldErrors` przy walidacji
- namespacing plugin-data (każda wtyczka widzi tylko swój węzeł JSONB)
- walidacja par `entityType`/`entityId` (oba albo żadne)
- `GET /api/plugins` zwraca tylko enabled
- camelCase pól (photoUrl, pluginData, createdAt)

## Pliki

- `health.hurl` — smoke: `/api/health`
- `categories.hurl` — pełny pion Categories (CRUD + 409 + 404 + walidacja) — WZORZEC
- (kolejne: `products.hurl`, `plugins.hurl`, `plugin-data.hurl`, `plugin-objects.hurl`)
- `run-curl.sh` — fallback runner (curl+jq) na smoke subset
