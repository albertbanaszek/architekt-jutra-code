# Plan: przepisanie backendu na .NET 9 (frontend React bez zmian)

> Cel: zastąpić backend Spring Boot implementacją .NET 9, zachowując **identyczny
> kontrakt HTTP** używany przez host-frontend (React) i wtyczki (iframe). Frontend i
> wtyczki **nie wymagają żadnych zmian**, o ile kontrakt jest odtworzony 1:1.
>
> **Model migracji: stopniowa, ze współistnieniem (NIE big-bang).** Java pozostaje
> "złotym" źródłem prawdy do czasu osiągnięcia parytetu przez .NET, potem znika.
> W fazie przejściowej oba backendy żyją w jednym repo i można odpalić dev z jednym
> albo drugim. Szczegóły: rozdz. **12 (współistnienie)** i **13 (synchronizacja zmian)**.
>
> 📋 **Postęp wykonania (dziennik, stan kroków, lekcje): osobny plik**
> [`dotnet-backend-rewrite-progress.md`](./dotnet-backend-rewrite-progress.md).
> Ten plik zawiera wyłącznie PLAN (decyzje, kontrakt, mapowania, ryzyka, współistnienie,
> synchronizacja). Migracja warstwy API jest **ukończona** — szczegóły w pliku postępu.
>
> 📍 **Punkt parytetu (stan):** bazowy kontrakt API (`module-2`) = **pełny parytet**.
> `module-3` (auth/JWT) = zmergowany do gałęzi, migracja .NET **w toku**. Mechanizm
> migracji kolejnych modułów oryginału: rozdz. **15**.

## Decyzje (ustalone z właścicielem)

| Obszar | Decyzja | Uzasadnienie |
|--------|---------|--------------|
| Endpointy | **FastEndpoints** (REPR) zamiast klasycznych kontrolerów | jedna klasa = jeden endpoint, blisko ducha projektu |
| ORM / CRUD | **EF Core 9 + Npgsql** zamiast JPA/Hibernate | natywne wsparcie JSONB w Npgsql |
| Złożone odczyty / filtry JSONB | **Dapper** zamiast jOOQ | wierna hybryda oryginału (JPA do CRUD + jOOQ do read) |
| Schemat bazy | **EF Migrations od zera** (.NET zarządza schematem) | czystsze długoterminowo |
| Obserwowalność | **OpenTelemetry** (NOWE — Java tego nie miała) | traces/metrics/logs, OTLP export |
| Serwowanie SPA | `UseStaticFiles` + `MapFallbackToFile` | odpowiednik SpaForwardController |
| **Model migracji** | **stopniowy + współistnienie**, .NET docelowo zastępuje Javę | mniejsze ryzyko niż big-bang, weryfikacja parytetu na żywo |
| **Bazy danych** | **osobne bazy/schematy per backend w fazie migracji** | zero kolizji Liquibase ↔ EF Migrations; .NET robi EF Migrations od zera |
| **Źródło prawdy kontraktu** | **`contract/openapi.yaml` generowany z Javy** | jawny, wersjonowany artefakt; podstawa wykrywania dryfu i testów |

## Zasada naczelna

Frontend (`src/main/frontend/src/api/client.ts`) i wtyczki wołają **wyłącznie względne `/api/...`**.
Jeśli .NET odtworzy te same: **ścieżki + metody + kształty JSON (camelCase) + kody HTTP + kształt błędów** —
to host i wtyczki działają bez zmian. To jest siatka bezpieczeństwa całej migracji.

---

## 1. Pełny kontrakt API do odtworzenia

### Categories (`/api/categories`)
| Metoda | Ścieżka | Status | In → Out |
|--------|---------|--------|----------|
| GET | `/api/categories` | 200 | → `CategoryResponse[]` |
| GET | `/api/categories/{id}` | 200 | → `CategoryResponse` (404 jeśli brak) |
| POST | `/api/categories` | **201** | `CreateCategoryRequest` → `CategoryResponse` |
| PUT | `/api/categories/{id}` | 200 | `UpdateCategoryRequest` → `CategoryResponse` |
| DELETE | `/api/categories/{id}` | **204** | → ∅ ; **409** jeśli kategoria ma produkty (`CategoryHasProductsException`) |

### Products (`/api/products`)
| Metoda | Ścieżka | Status | In → Out |
|--------|---------|--------|----------|
| GET | `/api/products` | 200 | query: `category`, `search`, `sort`, `pluginFilter` (**lista**) → `ProductResponse[]` |
| GET | `/api/products/{id}` | 200 | → `ProductResponse` (404) |
| POST | `/api/products` | **201** | `CreateProductRequest` → `ProductResponse` |
| PUT | `/api/products/{id}` | 200 | `UpdateProductRequest` → `ProductResponse` |
| DELETE | `/api/products/{id}` | **204** | → ∅ |

### Plugins descriptor (`/api/plugins`)
| Metoda | Ścieżka | Status | In → Out |
|--------|---------|--------|----------|
| GET | `/api/plugins` | 200 | → `PluginResponse[]` (**tylko enabled**) |
| GET | `/api/plugins/{pluginId}` | 200 | → `PluginResponse` |
| PUT | `/api/plugins/{pluginId}/manifest` | 200 | manifest (dowolny JSON) → `PluginResponse` |
| PATCH | `/api/plugins/{pluginId}/enabled` | 200 | `{enabled: bool}` → `PluginResponse` |
| DELETE | `/api/plugins/{pluginId}` | **204** | → ∅ |

### Plugin data per produkt (`/api/plugins/{pluginId}/products/{productId}/data`)
| Metoda | Status | In → Out |
|--------|--------|----------|
| GET | 200 | → `Map<string,object>` (pusty obiekt jeśli brak) |
| PUT | 200 | dowolny JSON → ten sam JSON (echo) |
| DELETE | **204** | → ∅ |

### Plugin objects (`/api/plugins/{pluginId}/objects`)
| Metoda | Ścieżka | Status | Uwagi |
|--------|---------|--------|-------|
| GET | `/objects` | 200 | wymaga `entityType`+`entityId` (cross-type); `filter`, `limit≤1000` |
| GET | `/objects/{objectType}` | 200 | `entityType`+`entityId` razem-albo-wcale; `filter`, `limit` |
| GET | `/objects/{objectType}/{objectId}` | 200 | → `PluginObjectResponse` (404) |
| PUT | `/objects/{objectType}/{objectId}` | 200 | data + opcj. `entityType`+`entityId` (razem-albo-wcale) → upsert |
| DELETE | `/objects/{objectType}/{objectId}` | **204** | → ∅ |

### Health
| GET | `/api/health` | 200 | → `{"status":"UP"}` |

---

## 2. Kształty DTO (camelCase w JSON — KRYTYCZNE)

> System.Text.Json: ustawić `PropertyNamingPolicy = JsonNamingPolicy.CamelCase`.
> Bez tego frontend dostanie `null` na każdym polu (Java serializuje camelCase).

```
CategoryResponse   { id:long, name, description, createdAt, updatedAt }
CreateCategoryRequest { name (NotBlank, max100), description (max500) }
UpdateCategoryRequest { name, description }  // analogicznie

ProductResponse    { id:long, name, description, photoUrl, price:decimal, sku,
                     category: CategoryResponse, pluginData: object|null,
                     createdAt, updatedAt }
CreateProductRequest { name (NotBlank,max255), description (max2000),
                       photoUrl (max500, regex ^https?://.*), price (NotNull,Positive),
                       sku (NotBlank,max50), categoryId (NotNull) }
UpdateProductRequest { ...te same pola }

PluginResponse     { id:string, name, version, url, description,
                     enabled:bool, extensionPoints: object[] }
                   // extensionPoints wyciągane z manifest["extensionPoints"]
PluginObjectResponse { id:long, pluginId, objectType, objectId, data:object,
                       entityType: "PRODUCT"|"CATEGORY"|null, entityId:long|null,
                       createdAt, updatedAt }

ErrorResponse      { status:int, error:string, message:string,
                     fieldErrors: {field: message}|null, timestamp }
```

**EntityType enum** = `PRODUCT`, `CATEGORY` (w JSON jako string).

---

## 3. Schemat bazy (EF Migrations — odtworzyć z Liquibase)

Tabele do odtworzenia (źródło: `src/main/resources/db/changelog/2026/`):

- `categories` (001) — id (seq), name, description, created_at, updated_at
- `products` (002) — id (seq), name, description, photo_url, price NUMERIC(19,2),
  sku, category_id FK→categories, **plugin_data JSONB** (005), created_at, updated_at
- `plugins` (004) — **id VARCHAR(255) PK (nie sekwencja!)**, name, version, url,
  description TEXT, enabled bool, **manifest JSONB**, created_at, updated_at
- `plugin_objects` (006) — id (seq), plugin_id FK→plugins, object_type, object_id,
  **data JSONB**, **entity_type VARCHAR(50)** + **entity_id BIGINT** (007 — entity binding),
  unique (plugin_id, object_type, object_id), indeksy na plugin_id i (plugin_id, object_type)
- sample data (003) — opcjonalny seed

**Niuanse mapowania EF Core:**
- `updated_at` jako **concurrency token** (odpowiednik JPA `@Version`): `.IsConcurrencyToken()`.
  W oryginale `@Version` jest typu `LocalDateTime` — w EF wystarczy token na `DateTime UpdatedAt`,
  aktualizowany w `SaveChanges` (override / interceptor), bo Hibernate robił to automatycznie.
- `created_at` ustawiany przy insert (interceptor / override `SaveChanges`), `updatable=false`.
- kolumny JSONB → `Dictionary<string,object>` z `.HasColumnType("jsonb")` (Npgsql natywnie).
- sekwencje: `categories`/`products`/`plugin_objects` mają własne sekwencje `*_seq`
  (allocationSize=1 w Javie → w EF unikać HiLo, użyć sekwencji z incrementem 1, by ID się zgadzały).
- `plugins.id` to **string nadawany z URL** (pluginId), nie generowany.

---

## 4. Mapowanie warstw Spring → .NET

| Spring Boot | .NET 9 |
|-------------|--------|
| `@RestController` + metoda | klasa `Endpoint<TReq,TRes>` (FastEndpoints) |
| `@GetMapping`/`@PostMapping`/... | `Get/Post/Put/Patch/Delete(...)` w `Configure()` |
| `@PathVariable` / `@RequestParam` | property w request DTO (route/query binding) |
| `@RequestBody` + `@Valid` | request DTO + `Validator<T>` (FluentValidation) |
| `@ResponseStatus(CREATED/NO_CONTENT)` | `SendAsync(res,201)` / `SendNoContentAsync()` |
| `@Service` | klasa rejestrowana w DI (`AddScoped`) |
| `@Transactional` | jawna transakcja lub jedno `SaveChangesAsync` |
| `JpaRepository` | `DbContext` + `DbSet<T>` |
| `findByIdWithCategory` (JOIN FETCH) | `.Include(p=>p.Category).FirstOrDefaultAsync(...)` |
| `Optional<T>.orElseThrow` | `?? throw new EntityNotFoundException(...)` |
| jOOQ `Db*QueryService` | **Dapper** query service (raw SQL + parametry) |
| `@RestControllerAdvice` | exception middleware → `ErrorResponse` |
| `SpaForwardController` | `UseStaticFiles` + `MapFallbackToFile("index.html")` |
| Liquibase | EF Migrations |
| (brak) | **OpenTelemetry** — nowy element |

---

## 5. Najtrudniejszy kawałek: filtry JSONB (Dapper)

Dwa serwisy w oryginale: `DbProductQueryService`, `DbPluginObjectQueryService`.
Logika do **dokładnego** odtworzenia w Dapperze:

### Parsowanie filtra
- **Produkty**: `pluginFilter` = `{pluginId}:{jsonPath}:{operator}:{value}` (split ":", limit 4).
- **Obiekty**: `filter` = `{jsonPath}:{operator}:{value}` (split ":", limit 3).
- Operatory: `eq`, `gt`, `lt`, `exists`, `bool`.

### Walidacja bezpieczeństwa (NIE pomijać!)
- `pluginId` i `jsonPath` muszą pasować do regex `^[a-zA-Z0-9_.-]+$`
  — bo trafiają do **treści wyrażenia SQL** (ścieżka JSON), nie da się ich zbindować jako parametr.
- **Wartości** (`value`) ZAWSZE jako **parametry SQL** (`@p`), nigdy w stringu.
- `gt`/`lt` wymagają wartości numerycznej (walidować parse → inaczej 400).
- `exists` nie wymaga wartości.

### Wyrażenia SQL (PostgreSQL) — odpowiedniki
- produkty `eq`:  `plugin_data->'{pluginId}'->>'{jsonPath}' = @val`
- produkty `gt`:  `(plugin_data->'{pluginId}'->>'{jsonPath}')::double precision > @val`
- produkty `lt`:  `... < @val`
- produkty `bool`: `(plugin_data->'{pluginId}'->>'{jsonPath}')::boolean = @val`
- produkty `exists`: `jsonb_exists(plugin_data->@pluginId, @jsonPath)`
- obiekty: analogicznie, ale baza to `data->>'{jsonPath}'` (bez warstwy pluginId).

### Sortowanie produktów (whitelist!)
- dozwolone pola: `name`, `price`, `sku`, `createdAt` (mapowane na kolumny).
- format: `sort=pole,asc|desc`; domyślnie `created_at DESC`.
- pole spoza whitelisty → fallback `created_at DESC` (NIE wrzucać surowego pola do SQL).

### Mapowanie wyniku
- `ProductResponse` z JOIN-em do `categories` (zagnieżdżony `CategoryResponse`).
- kolumny JSONB deserializować do `Dictionary<string,object>` (System.Text.Json).
- `plugin_objects.entity_type` (string) → enum `EntityType` przy odczycie.

---

## 6. Plugin data — namespacing JSONB (logika serwisu)

Odpowiednik `PluginDataService`:
- `setData(pluginId, productId, data)`:
  1. sprawdź, że plugin istnieje i jest **enabled** (inaczej błąd) — `findEnabledOrThrow`.
  2. wczytaj produkt (404 jeśli brak).
  3. `product.pluginData[pluginId] = data` (podmiana TYLKO swojego węzła; reszta nietknięta).
  4. zapis. **Uwaga EF**: przy zmianie zawartości słownika JSONB trzeba przypisać nową
     instancję / oznaczyć property jako modified, by change tracker wygenerował UPDATE
     (analogicznie do `new HashMap<>(...)` w oryginale wymuszającego dirty-check Hibernate).
- `getData`: zwróć `pluginData[pluginId]` lub **pusty obiekt** (nie null/404) gdy brak.
- `removeData`: usuń klucz `pluginId` z mapy, zapisz (204).

---

## 7. Serwowanie frontendu

- **Prod**: zmienić `vite.config.ts` `build.outDir` z `../resources/static` na ścieżkę `wwwroot`
  projektu .NET; `UseStaticFiles()` + `MapFallbackToFile("index.html")`.
- **Fallback z wykluczeniem**: ścieżki zaczynające się od `/api` i `/assets` → NIE fallbackować
  (mają zwracać realne 404), reszta → `index.html`. Odpowiednik logiki w `SpaForwardController`.
- **Dev**: bez zmian — Vite na :5173 z proxy `/api` → port backendu .NET (dostosować port w proxy).
- **SDK wtyczek** (`/assets/plugin-sdk.js`, `/assets/plugin-ui.css`) musi być nadal serwowane
  pod `/assets/...` — sprawdzić, jak host buduje i wystawia SDK (`vite.sdk.config.ts`), odtworzyć ścieżkę.

---

## 8. OpenTelemetry (nowy element)

- pakiety: `OpenTelemetry.Extensions.Hosting`, instrumentacje ASP.NET Core / EF Core / Npgsql / HttpClient.
- Traces: request → zapytania DB (widać N+1, czas zapytań JSONB).
- Metrics + Logs przez OTLP exporter.
- Eksport do collectora (Jaeger/Tempo/Grafana). `compose.yml` wspomina już Langfuse/LiteLLM —
  rozważyć dołożenie OTel collectora do compose.

---

## 9. Kolejność prac (pionowo, weryfikując kontrakt)

1. **Szkielet**: projekt .NET 9, FastEndpoints, EF Core+Npgsql, OTel, SPA fallback.
   DoD: `GET /api/health` → `{"status":"UP"}`.
2. **Migracje EF**: odtworzyć schemat (categories, products, plugins, plugin_objects) + seed.
3. **Categories**: pełny CRUD + 409 przy usuwaniu z produktami. Wzorzec REPR + walidacja + błędy.
4. **Products CRUD**: + relacja Category (Include), bez filtrów.
5. **Products query (Dapper)**: filtry JSONB + sort whitelist + search + category.
6. **Plugins descriptor**: manifest upsert, enable/disable, list-only-enabled.
7. **Plugin data**: namespacing JSONB per produkt (set/get/remove).
8. **Plugin objects**: CRUD + entity binding + filtry JSONB (Dapper) + walidacje par entityType/entityId.
9. **Walidacja E2E**: odpalić host-frontend + wtyczki (warehouse, box-size) przeciw .NET, przeklikać.

## 10. Definicja ukończenia (kontrakt)

- Te same żądania HTTP → te same odpowiedzi (kształt JSON, kody) co Spring Boot.
- Host-frontend działa bez zmian kodu.
- Wtyczki warehouse i box-size działają bez zmian (postMessage → /api proxy → .NET).
- Opcjonalnie: golden tests porównujące odpowiedzi obu backendów na zestawie żądań.

## 11. Ryzyka / pułapki (skondensowane)

- **camelCase JSON** — bez tego wszystko `null`. #1 ryzyko.
- **kody 201/204** — łatwo zostawić domyślne 200.
- **kształt błędu walidacji** — sprawdzić, czy frontend czyta `fieldErrors`; FastEndpoints ma własny
  domyślny kształt → może wymagać dostosowania do `ErrorResponse`.
- **`pluginFilter` jako lista** — binding wielu wartości query do `List<string>`.
- **dwa formaty filtra** (4 części vs 3 części) — osobne parsery.
- **SQL injection w ścieżce JSON** — walidacja regex `pluginId`/`jsonPath` obowiązkowa,
  wartości tylko jako parametry.
- **concurrency token** — `updated_at` jako token; aktualizować przy zapisie.
- **plugins.id to string z URL**, nie sekwencja.
- **dirty-tracking JSONB w EF** — przypisać nową instancję słownika przy modyfikacji.
- **enabled gate** — plugin data/objects wymagają, by plugin był enabled (autoryzacja serwerowa).

---

## 12. Współistnienie obu backendów w jednym repo

Cel: w fazie migracji można odpalić dev **z backendem Java ALBO .NET**, bez zmian
we frontendzie i wtyczkach. Możliwe, bo frontend woła wyłącznie względne `/api`
— jest mu obojętne, kto odpowiada.

### Struktura repo (Java nietknięta)
```
architekt-jutra-code/
├── src/main/
│   ├── java/             ← backend Java (Spring Boot) — bez zmian
│   ├── dotnet/Aj.Api/    ← NOWY backend .NET 9 (obok java, spójnie ze strukturą)
│   ├── frontend/         ← współdzielony host-frontend — bez zmian
│   └── resources/        ← zasoby Javy (Liquibase, application.properties)
├── plugins/              ← współdzielone wtyczki — bez zmian
├── contract/
│   ├── openapi.yaml          ← źródło prawdy (generowane z Javy, commitowane)
│   └── contract-tests/       ← golden tests odpalane na OBU backendach
├── compose.yml           ← + osobne bazy/serwisy dla obu backendów
└── start-dev.sh          ← + flaga --backend=java|dotnet
```

### Przełącznik backendu (dev)
- Java słucha na **8080**, .NET na **8081** (osobne porty, mogą stać równolegle).
- Vite proxy `/api` czyta port z env (np. `BACKEND_PORT`), domyślnie 8080.
  - `vite.config.ts`: `target: \`http://localhost:${process.env.BACKEND_PORT ?? 8080}\``.
- `start-dev.sh --backend=dotnet` → ustawia `BACKEND_PORT=8081`, startuje projekt .NET zamiast `mvnw`.
- Frontend i wtyczki: **zero zmian** — zawsze wołają `/api`, Vite kieruje gdzie trzeba.
- Wtyczki w iframe: ich `hostOrigin` to origin frontendu (Vite/5173), nie backendu — więc
  przełączenie backendu jest dla nich całkowicie przezroczyste.

### Bazy danych — osobne w fazie migracji (decyzja ustalona)
- **Powód**: Liquibase (Java) i EF Migrations (.NET) nie mogą zarządzać tą samą tabelą
  — pogryzłyby się o changelog/historię migracji.
- Java → baza `aj` (jak teraz, `compose.yml`).
- .NET → osobna baza, np. `aj_dotnet` (drugi serwis/wolumen w compose albo ta sama
  instancja Postgres, inna nazwa bazy).
- Konsekwencja: **dane nie są współdzielone** między backendami. W dev to bez znaczenia
  (seed po obu stronach). Gdyby trzeba porównać na tych samych danych — zaseedować identycznie.
- Po zakończeniu migracji: Java + Liquibase + baza `aj` znikają, zostaje .NET + EF + jego baza.

### Produkcja (po migracji)
- Docelowo jeden backend (.NET) serwuje `/api` + statyczny frontend z `wwwroot`
  (rozdz. 7). W fazie przejściowej produkcji nie ruszamy — przełącznik dotyczy dev.

---

## 13. Synchronizacja zmian Java → .NET (utrzymanie parytetu)

Problem: dopóki ktoś rozwija Javę, .NET musi nadążać. Bez procesu dryf jest niewidoczny.
Rozwiązanie: **kontrakt jako jawny artefakt + testy kontraktu na obu backendach.**

### a) Kontrakt jako źródło prawdy: `contract/openapi.yaml`
- Po stronie Javy dodać **springdoc-openapi** (zależność Maven) → backend wystawia
  `/v3/api-docs` (pełny OpenAPI: ścieżki, DTO, kody, walidacje wywiedzione z adnotacji).
- Krok buildu/skryptu pobiera ten dokument i zapisuje do `contract/openapi.yaml` (commit).
- Ten plik jest **definicją tego, co .NET ma spełniać**.

### b) Wykrywanie dryfu (gdy Java się zmieni)
1. Deweloper zmienia Javę (np. nowy endpoint / pole).
2. Regeneracja `contract/openapi.yaml` (część CI lub pre-commit).
3. **Git diff na openapi.yaml = dokładna lista zmian** do przeniesienia do .NET.
4. CI oznacza PR-y zmieniające kontrakt etykietą "contract-changed" → sygnał: dorób w .NET.

### c) Testy kontraktu (golden tests) — jeden zestaw, oba backendy
- `contract/contract-tests/` zawiera **zestaw żądań HTTP + oczekiwanych odpowiedzi**
  (kształt JSON, kody, nagłówki), niezależny od języka.
- Opcje narzędzi:
  - **Schemathesis / Dredd** — biorą `openapi.yaml` i automatycznie generują/wykonują
    żądania, sprawdzając zgodność odpowiedzi ze schematem. Najmniej ręcznej roboty.
  - **Pliki `.http` + runner** lub **Postman/newman** — ręcznie spisane przypadki
    (lepsze do logiki biznesowej: 409 przy usuwaniu kategorii z produktami, filtry JSONB,
    namespacing plugin-data — rzeczy, których sam schemat nie złapie).
  - Zalecane: **oba** — Schemathesis na zgodność schematu + ręczne przypadki na logikę.
- Uruchamiane przeciw:
  - backendowi **Java** (8080) → musi przejść (to definicja "poprawnego").
  - backendowi **.NET** (8081) → musi przejść identycznie.
- Niezgodność na .NET = test pada = twardy sygnał dryfu.

### c.1) Izolacja testów od stanu bazy (KRYTYCZNE przy osobnych bazach)

Golden tests biegną na **dwóch osobnych bazach** (Java→`aj`, .NET→`aj_dotnet`).
Te same testy muszą dać ten sam wynik na obu — więc **nie mogą zależeć od stanu
konkretnej bazy** (ID, kolejność, liczność istniejących rekordów). Inaczej test
pada przez różnicę danych, a nie przez różnicę zachowania backendu (fałszywy alarm).

Zasady pisania testów kontraktu:
- **Self-seeding** — każdy test (lub jego setup) **tworzy własne dane** przez API
  (POST kategorii → POST produktu) i operuje tylko na nich. Nie zakładać, że seed
  z migracji (003-insert-sample-data) jest identyczny po obu stronach.
- **Nie hardkodować ID** — ID są generowane z sekwencji i **mogą się różnić między
  bazami**. Zamiast `GET /api/products/5` → utwórz produkt, odczytaj `id` z odpowiedzi
  POST, użyj go dalej. Asercje na "to ID, które właśnie dostałem", nie na liczbę.
- **Asercje na kształt i logikę, nie na konkretne wartości tła**:
  - sprawdzaj **strukturę** (pola, typy, camelCase), kody HTTP, relacje (`category`
    zagnieżdżona), kształt błędów — nie "lista ma dokładnie 7 elementów".
  - dla list: filtruj/szukaj po **unikalnym markerze** wstawionym w teście
    (np. losowy sufiks w `name`/`sku`), potem asercja "mój rekord jest / nie ma go".
- **Niezależność od kolejności** — sort testować przez **względną kolejność własnych
  rekordów** (A przed B przy `sort=name,asc`), nie przez pozycję bezwzględną w wyniku.
- **Izolacja / sprzątanie** — każdy przypadek niezależny: albo unikalne markery na
  rekord, albo DELETE po teście, albo reset bazy między uruchomieniami (np. świeży
  kontener Postgres per run — spójne z duchem TestContainers w projekcie).
- **Unikalność kluczy** — `sku` produktu i `pluginId` są unikalne; generować unikalne
  wartości per test, by uniknąć 409 z powodu kolizji z innym przypadkiem.
- **Czas/timestampy** — `createdAt`/`updatedAt` różnią się zawsze; asercja "istnieje
  i jest poprawnym ISO timestampem", nigdy na konkretną wartość. Uwaga na ewentualne
  różnice formatu/strefy między Jacksonem (Java) a System.Text.Json (.NET) — to realna
  rzecz do zweryfikowania i, jeśli trzeba, ujednolicenia (część kontraktu!).
- **Determinizm filtrów JSONB** — przy testach filtrów najpierw `setData`/`objects.save`
  z konkretnymi wartościami w teście, potem filtruj; nie polegać na danych zastanych.

Efekt: test mierzy **"czy backend zachowuje się tak samo"**, a nie "czy obie bazy mają
ten sam stan". To jedyny sposób, by porównanie Java↔.NET było wiarygodne.

### d) Przypadki, których sam OpenAPI NIE złapie (spisać ręcznie)
- 409 przy DELETE kategorii z produktami (`CategoryHasProductsException`).
- Dwa formaty `filter` (produkty 4-częściowy vs obiekty 3-częściowy) + operatory eq/gt/lt/exists/bool.
- Namespacing plugin-data (każda wtyczka widzi tylko swój węzeł JSONB).
- Walidacja par `entityType`/`entityId` (oba albo żadne → 400).
- `GET /api/plugins` zwraca **tylko enabled**.
- enabled-gate na plugin data/objects.
- camelCase i dokładny kształt `ErrorResponse.fieldErrors`.

### e) Rytm pracy (proces, nie jednorazówka)
```
Zmiana w Javie
   → regen openapi.yaml (diff widoczny w PR)
   → testy kontraktu na Javie zielone (nowa funkcja)
   → testy kontraktu na .NET CZERWONE (jeszcze nie ma)
   → dorób w .NET aż zielone
   → parytet odzyskany
```
Tak długo jak żyją oba backendy, CI utrzymuje regułę:
**"zestaw testów kontraktu musi być zielony na obu"**. To zamienia migrację
z jednorazowego eventu w utrzymywalny, mierzalny stan.

### f) Definicja końca migracji (kiedy Java znika)
- Wszystkie testy kontraktu zielone na .NET przez ustalony czas.
- Host-frontend + obie wtyczki (warehouse, box-size) zweryfikowane na .NET.
- Decyzja biznesowa o cutoverze → usunięcie `src/` (Java), Liquibase, bazy `aj`.
- `openapi.yaml` zostaje jako kontrakt (teraz generowany z .NET, np. Swashbuckle/NSwag).

---

## 14. Aktualizacja kroków prac (z uwzględnieniem współistnienia)

Rozszerzenie rozdz. 9 — kroki 0 i 10 są NOWE:

0. **Fundament kontraktu**: dodać springdoc do Javy, wygenerować `contract/openapi.yaml`,
   postawić szkielet `contract/contract-tests/`, zazielenić je na Javie.
   (Bez tego nie ma jak weryfikować .NET.)
1–8. jak w rozdz. 9 (szkielet .NET → Categories → Products → ... → Plugin objects),
   ale **każdy pion od razu pokrywany testami kontraktu** uruchamianymi na obu backendach.
9. Przełącznik dev (`start-dev.sh --backend`, Vite env port, osobna baza .NET).
10. **CI parytetu**: pipeline uruchamiający testy kontraktu na Java(8080) i .NET(8081),
    + wykrywanie zmian w `openapi.yaml`.
11. **Cutover** (gdy parytet pełny): usunięcie Javy, przeniesienie generacji kontraktu na .NET.
```

---

## 15. Migracja modułów przyrostowych (`module-N`)

> Rozdz. 13 opisuje *zasadę* utrzymania parytetu (kontrakt + testy). Ten rozdział
> formalizuje *konkretny przepływ gitowy*, którym wciągamy kolejne moduły oryginału
> i odwzorowujemy je w .NET. Oryginał (Java/React) rozwija się tagami `module-N`;
> nasza gałąź migracji idzie równolegle i dogania go moduł po module.

### Topologia gałęzi i tagów
- Oryginalny projekt taguje kolejne etapy: `module-2`, `module-3`, `module-4a`, `module-4b`, …
  (na historii `master`).
- Gałąź migracji **`feature/net`** wyrasta z `module-2` i niesie cały backend .NET.
- Po zmigrowaniu danego modułu do .NET tagujemy stan gałęzi: **`module-N-dotnet`**.

| Moduł oryginału | Zakres | Stan .NET | Tag .NET |
|-----------------|--------|-----------|----------|
| `module-2` | bazowy kontrakt API (categories, products, plugins, plugin-data/objects) | ✅ parytet (66/66) | `module-2-dotnet` |
| `module-3` | **auth: Spring Security + JWT, role/permissions, LoginPage/AuthGuard, plugin ai-description** | ✅ backend auth zmigrowany (89/89 oba backendy); plugin ai-description osobno | `module-3-dotnet` |
| `module-4a` | (do ustalenia po merge) | ⏳ | — |
| `module-4b` | „Module 4 hardening" (do ustalenia) | ⏳ | — |

### Przepływ migracji jednego modułu
```
1. Wciągnij zmiany oryginału:   git merge module-N      (na feature/net)
      → konflikty tylko tam, gdzie .NET dotyka tych samych plików co oryginał;
        rozwiązywać zachowując OBA wkłady, gdy są komplementarne (np. application.properties).
2. Zobacz zakres:               git diff module-(N-1)..module-N
      → to dokładna lista tego, co doszło w oryginale = TODO do odwzorowania w .NET.
3. Odwzoruj w .NET:             implementacja w src/main/dotnet/Aj.Api/ (mapowanie warstw: rozdz. 4 + nowe).
4. Zweryfikuj parytet:          testy kontraktu / E2E na obu backendach (rozdz. 13).
5. Oznacz:                      git tag module-N-dotnet
6. Zapisz dziennik:             nowa sekcja w dotnet-backend-rewrite-progress.md.
```

### Co przynosi merge, a czego NIE migrujemy
- **Migrujemy**: logikę backendu (kontrolery/serwisy/encje/migracje Javy) → odpowiedniki .NET;
  zmiany kontraktu widoczne dla frontendu (nowe endpointy, nagłówki, kody).
- **NIE migrujemy / ignorujemy**: artefakty buildu wciągnięte z oryginalnych commitów
  (`plugins/*/dist/`, `*.console-logs/`, `*.tsbuildinfo`, regenerowane `package-lock.json`).
  Zostają w historii merge'a (wierność tagowi), ale nie są przedmiotem pracy.
- **Front jest współdzielony** — zmiany frontu z `module-N` działają od razu na obu backendach
  (woła względne `/api`); zadaniem .NET jest dostarczyć endpointy, których ten front oczekuje.

### Uwaga: module-3 rozszerza kontrakt o auth
Do tej pory parytet znaczył „odtwórz **istniejące** API 1:1". Od `module-3` dochodzi
**nowy obszar kontraktu** (uwierzytelnianie): `POST /api/auth/login`, nagłówek
`Authorization: Bearer`, ochrona endpointów rolami. Bez odwzorowania tego w .NET
frontend `module-3` nie zadziała (login → 404, brak tokenu na chronionych trasach).
Mapowanie Spring Security → ASP.NET: rozdz. **16**.

---

## 16. Auth (module-3): Spring Security + JWT → ASP.NET

> Pierwszy moduł przyrostowy (rozdz. 15). Backend NIE przełącza się dynamicznie —
> uruchamiamy solucję z Javą ALBO z .NET (osobne bazy, osobne sesje). Dlatego token
> wydaje i waliduje ten sam backend; wymienność tokenów Java↔.NET nie jest wymagana.

### Kontrakt auth (front module-3 już to woła — odtworzyć 1:1)
- **`POST /api/auth/login`** (publiczny) `{username, password}` →
  **200** `{token}` (`LoginResponse`) | **401** `ErrorResponse` "Invalid username or password".
- **JWT (HS256):** `sub`=username, claim **`permissions`** = lista stringów
  (`["READ","EDIT","PLUGIN_MANAGEMENT"]`), `iat`, `exp` (24h). Klucz: `app.jwt.secret`
  **Base64-decoded** (jak Java `Base64.getDecoder().decode`).
- **Front:** token w `localStorage["auth_token"]`, wysyła `Authorization: Bearer <token>`;
  na **401** czyści token i redirect na `/login` (`client.ts`).
- **Autoryzacja per endpoint** (z `SecurityConfiguration`):
  - publiczne: `POST /api/auth/login`, `GET /api/health`, `/assets/**`, wszystkie ścieżki nie-`/api/` (SPA).
  - **READ**: wszystkie GET na `/api/categories|products|plugins|.../objects|.../data`.
  - **EDIT**: POST/PUT/DELETE categories+products; PUT/DELETE plugin objects; PUT/DELETE plugin-data.
  - **PLUGIN_MANAGEMENT**: PUT `/manifest`, PATCH `/enabled`, DELETE `/api/plugins/*`.
  - brak tokenu → **401** "Authentication required"; brak uprawnienia → **403** "Access denied"
    (oba kształt `ErrorResponse`).

### Model i seed (migracja 008 — odtworzyć w EF + ten sam seed)
- `user_seq`; `users` (id, username unique VARCHAR(50), password_hash **VARCHAR(72) BCrypt**,
  created_at, updated_at); `user_permissions` (user_id FK CASCADE, permission VARCHAR(30),
  PK złożony). `Permission` enum string: `READ`, `EDIT`, `PLUGIN_MANAGEMENT`.
- **Seed (context dev) — te same hashe `$2b$10$...` co Java** (te same hasła zadziałają):
  `viewer`→{READ}, `editor`→{READ,EDIT}, `admin`→{READ,EDIT,PLUGIN_MANAGEMENT}.

### Mapowanie warstw
| Spring Security (module-3) | .NET / Aj.Api |
|---|---|
| `SecurityFilterChain` + `authorizeHttpRequests` | `AddAuthentication().AddJwtBearer()` + `AddAuthorization(policies)` |
| `JwtAuthenticationFilter` | wbudowany **JwtBearer middleware** (nie pisać własnego filtra) |
| `JwtTokenProvider` (jjwt) | `Microsoft.IdentityModel.JsonWebTokens` (HS256 gen/val) |
| `hasAuthority("PERMISSION_READ")` | policy `READ` → `RequireClaim("permissions","READ")` |
| `BCryptPasswordEncoder` | `BCrypt.Net-Next` (`$2b` kompatybilny — hash z Javy weryfikuje się) |
| `AuthenticationManager`+`UserDetailsService` | `UserService.Authenticate` (EF lookup + `BCrypt.Verify`) |
| `User` + `user_permissions` (`@ElementCollection`) | EF `User` + kolekcja permissions |
| `authenticationEntryPoint`/`accessDeniedHandler` | `JwtBearerEvents` + fallback → `ErrorResponse` (401/403) |
| Liquibase `008` | EF Migration `Users` (+ seed HasData, setval seq) |
| FastEndpoints `AllowAnonymous()` / policies | per-endpoint w `Configure()` |

### Pułapki (specyficzne dla .NET auth)
- **`MapInboundClaims = false`** na JwtBearer — inaczej .NET przemapuje `permissions`/`sub`
  na długie URI WS-* i policy `RequireClaim("permissions",...)` nie zadziała.
- **Sekret Base64** — dekodować jak Java (te same bajty klucza HMAC).
- **BCrypt wariant `$2b`** — `BCrypt.Net-Next` obsługuje; zweryfikować że nie wymusza `$2a`.
- **401/403 jako `ErrorResponse`**, nie domyślny ASP.NET ProblemDetails (kształt = kontrakt).
- **Content-Type na GET** — front auth dalej wysyła `application/json` na GET; middleware
  czyszczący Content-Type (już wdrożony) nadal wymagany.
- **Kolejność middleware**: `UseAuthentication` → `UseAuthorization` przed `UseFastEndpoints`;
  publiczne (login/health/assets/SPA) muszą omijać wymóg tokenu.
