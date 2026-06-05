# Plan: przepisanie backendu na .NET 9 (frontend React bez zmian)

> Status: PLAN (bez kodu). Cel: zastąpić backend Spring Boot implementacją .NET 9,
> zachowując **identyczny kontrakt HTTP** używany przez host-frontend (React) i wtyczki (iframe).
> Frontend i wtyczki **nie wymagają żadnych zmian**, o ile kontrakt jest odtworzony 1:1.
>
> **Model migracji: stopniowa, ze współistnieniem (NIE big-bang).** Java pozostaje
> "złotym" źródłem prawdy do czasu osiągnięcia parytetu przez .NET, potem znika.
> W fazie przejściowej oba backendy żyją w jednym repo i można odpalić dev z jednym
> albo drugim. Szczegóły: rozdz. **12 (współistnienie)** i **13 (synchronizacja zmian)**.

## Postęp prac

### Krok 0 — springdoc w Javie (✅ ZWERYFIKOWANY NA ŻYWO, JDK 25)
Zmiany wprowadzone i potwierdzone uruchomieniem aplikacji:
- `pom.xml`: dodano `springdoc-openapi-starter-webmvc-ui:3.0.3` (linia v3.x = dedykowana
  Spring Boot 4) + property `springdoc.version`. **Startuje OK ze Spring Boot 4.0.5.**
- `application.properties`: włączono `/v3/api-docs` (JSON), `/v3/api-docs.yaml` (YAML),
  `/swagger-ui.html`; `springdoc.paths-to-match=/api/**` (kontrakt tylko z realnego API).
- `SpaForwardController`: wykluczono `/v3/api-docs*` i `/swagger-ui*` z forwardowania do
  `index.html` (catch-all `/**/{path:[^.]*}` inaczej przechwyciłby `/v3/api-docs`).
  Wykluczenie scentralizowane w `isReservedPath()` (obejmuje też `/api/`, `/assets/`).
  **Poprawka w trakcie weryfikacji**: konstruktor to `NoResourceFoundException(HttpMethod,
  String, String)` w Spring Framework 7 (3-arg, nie 2-arg) — zastosowano.
- `contract/generate-openapi.sh`: skrypt pobierający spec z żywego backendu do
  `contract/openapi.yaml`, z walidacją (HTTP 200, nie HTML, zaczyna się od `openapi:`).
- `contract/openapi.yaml`: **wygenerowany** (OpenAPI 3.1.0, 13 ścieżek `/api/`, 9 DTO).

Wyniki weryfikacji (uruchomienie z jara + Postgres w Dockerze):
- `Started AjApplication in 19.352 s`; `GET /api/health` → `{"status":"UP"}` (200).
- `GET /v3/api-docs.yaml` → 200, `application/vnd.oai.openapi`, treść `openapi: 3.1.0`
  (NIE HTML → fix SPA-forward działa).
- Kontrakt pokrywa wszystkie endpointy z rozdz. 1 (categories, products, plugins,
  plugin data, plugin objects, health) i wszystkie DTO z rozdz. 2.

Uwaga operacyjna (uruchamianie lokalnie):
- `./mvnw spring-boot:run` korzysta z `spring-boot-docker-compose` (auto-datasource).
- Uruchomienie z jara wymaga jawnego datasource + wyłączenia compose, np.:
  `java -jar target/aj-*.jar --spring.docker.compose.enabled=false
   --spring.datasource.url=jdbc:postgresql://localhost:5432/aj
   --spring.datasource.username=aj --spring.datasource.password=aj`
- **NIE** uruchamiać `spring-boot:run` z `-Dskip.jooq.generation=true` — bez codegenu
  klasy `Db*QueryService` (import `pl.devstyle.aj.jooq.*`) się nie kompilują.

### Krok 0 — testy kontraktu (✅ ZAZIELENIONE NA JAVIE)
Decyzje: narzędzie **Hurl** (pliki `*.hurl`, język-agnostyczne, CI-friendly);
spec NIE wzbogacany o kody błędów teraz — logikę błędów pokrywają testy ręczne.

Utworzono `contract/contract-tests/`:
- `README.md` — konwencje + zasady izolacji od stanu bazy (rozdz. 13.c.1).
- `health.hurl` — smoke `/api/health`.
- `categories.hurl` — **WZORZEC**: pełny pion (CRUD, 201/204, 409 przy usuwaniu
  kategorii z produktem, 404, 400+fieldErrors, camelCase, self-seeding, capture ID).
- `run-curl.sh` — fallback runner (curl+jq) bez instalacji Hurla, smoke+Categories.

**Zweryfikowane na żywo (Java 8080): 19/19 PASS.** Pokryte m.in.: camelCase
(createdAt, sku), 409 (logika spoza specu), 400+fieldErrors, 404, czyszczenie po sobie.

**Stan kroku 0: KOMPLETNY.** Fundament gotowy (kontrakt + testy parytetu na Javie).

### Krok 1 — szkielet .NET 9 (✅ ZWERYFIKOWANY NA ŻYWO)
Środowisko: **.NET SDK 9.0.314** dostępny.

Utworzono `src/main/dotnet/Aj.Api/` (projekt `Microsoft.NET.Sdk.Web`, net9.0)
— obok `src/main/java` i `src/main/frontend`, spójnie ze strukturą repo:
- Pakiety: **FastEndpoints 8.1.0**, **Npgsql.EntityFrameworkCore.PostgreSQL 9.0.4** +
  EF Design 9.0.8, **Dapper 2.1.79**, **OpenTelemetry** (Hosting/AspNetCore/EFCore/OTLP).
  Uwaga: EF/Npgsql 10.x są dla net10 — przypięto linię 9.x.
- `Program.cs`: FastEndpoints; **camelCase JSON** (kluczowe dla zgodności z Jackson);
  OTel traces+metrics (OTLP tylko gdy `OTEL_EXPORTER_OTLP_ENDPOINT`); SPA fallback
  (`UseStaticFiles` + `MapFallbackToFile`); `public partial class Program` dla testów.
- `Features/Health/HealthEndpoint.cs`: `GET /api/health` → `{"status":"UP"}` (wzorzec REPR).
- `src/main/dotnet/.gitignore`: bin/, obj/.

Zweryfikowane na żywo (port **8081** wg planu współistnienia):
- `dotnet build` → 0 błędów; app startuje, `Now listening on http://localhost:8081`.
- `GET /api/health` → `{"status":"UP"}` (200, camelCase, content-type application/json).
- **Test parytetu**: `BASE=http://localhost:8081 run-curl.sh` → health 2/2 PASS,
  categories FAIL (`POST → 405`, brak endpointu) — mechanizm wykrywania braków DZIAŁA:
  czerwone testy = precyzyjna lista TODO dla .NET.

**Stan kroku 1: KOMPLETNY** (szkielet + health zielony, parytet weryfikowalny na 8081).

### Konwencja struktury katalogów (wierność Javie)
Decyzja: foldery .NET odwzorowują pakiety Javy (feature-based, nie warstwowo).
Mapowanie pakiet→folder:
- `api/` → `Api/`, `category/` → `Categories/`, `product/` → `Products/`
- `core/` → `Core/`, `core/error/` → `Core/Error/`, `core/plugin/` → `Core/Plugin/`
- Folder=namespace; **liczba mnoga** dla Categories/Products — bo w C# namespace o tej
  samej nazwie co klasa (Category/Product) koliduje (Java tego nie ma: pakiet lowercase).
- Bez odpowiednika w Javie (artefakty EF): `Data/` (DbContext, interceptor, seed),
  `Migrations/`. `Program.cs` = `AjApplication.java`.

### Krok 2 — EF Migrations + warstwa danych (✅ ZWERYFIKOWANY NA ŻYWO)
Baza .NET: **aj_dotnet** (osobna od Javowej `aj`); seed odtworzony (decyzje ustalone).

Utworzono:
- Encje (wg struktury wyżej): `Categories/Category`, `Products/Product`,
  `Core/BaseEntity`, `Core/Plugin/{PluginDescriptor,PluginObject,EntityType}`.
- `Data/AjDbContext`: mapowanie 1:1 na schemat Liquibase — sekwencje (increment 1),
  JSONB (plugin_data/manifest/data), unikalne klucze, FK (DeleteBehavior.Restrict —
  brak kaskady, 409 obsłuży serwis), wszystkie indeksy (w tym entity-binding),
  enum jako string, **updated_at jako concurrency token** (= @Version).
  **timestamp without time zone** wymuszony na kolumnach czasowych (zgodność z Java
  LocalDateTime — Npgsql domyślnie dałby timestamptz).
- `Data/AuditInterceptor`: created_at/updated_at (= @CreatedDate/@Version);
  DateTimeKind.Unspecified (wymóg Npgsql dla timestamp without time zone).
- `Data/SeedData` + HasData: 5 kategorii + 14 produktów (= Liquibase 003).
- Migracja `InitialSchema` + ręczny GIN na plugin_data (EF nie generuje GIN).
- `dotnet-ef` 9.0.8 jako narzędzie lokalne (.config/dotnet-tools.json).

Zweryfikowane na żywo (porównanie aj ↔ aj_dotnet):
- **Wszystkie 4 tabele: kolumny IDENTYCZNE** (typ, nullability) — w tym timestamp fix.
- Indeksy zgodne (unikalne, FK, GIN, 4× entity-binding); różni się tylko nazwa PK
  (PK_categories vs categories_pkey — kosmetyka EF vs Postgres, bez wpływu na kontrakt).
- Seed: 5 kategorii + 14 produktów, te same nazwy.

**Stan kroku 2: KOMPLETNY** (schemat .NET wiernie odtworzony, zweryfikowany diffem).

### Krok 3 — pion Categories (✅ ZWERYFIKOWANY NA ŻYWO, 14/14)
Pełny pion CRUD + obsługa błędów. Struktura wg konwencji (folder Categories/, Core/Error/).

Utworzono:
- `Core/Error/`: EntityNotFoundException(404), BusinessConflictException(409),
  ErrorResponse (kształt = Java), GlobalExceptionHandler (IExceptionHandler →
  404/409/500; walidacja 400 obsługiwana przez FastEndpoints osobno).
- `Core/LocalDateTimeJsonConverter`: serializacja DateTime bez sufiksu Z (jak Java
  LocalDateTime) — patrz lekcja o czasie niżej.
- `Categories/`: CreateCategoryRequest+Validator, UpdateCategoryRequest+Validator
  (FluentValidation = @NotBlank @Size; komunikat "must not be blank" jak Java),
  CategoryResponse(+From), CategoryService, CategoryHasProductsException,
  CategoryEndpoints (5 endpointów REPR: List/Get/Create(201)/Update/Delete(204)).
- Program.cs: DI serwisu, UseExceptionHandler, camelCase + konwerter dat,
  ResponseBuilder walidacji → ErrorResponse z fieldErrors (kształt = Java).

Zweryfikowane na żywo (oba backendy równolegle, 8080 Java / 8081 .NET):
- **Categories: 14/14 testów kontraktu PASS** (CRUD, 404, 400+fieldErrors, camelCase).
  Pozostałe 5 FAIL to Products (krok 4, jeszcze nie ma — kaskada: 409 wymaga produktu).
- Parytet z Javą potwierdzony: kształt JSON identyczny, fieldErrors identyczne.

#### LEKCJA: semantyka czasu (created_at/updated_at) — WAŻNE dla kolejnych pionów
Problem wykryty: Java używa `LocalDateTime.now()` = **czas LOKALNY hosta** (np. 19:11 CEST),
zapisany jako `timestamp without time zone`. .NET początkowo używał `DateTime.UtcNow` (17:11).
Po usunięciu sufiksu Z dało to **UTC udający czas lokalny** — rozjazd 2h, mylący.
Rozwiązanie (Java = źródło prawdy): interceptor i ErrorResponse w .NET używają
**`DateTime.Now`** (czas lokalny, Kind=Unspecified) + LocalDateTimeJsonConverter (bez Z).
Zweryfikowano: oba backendy zwracają ten sam czas lokalny, identyczny format.
**Stosować w każdym kolejnym pionie** — nie używać UtcNow dla pól audytu.

**Stan kroku 3: KOMPLETNY** (Categories pełny, parytet z Javą zweryfikowany na żywo).

### Krok 4 — pion Products + filtry JSONB (Dapper) (✅ ZWERYFIKOWANY NA ŻYWO, 19/19)
Najtrudniejszy pion: CRUD + relacja Category + dynamiczne filtry JSONB.

Utworzono w `Products/`:
- Create/UpdateProductRequest + walidatory (FluentValidation = adnotacje Javy,
  w tym regex photoUrl ^https?://.* i Positive na price).
- ProductResponse (zagnieżdżony CategoryResponse + pluginData), ProductService (CRUD,
  relacja Category przez Include, 404 dla product i category).
- **DbProductQueryService (Dapper)** — odpowiednik jOOQ: JOIN products+categories,
  filtr category/search (ILIKE), sort whitelist (name/price/sku/createdAt, domyślnie
  created_at DESC), pluginFilters. Format filtra {pluginId}:{jsonPath}:{op}:{val},
  operatory eq/gt/lt/exists/bool. BEZPIECZEŃSTWO: pluginId/jsonPath walidowane regexem
  ^[a-zA-Z0-9_.-]+$ (idą do treści SQL), wartości jako parametry Dapper.
- ProductEndpoints (5 REPR: List z query params, Get, Create(201), Update, Delete(204)).
- Pakiet Npgsql.DependencyInjection (NpgsqlDataSource dla Dappera).

Naprawione w trakcie:
- DeleteBehavior.Restrict generuje SqlState **23001** (restrict_violation), nie 23503.
  CategoryService łapie teraz oba kody → 409 przy usuwaniu kategorii z produktem.

Zweryfikowane na żywo (Java 8080 / .NET 8081):
- **Testy kontraktu: 19/19 PASS** (Categories + Products komplet).
- **Filtry JSONB porównane 1:1 z Javą**: bool(true/false), gt, lt, eq, exists,
  search, category — wszystkie identyczne wyniki.
- Sort: zgodny dla unikalnych wartości. Przy REMISIE ceny (2 produkty po 179.99)
  kolejność różni się — to brak tie-breakera (Java też go nie ma, parseSortField =
  jedno pole), artefakt bazy nie kontraktu. Zachowanie wierne Javie (bez tie-breakera).

**Stan kroku 4: KOMPLETNY** (Products + filtry JSONB, parytet z Javą zweryfikowany).

### Krok 5 — pion Plugins (descriptor) (✅ ZWERYFIKOWANY NA ŻYWO, 36/36)
Zarządzanie deskryptorami wtyczek: manifest (upsert), enable/disable, list-only-enabled.

Utworzono w `Core/Plugin/`:
- PluginResponse (+From: wyciąga extensionPoints z manifestu JSONB, mapuje JsonElement),
  SetEnabledRequest, PluginDescriptorService (upload z walidacją, findAllEnabled,
  findById/findEnabledOrThrow, delete, setEnabled), PluginEndpoints (5 REPR).
- GlobalExceptionHandler: dodano **ArgumentException → 400** (= Javowy
  IllegalArgumentException). Walidacje manifestu (pluginId regex ^[a-zA-Z0-9_-]+$,
  name niepuste, url HTTP(S)) rzucają ArgumentException → 400.

KLUCZOWA NAPRAWA (dotyczy też kroków 6-7): **EnableDynamicJson() na NpgsqlDataSource**.
Bez tego Npgsql nie potrafi zapisać Dictionary<string,object> do kolumny jsonb
(InvalidCastException). Teraz jeden współdzielony NpgsqlDataSource (EF + Dapper) z
dynamic JSON — obsługuje manifest, plugin_data, plugin_objects.data.

Rozszerzono `contract-tests/run-curl.sh` o sekcję plugins (17 asercji: manifest upsert,
extensionPoints, enable/disable + list-only-enabled, walidacje 400×3, delete, 404).

Zweryfikowane na żywo (Java 8080 / .NET 8081):
- **Testy kontraktu: 36/36 PASS** na obu backendach (Categories + Products + Plugins).
- PluginResponse (z zagnieżdżonym extensionPoints) **IDENTYCZNY** Java vs .NET.

**Stan kroku 5: KOMPLETNY** (Plugins descriptor, parytet z Javą zweryfikowany).

### Krok 6 — plugin-data (namespacing JSONB per produkt) (✅ ZWERYFIKOWANY, 46/46)
Dane wtyczki przypięte do produktu (products.plugin_data JSONB), namespace per pluginId.

Utworzono w `Core/Plugin/`:
- PluginDataService: getData (pusty obiekt gdy brak), setData (podmiana TYLKO węzła
  pluginId — nowa instancja Dictionary by EF wykrył zmianę, jak new HashMap w Javie),
  removeData. Każda operacja wymaga plugin enabled (findEnabledOrThrow → 404 gdy disabled).
- PluginDataEndpoints: GET/PUT/DELETE /api/plugins/{pluginId}/products/{productId}/data
  (PUT zwraca echo zapisanego JSON-a, jak Java).

Rozszerzono contract-tests o sekcję plugin-data (12 asercji: pusty obiekt gdy brak,
set/get echo, namespacing (P2 nie widzi danych P1), disabled→404, remove, pusty po remove).

Zweryfikowane na żywo (Java 8080 / .NET 8081): **46/46 PASS na obu** (wszystkie piony
do tej pory). Namespacing JSONB i autoryzacja enabled identyczne Java vs .NET.

**Stan kroku 6: KOMPLETNY** (plugin-data, parytet z Javą zweryfikowany).

### Krok 7 — plugin-objects (CRUD + entity binding + filtry JSONB) (✅ 66/66)
Ostatni pion API: własne kolekcje wtyczki z wiązaniem do encji i filtrami JSONB.

Utworzono w `Core/Plugin/`:
- PluginObjectResponse (+From), DbPluginObjectQueryService (Dapper) — filtr po
  plugin_id/object_type/entity_type/entity_id + JSONB filter {jsonPath}:{op}:{val}
  (3 części, data->>'path'; jsonPath regex, wartości jako parametry).
- PluginObjectService (upsert po (pluginId,objectType,objectId); entityType/entityId
  oba-albo-nic = explicit binding/clear; enabled gate; 404), PluginObjectEndpoints
  (6 REPR: listByEntity cross-type, list typu, get, save upsert, delete; walidacje par).

NAPRAWA serializacji enum: **JsonStringEnumConverter** — System.Text.Json domyślnie
serializuje enum jako LICZBĘ (entityType→0), Java jako string ("PRODUCT", EnumType.STRING).
Dodany do FastEndpoints serializer. Stosować dla wszystkich enumów w API.

Rozszerzono contract-tests o sekcję plugin-objects (20 asercji: CRUD, upsert, entity
binding PRODUCT, list filtrowane po entity, listByEntity cross-type, filtry JSONB gt,
walidacje par entityType/entityId → 400, delete, 404).

Zweryfikowane na żywo (Java 8080 / .NET 8081):
- **Testy kontraktu: 66/66 PASS na obu** — CAŁY kontrakt API odtworzony.
- PluginObjectResponse (z entity binding) **IDENTYCZNY** Java vs .NET.

**Stan kroku 7: KOMPLETNY. WARSTWA API KOMPLETNA** — wszystkie endpointy z rozdz. 1
zaimplementowane i zweryfikowane parytetem z Javą (66/66).

### Krok końcowy — E2E z frontendem i wtyczkami (✅ ZWERYFIKOWANY)
Przełącznik dev + weryfikacja pełnego stosu przeciw .NET.

Zmiany:
- `vite.config.ts`: proxy `/api` czyta port z env `BACKEND_PORT` (domyślnie 8080).
- `start-dev.sh`: flaga `--backend=java|dotnet`. dotnet → port 8081, uruchamia
  `dotnet run` + frontend hosta w trybie dev (Vite proxy → 8081) + wtyczki.
  java → bez zmian (Spring Boot 8080, frontend ze static).
- `src/main/dotnet/.gitignore`: + wwwroot/ (artefakt buildu frontendu).

Zweryfikowane na żywo (frontend zbudowany → wwwroot .NET, serwer 8081):
- **Stos SPA+SDK+API: 12/12 OK** — `/` i `/products` → index.html (MapFallbackToFile);
  `/assets/plugin-sdk.js` (JS) i plugin-ui.css serwowane; `/api/*` działa; seed 14
  produktów; `/api/products/999999` → 404 JSON (NIE przechwycone przez SPA fallback).
- **Realny flow wtyczek: 11/11 OK** — rejestracja prawdziwych manifestów warehouse +
  box-size; warehouse w menu (extensionPoints); warehouse stock object z entity binding
  (save+list+odczyt); host-rendered filter (pluginFilter=warehouse:stock:bool:true);
  box-size plugin-data (wymiary). To dokładnie operacje SDK (postMessage→host→API).

Tryb produkcyjny .NET: frontend buduje się do wwwroot (cp z resources/static albo
zmiana outDir), .NET serwuje SPA+API z jednego portu — jak Spring Boot ze static.

## ════════ MIGRACJA WARSTWY API KOMPLETNA ════════
Wszystkie endpointy odtworzone, 66/66 testów kontraktu PASS na obu backendach,
E2E z frontendem i wtyczkami zweryfikowane. Frontend i wtyczki działają przeciw .NET
bez zmian (gadają względnym /api; kontrakt: ścieżki, kształty, kody, SPA routing,
serwowanie SDK — wszystko zgodne z Javą).

### Opcjonalne / przyszłe
- Cutover: po decyzji biznesowej usunąć Javę (src/main/java, Liquibase, baza aj),
  przenieść generację openapi.yaml na .NET (Swashbuckle/NSwag) — patrz rozdz. 13f.
- Automatyzacja buildu frontendu do wwwroot .NET (odpowiednik frontend-maven-plugin).
- OTel collector w compose (eksport traces/metrics).
- Pliki *.hurl (obecnie pokrycie przez run-curl.sh; oba w contract-tests).

**Następne (krok 2-3)**:
- Krok 2: EF Migrations — schemat od zera (categories, products, plugins, plugin_objects)
  na osobnej bazie .NET (np. `aj_dotnet`), zgodnie z decyzją o osobnych bazach.
- Krok 3: pion **Categories** (encja, DbContext, FastEndpoints CRUD, FluentValidation,
  exception→ErrorResponse) → zazielenić `categories` w `run-curl.sh` na 8081.
- Dopisać do contract-tests pozostałe piony: products, plugins, plugin-data, plugin-objects.
- Przełącznik dev: `start-dev.sh --backend=java|dotnet` + Vite proxy port z env.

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
