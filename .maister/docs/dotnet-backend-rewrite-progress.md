# Postęp prac: migracja backendu na .NET 9

> Dziennik wykonania. Plan (decyzje, kontrakt, mapowania, ryzyka) w osobnym pliku:
> [`dotnet-backend-rewrite-plan.md`](./dotnet-backend-rewrite-plan.md).

## ════════ MIGRACJA WARSTWY API KOMPLETNA (bazowy kontrakt, module-2) ════════
Wszystkie endpointy odtworzone, **66/66 testów kontraktu PASS na obu backendach**,
E2E z frontendem i wtyczkami zweryfikowane. Frontend i wtyczki działają przeciw .NET
bez zmian (gadają względnym /api; kontrakt: ścieżki, kształty, kody, SPA routing,
serwowanie SDK — wszystko zgodne z Javą).

> 📍 **Stan parytetu po modułach:** bazowy kontrakt API (`module-2`) ✅ pełny parytet
> (`module-2-dotnet`). Kolejne moduły oryginału (`module-3` auth/JWT, …) — patrz sekcja
> **„Migracje modułów oryginału"** niżej. Przepływ gitowy: plan rozdz. 15.

| Krok | Zakres | Status | Testy |
|------|--------|--------|-------|
| 0 | springdoc + kontrakt + testy kontraktu | ✅ | 19/19 (Java) |
| 1 | szkielet .NET 9 (FastEndpoints/EF/Dapper/OTel/SPA) | ✅ | health 2/2 |
| 2 | EF Migrations + warstwa danych (schemat 1:1, seed) | ✅ | diff schematu |
| 3 | pion Categories (CRUD + błędy) | ✅ | 14/14 |
| 4 | pion Products + filtry JSONB (Dapper) | ✅ | 19/19 |
| 5 | pion Plugins (descriptor) | ✅ | 36/36 |
| 6 | plugin-data (namespacing JSONB) | ✅ | 46/46 |
| 7 | plugin-objects (entity binding + filtry JSONB) | ✅ | 66/66 |
| końcowy | przełącznik dev + E2E (frontend + wtyczki) | ✅ | 12/12 + 11/11 |

### Pozostało (opcjonalne / przyszłe)
- Cutover: po decyzji biznesowej usunąć Javę (src/main/java, Liquibase, baza aj),
  przenieść generację openapi.yaml na .NET (Swashbuckle/NSwag) — patrz plan rozdz. 13f.
- **Serwowanie frontu w prod: build vite → wwwroot (.NET)** — odpowiednik Javowego
  `frontend-maven-plugin`. KONTEKST (dev vs prod):
  - **Dev** (start-dev.sh): frontend serwuje Vite (:5173) z proxy /api → backend; .NET to
    tylko API. `wwwroot` NIE istnieje i nie musi — `:8081/` daje 404, to normalne (warning
    "WebRootPath not found" też). SPA bierzemy z :5173.
  - **Prod**: jeden serwer .NET serwuje SPA (`/`, `/login` → index.html) + API z jednego portu.
    Wymaga `wwwroot/` ze zbudowanym frontem. `MapFallbackToFile("index.html").AllowAnonymous()`
    już gotowe (3e); brakuje tylko mechanizmu wkładającego front do wwwroot.
  - **Wzorzec Javy do odtworzenia** (`pom.xml`): `frontend-maven-plugin` przy buildzie robi
    node+npm install → `npm run build`; `vite.config.ts` ma `outDir: '../resources/static'`.
    Build Javy automatycznie wkłada front do static → jar serwuje go sam.
  - **Plan .NET**: MSBuild target w `Aj.Api.csproj` (np. `BeforeTargets="Build"` w Release):
    `npm ci` + `npm run build` w `src/main/frontend` z outDir → `wwwroot` projektu .NET
    (albo `vite build` do resources/static + kopiowanie). `wwwroot/` zostaje w `.gitignore`
    (już jest — artefakt buildu). UWAGA: czyścić cache `obj/.../staticwebassets*` jeśli
    wwwroot bywa tworzony/usuwany ręcznie — inaczej `DirectoryNotFoundException` przy starcie.
- OTel collector w compose (eksport traces/metrics).
- Pliki *.hurl (obecnie pokrycie przez run-curl.sh; oba w contract-tests).

---

## ════════ MIGRACJE MODUŁÓW ORYGINAŁU ════════
> Po ukończeniu bazowego kontraktu (module-2) oryginał (Java/React) rozwija się dalej
> tagami `module-N`. Każdy moduł wciągamy na `feature/net` (`git merge`) i odwzorowujemy
> jego backend w .NET. Przepływ gitowy i mapowanie tagów: **plan rozdz. 15**.

| Moduł | Zakres | Merge do gałęzi | Migracja .NET | Tag .NET |
|-------|--------|-----------------|---------------|----------|
| module-2 | bazowy kontrakt API | (baza gałęzi) | ✅ 66/66 | `module-2-dotnet` |
| module-3 | auth: Spring Security + JWT, role/permissions, plugin ai-description | ✅ `db7992c` | ✅ 89/89 (oba backendy) | `module-3-dotnet` |

### module-3 — merge wykonany (migracja .NET: TODO)
Zmergowano tag `module-3` do `feature/net` (commit `db7992c`). Wciągnięty zakres oryginału:
- **Backend Java (do odwzorowania w .NET):** `AuthController` (`POST /api/auth/login`),
  `JwtTokenProvider`, `JwtAuthenticationFilter`, `SecurityConfiguration`, encja `User` +
  `UserRepository`, `Permission`, `CustomUserDetailsService`, migracja `008-create-users-table`,
  konfiguracja JWT/CORS w `application.properties`, zależności `spring-boot-starter-security`
  + `jjwt-*` w `pom.xml`.
- **Frontend (współdzielony, działa od razu — czeka na endpointy .NET):** `LoginPage`,
  `auth/AuthContext`, `auth/AuthGuard`, zmiany w `client.ts` (nagłówek Authorization),
  `router.tsx`, `PluginMessageHandler` (auth w SDK), `host-app.ts`.
- **Plugin ai-description** (Next.js + BAML/LiteLLM) — osobny obszar, ocena zakresu osobno.

Konflikt rozwiązany: `application.properties` (zachowano oba bloki — springdoc z migracji .NET
+ JWT/CORS/Liquibase z module-3). `pom.xml` zmergowany auto (springdoc + security/jjwt obok siebie).

**Konsekwencja:** dopóki .NET nie ma auth, front module-3 nie zadziała przeciw .NET
(`POST /api/auth/login` → 404, brak ochrony tras). To kolejny pion parytetu.

**Decyzje (ustalone z właścicielem):**
- Backend **nie przełącza się dynamicznie** — uruchamiamy Javę ALBO .NET (osobne bazy/sesje).
  Token wydaje i waliduje ten sam backend; wymienność Java↔.NET nie jest wymagana.
- **Users + seed odtworzone z migracji 008** — te same konta (`viewer`/`editor`/`admin`)
  z **identycznymi hashami `$2b$`** i permissionami (parytet danych logowania).

**Kontrakt auth i mapowanie Spring Security → ASP.NET: plan rozdz. 16.**

**Plan wykonania (6 pod-kroków, każdy weryfikowalny — wzorzec pionów 3–7):**
- [x] **3a. Schemat + model** ✅ — EF Migration `Users` (users + user_permissions, FK CASCADE,
  user_seq) + encje `User`/`UserPermission`/`Permission` (enum string). Seed `viewer`/`editor`/`admin`
  z hashami `$2b$` z 008 + setval seq. Pakiet `BCrypt.Net-Next 4.2.0`.
  **Zweryfikowane diffem na aj_dotnet:** schemat 1:1 z Liquibase 008 (kolumny, uk_users_username,
  PK złożony user_permissions, FK CASCADE), seed 3 userów z tymi samymi hashami i permissionami,
  user_seq=3 po setval. Uwaga: `@ElementCollection<Permission>` → EF nie mapuje kolekcji gołych
  enumów (value type) przez OwnsMany; rozwiązane przez owned entity `UserPermission` (klasa).
- [x] **3b. JWT provider** ✅ — `Core/Security/JwtTokenProvider` + `JwtOptions` (sekcja App:Jwt
  w appsettings, sekret Base64 = ten sam co Java). Gen/walidacja HS256 przez
  `Microsoft.IdentityModel.JsonWebTokens`; `GenerateToken(username, permissions)` →
  sub + claim `permissions` (lista stringów) + iat/exp(24h); `ParseTokenAsync` → (username, permissions)
  albo null. Pakiet `Microsoft.AspNetCore.Authentication.JwtBearer 9.0.8` (potrzebny w 3d).
  **Zweryfikowane:** header `{alg:HS256,typ:JWT}`, payload `sub/permissions[]/iat/exp` jak Java,
  round-trip VALID. Drobna różnica: .NET dodaje claim `nbf` (nieszkodliwy, front nie parsuje payloadu).
- [x] **3c. Login endpoint** ✅ — `Api/AuthEndpoints` (`POST /api/auth/login`, `AllowAnonymous`) +
  `Api/LoginRequest`+Validator + `Api/LoginResponse` + `Users/UserService` (EF lookup z Include
  permissions → `BCrypt.Net.BCrypt.Verify`). 200 `{token}` / 401 `ErrorResponse` (jawnie, jak
  BadCredentials w Javie) / 400 fieldErrors. Wydzielono `Core/Error/ErrorJson.Options` (camelCase +
  LocalDateTimeJsonConverter) — wspólne dla GlobalExceptionHandler i login 401.
  **Zweryfikowane na żywo (8081):** admin/viewer/editor → 200+token (BCrypt $2b z seedu pasuje do
  admin123/viewer123/editor123); złe hasło i nieistniejący user → 401 ErrorResponse; brak pola → 400
  fieldErrors. Payload tokenu admin: sub + permissions[] jak Java. Hasła testowe z docs module-3.
- [x] **3d. JWT bearer + authorization** ✅ — `Core/Security/AuthSetup.AddAjAuthentication`:
  `AddJwtBearer` (**`MapInboundClaims=false`** — inaczej permissions/sub mapują się na URI WS-*),
  walidacja kluczem z JwtOptions, `RoleClaimType=permissions`. Policy READ/EDIT/PLUGIN_MANAGEMENT
  (`RequireClaim("permissions", ...)`) w `AuthPolicies`. JwtBearerEvents: OnChallenge→401, OnForbidden
  →403, oba `ErrorResponse` (ErrorJson.Options). `UseAuthentication/UseAuthorization` przed FastEndpoints.
  **Zweryfikowane (8081):** istniejące testy 80/80 (infrastruktura pasywna — endpointy wciąż
  AllowAnonymous); poprawny token→200 (rozpoznany), błędny token→200 na anon (nie blokuje bez policy),
  brak→200. Egzekwowanie 401/403 włączy się w 3e (nałożenie policy na endpointy).
- [x] **3e. Ochrona endpointów** ✅ — `Policies(...)` na 22 endpointach wg mapy z
  `SecurityConfiguration`: GET categories/products/plugins/objects/data → READ; mutacje
  categories/products + PUT/DELETE objects/data → EDIT; manifest/enabled/delete plugin →
  PLUGIN_MANAGEMENT. Publiczne (AllowAnonymous): login + health. SPA fallback `.AllowAnonymous()`
  (jak Java permitAll dla nie-/api — bez tego /login wymagałby tokenu w trybie wwwroot).
  **run-curl.sh rozszerzony**: helper `code` wstrzykuje `Authorization: Bearer` (admin po
  zalogowaniu — ma komplet uprawnień), `code_as`/`login_token` do testów ról. Sekcja
  `authorization` (9 asercji): brak tokenu→401 "Authentication required", health publiczny,
  viewer GET→200/POST→403 "Access denied", editor manifest→403, zły token→401.
  **89/89 PASS na .NET** (80 pionów z tokenem admina + 9 auth/authorization).
  Zweryfikowano też (symulacja wwwroot): SPA `/` i `/login` → 200 bez tokenu, `/api/*` → 401.
- [x] **3f. Weryfikacja E2E + parytet** ✅ — **89/89 PASS na OBU backendach** (Java 8080 + .NET 8081).
  Java module-3 uruchomiona (rebuild jara + Liquibase domigrował bazę `aj`: changeset 008-seed-users,
  9 rows). E2E flow auth przeciw .NET: brak tokenu→401, login→token, viewer READ→200/EDIT→403,
  viewer perms domenowe=[READ], admin PLUGIN_MANAGEMENT→200.
  - **ROZJAZD wykryty przez testy parytetu (i rozwiązany):** Java (Spring Security 7) wstrzykuje
    do claimu `permissions` artefakt frameworka **`FACTOR_PASSWORD`** (każdy user, przy logowaniu
    hasłem — `DaoAuthenticationProvider`/`FactorGrantedAuthority`, budowane w runtime; NIE ma go
    w kodzie ani w danych). Nie jest to uprawnienie domenowe — front go nie czyta (Sidebar sprawdza
    tylko PLUGIN_MANAGEMENT). Decyzja: traktować jako szum frameworka spoza kontraktu domenowego;
    test filtruje `FACTOR_*` przed porównaniem permissionów. .NET emituje czyste uprawnienia.
  - Uruchamianie Javy: `java -jar target/aj-*.jar --spring.docker.compose.enabled=false
    --spring.datasource.url=...aj --spring.liquibase.contexts=dev` (context dev = seed userów).

**STAN MODUŁU 3 (auth): KOMPLETNY.** Cała logika auth odtworzona w .NET z parytetem do Javy
(89/89 oba backendy). Pozostaje opcjonalnie: E2E w realnej przeglądarce (klikanie LoginPage)
oraz plugin ai-description (osobny obszar).

**Testy kontraktu (auth):** sekcja `auth` dodana do `contract-tests/run-curl.sh` (15 asercji:
login admin/viewer/editor→200+token, payload sub/permissions[], viewer=[READ], złe hasło→401
ErrorResponse, nieistniejący user→401, brak pola→400 fieldErrors). **80/80 PASS na .NET (8081)**
(było 66 + 14 auth). Pokrywa 3a–3c: 3a pośrednio (BCrypt $2b z seedu weryfikuje *123 + permissiony),
3b (kształt tokenu), 3c (login). Userzy z migracji = część kontraktu (NIE self-seeding).
- **Parytet na Javie odłożony do 3f**: baza `aj` nie ma jeszcze tabeli users (stary stan przed
  module-3) — wymaga rebuild jara + migracji Liquibase 008. Zrobimy łącznie w 3f.
- **UWAGA dla 3d/3e**: gdy autoryzacja zacznie chronić endpointy, `run-curl.sh` musi się NAJPIERW
  zalogować (admin) i przekazywać `Authorization: Bearer` we WSZYSTKICH żądaniach — inaczej
  istniejące 66 testów dostanie 401. Rozszerzyć runner o token + dodać testy 401(brak)/403(zły permission).

**Plugin ai-description** (Next.js/BAML/LiteLLM) — osobny obszar, nie backend .NET; ocena zakresu osobno.

---

## Konwencja struktury katalogów (wierność Javie)
Decyzja: foldery .NET odwzorowują pakiety Javy (feature-based, nie warstwowo).
Mapowanie pakiet→folder:
- `api/` → `Api/`, `category/` → `Categories/`, `product/` → `Products/`
- `core/` → `Core/`, `core/error/` → `Core/Error/`, `core/plugin/` → `Core/Plugin/`
- Folder=namespace; **liczba mnoga** dla Categories/Products — bo w C# namespace o tej
  samej nazwie co klasa (Category/Product) koliduje (Java tego nie ma: pakiet lowercase).
- Bez odpowiednika w Javie (artefakty EF): `Data/` (DbContext, interceptor, seed),
  `Migrations/`. `Program.cs` = `AjApplication.java`.

---

## Krok 0 — springdoc w Javie (✅ ZWERYFIKOWANY NA ŻYWO, JDK 25)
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
- Kontrakt pokrywa wszystkie endpointy z planu rozdz. 1 i wszystkie DTO z rozdz. 2.

Uwaga operacyjna (uruchamianie lokalnie):
- `./mvnw spring-boot:run` korzysta z `spring-boot-docker-compose` (auto-datasource).
- Uruchomienie z jara wymaga jawnego datasource + wyłączenia compose, np.:
  `java -jar target/aj-*.jar --spring.docker.compose.enabled=false
   --spring.datasource.url=jdbc:postgresql://localhost:5432/aj
   --spring.datasource.username=aj --spring.datasource.password=aj`
- **NIE** uruchamiać `spring-boot:run` z `-Dskip.jooq.generation=true` — bez codegenu
  klasy `Db*QueryService` (import `pl.devstyle.aj.jooq.*`) się nie kompilują.

## Krok 0 — testy kontraktu (✅ ZAZIELENIONE NA JAVIE)
Decyzje: narzędzie **Hurl** (pliki `*.hurl`, język-agnostyczne, CI-friendly);
spec NIE wzbogacany o kody błędów teraz — logikę błędów pokrywają testy ręczne.

Utworzono `contract/contract-tests/`:
- `README.md` — konwencje + zasady izolacji od stanu bazy (plan rozdz. 13.c.1).
- `health.hurl` — smoke `/api/health`.
- `categories.hurl` — **WZORZEC**: pełny pion (CRUD, 201/204, 409 przy usuwaniu
  kategorii z produktem, 404, 400+fieldErrors, camelCase, self-seeding, capture ID).
- `run-curl.sh` — fallback runner (curl+jq) bez instalacji Hurla, smoke+Categories.

**Zweryfikowane na żywo (Java 8080): 19/19 PASS.** Pokryte m.in.: camelCase
(createdAt, sku), 409 (logika spoza specu), 400+fieldErrors, 404, czyszczenie po sobie.

**Stan kroku 0: KOMPLETNY.** Fundament gotowy (kontrakt + testy parytetu na Javie).

## Krok 1 — szkielet .NET 9 (✅ ZWERYFIKOWANY NA ŻYWO)
Środowisko: **.NET SDK 9.0.314** dostępny.

Utworzono `src/main/dotnet/Aj.Api/` (projekt `Microsoft.NET.Sdk.Web`, net9.0)
— obok `src/main/java` i `src/main/frontend`, spójnie ze strukturą repo:
- Pakiety: **FastEndpoints 8.1.0**, **Npgsql.EntityFrameworkCore.PostgreSQL 9.0.4** +
  EF Design 9.0.8, **Dapper 2.1.79**, **OpenTelemetry** (Hosting/AspNetCore/EFCore/OTLP).
  Uwaga: EF/Npgsql 10.x są dla net10 — przypięto linię 9.x.
- `Program.cs`: FastEndpoints; **camelCase JSON** (kluczowe dla zgodności z Jackson);
  OTel traces+metrics (OTLP tylko gdy `OTEL_EXPORTER_OTLP_ENDPOINT`); SPA fallback
  (`UseStaticFiles` + `MapFallbackToFile`); `public partial class Program` dla testów.
- `Api/HealthEndpoint.cs`: `GET /api/health` → `{"status":"UP"}` (wzorzec REPR).
- `src/main/dotnet/.gitignore`: bin/, obj/.

Zweryfikowane na żywo (port **8081** wg planu współistnienia):
- `dotnet build` → 0 błędów; app startuje, `Now listening on http://localhost:8081`.
- `GET /api/health` → `{"status":"UP"}` (200, camelCase, content-type application/json).
- **Test parytetu**: `BASE=http://localhost:8081 run-curl.sh` → health 2/2 PASS,
  categories FAIL (`POST → 405`, brak endpointu) — mechanizm wykrywania braków DZIAŁA:
  czerwone testy = precyzyjna lista TODO dla .NET.

**Stan kroku 1: KOMPLETNY** (szkielet + health zielony, parytet weryfikowalny na 8081).

## Krok 2 — EF Migrations + warstwa danych (✅ ZWERYFIKOWANY NA ŻYWO)
Baza .NET: **aj_dotnet** (osobna od Javowej `aj`); seed odtworzony (decyzje ustalone).

Utworzono:
- Encje (wg konwencji struktury): `Categories/Category`, `Products/Product`,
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
- Migracja `InitialSchema` + ręczny GIN na plugin_data (EF nie generuje GIN)
  + setval sekwencji po seedzie (HasData wstawia jawne id, nie rusza sekwencji).
- `dotnet-ef` 9.0.8 jako narzędzie lokalne (.config/dotnet-tools.json).

Zweryfikowane na żywo (porównanie aj ↔ aj_dotnet):
- **Wszystkie 4 tabele: kolumny IDENTYCZNE** (typ, nullability) — w tym timestamp fix.
- Indeksy zgodne (unikalne, FK, GIN, 4× entity-binding); różni się tylko nazwa PK
  (PK_categories vs categories_pkey — kosmetyka EF vs Postgres, bez wpływu na kontrakt).
- Seed: 5 kategorii + 14 produktów, te same nazwy.

**Stan kroku 2: KOMPLETNY** (schemat .NET wiernie odtworzony, zweryfikowany diffem).

## Krok 3 — pion Categories (✅ ZWERYFIKOWANY NA ŻYWO, 14/14)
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
- Parytet z Javą potwierdzony: kształt JSON identyczny, fieldErrors identyczne.

### LEKCJA: semantyka czasu (created_at/updated_at) — WAŻNE dla kolejnych pionów
Problem wykryty: Java używa `LocalDateTime.now()` = **czas LOKALNY hosta** (np. 19:11 CEST),
zapisany jako `timestamp without time zone`. .NET początkowo używał `DateTime.UtcNow` (17:11).
Po usunięciu sufiksu Z dało to **UTC udający czas lokalny** — rozjazd 2h, mylący.
Rozwiązanie (Java = źródło prawdy): interceptor i ErrorResponse w .NET używają
**`DateTime.Now`** (czas lokalny, Kind=Unspecified) + LocalDateTimeJsonConverter (bez Z).
Zweryfikowano: oba backendy zwracają ten sam czas lokalny, identyczny format.
**Stosować w każdym kolejnym pionie** — nie używać UtcNow dla pól audytu.

**Stan kroku 3: KOMPLETNY** (Categories pełny, parytet z Javą zweryfikowany na żywo).

## Krok 4 — pion Products + filtry JSONB (Dapper) (✅ ZWERYFIKOWANY NA ŻYWO, 19/19)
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

## Krok 5 — pion Plugins (descriptor) (✅ ZWERYFIKOWANY NA ŻYWO, 36/36)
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

## Krok 6 — plugin-data (namespacing JSONB per produkt) (✅ ZWERYFIKOWANY, 46/46)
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

## Krok 7 — plugin-objects (CRUD + entity binding + filtry JSONB) (✅ 66/66)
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

**Stan kroku 7: KOMPLETNY. WARSTWA API KOMPLETNA** — wszystkie endpointy z planu rozdz. 1
zaimplementowane i zweryfikowane parytetem z Javą (66/66).

## Krok końcowy — E2E z frontendem i wtyczkami (✅ ZWERYFIKOWANY)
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

**Stan kroku końcowego: KOMPLETNY.**

---

## Lekcje / pułapki napotkane (skondensowane)
- **camelCase JSON** — bez tego frontend dostaje null wszędzie (#1 ryzyko).
- **czas lokalny vs UTC** — DateTime.Now (nie UtcNow) + bez sufiksu Z = jak Java LocalDateTime.
- **EnableDynamicJson** — wymagane, by Npgsql zapisał Dictionary→jsonb (manifest/plugin_data/objects).
- **enum jako string** — JsonStringEnumConverter (domyślnie liczba; Java EnumType.STRING).
- **SqlState 23001** (restrict_violation, nie 23503) przy DeleteBehavior.Restrict → 409.
- **setval sekwencji** po HasData seed — inaczej PK violation przy 1. insert aplikacji.
- **kody 201/204** — jawnie (nie domyślne 200).
- **SPA fallback** — /api 404 musi wracać JSON, nie index.html.
- **SQL injection w ścieżce JSON** — regex na pluginId/jsonPath, wartości jako parametry.
