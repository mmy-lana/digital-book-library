# Digital Book Library — Architecture

> **As-built note (added for publication).** This is the design record; the code is authoritative
> where the two differ. The as-built stack is **.NET 10** (`net10.0`) with EF Core 10 and SQLite,
> Angular **22.3**, xunit tests in `apps/backend-tests`, and a CI workflow at
> `.github/workflows/ci.yml` (api tests + frontend tests/build). Swagger UI is mapped in every
> environment. See `README.md` for the as-built overview.

```
digital-book-library/
├── turbo.json                     # Task graph: build, dev, lint, test, e2e
├── package.json                   # pnpm workspaces, shared tooling
├── pnpm-workspace.yaml
├── apps/
│   ├── frontend/                  # Angular SPA (Angular CLI latest, standalone components + signals)
│   │   ├── src/app/
│   │   │   ├── core/              # interceptors, api client, error handler, feature store factories
│   │   │   ├── features/
│   │   │   │   ├── catalog/       # Feature Module 1: browse/search/detail
│   │   │   │   └── reading/       # Feature Module 2: reading lists + reviews
│   │   │   ├── shared/ui/         # design-system primitives (Button, BookCard, RatingStars, …)
│   │   │   └── app.routes.ts
│   │   └── proxy.conf.json        # /api → http://localhost:8106
│   └── backend/                   # ASP.NET Core Web API (latest, controller-based)
│       ├── Controllers/           # AuthController, AuthorsController, BooksController,
│       │                          # ReadingListsController, ReviewsController, AdminController
│       ├── Services/              # business logic, orchestrates repositories
│       ├── Repositories/          # repository interfaces + EF Core implementations
│       ├── Data/                  # LibraryDbContext, entity configurations, migrations, seeding
│       ├── Contracts/             # request/response models, ApiResponseEnvelope<T>, enums
│       ├── Middleware/            # error handling, request logging, rate limiting
│       └── appsettings.json       # connection string: Data Source=library.db
├── packages/
│   └── shared/                    # shared TS DTOs mirrored from backend Contracts (types only,
│                                  # consumed by frontend via workspace import `@db/shared`)
└── docker/
    ├── backend.Dockerfile         # multi-stage build → Kestrel on 8106
    ├── frontend.Dockerfile        # build → static assets served by nginx on 5106
    ├── nginx.conf                 # SPA fallback + /api reverse proxy to backend:8106
    └── docker-compose.yml         # services: frontend, backend; DB is embedded — no DB service
```

Turborepo tasks:
- `dev:frontend` → `pnpm --filter frontend start` (Angular dev server, port 5106)
- `dev:backend` → `dotnet run --project apps/backend` (Kestrel, port 8106)
- `build` → parallel frontend production build + backend publish; `lint`, `test` per app.

## 2. Ports

| Concern   | Value                        | Notes                                                          |
|-----------|------------------------------|----------------------------------------------------------------|
| Frontend  | http://localhost:5106        | Angular dev server / nginx in Docker                           |
| Backend   | http://localhost:8106        | ASP.NET Core Kestrel; Swagger UI at http://localhost:8106/swagger |
| Database  | Embedded SQLite file         | `library.db` opened in-process via EF Core SQLite provider. **No external DB port exists, none is exposed in docker-compose, and no connection string references a host:port.** Turso is accessed as an embedded SQLite-compatible file database; backup/replication config may later point at a remote Turso URL via env var, but local development never requires a database server. |

## 3. Toolchain

- **Node + pnpm:** latest Node LTS with pnpm workspaces; Angular CLI latest (`@angular/cli`, `@angular/core`).
- **.NET:** dotnet CLI with ASP.NET Core latest (`net8.0`-or-latest wording: "latest LTS SDK"); controller-based Web API, `[ApiController]`, attribute routing.
- **EF Core:** EF Core latest with the SQLite provider (`Microsoft.EntityFrameworkCore.Sqlite`), code-first migrations, `EnsureCreated`/migrate-on-startup, seeding via `DbInitializer`.
- **OpenAPI:** Swashbuckle (latest) exposing OpenAPI JSON and Swagger UI at `/swagger`, annotated with `OperationFilter` for the ApiResponseEnvelope wrapper.
- **Validation:** DataAnnotations + FluentValidation (latest) on request models; automatic 400 ProblemDetails from `[ApiController]`.
- **Testing:** Angular latest (Jest/Vitest-style unit + Playwright e2e); xUnit + EF Core SQLite in-memory/file provider for backend.

## 4. Repository Pattern Layering

Strict one-way dependency flow — controllers never touch the DbContext:

```
Controllers (thin: model binding, route, status codes)
    ↓
Services (business rules, availability transitions, review validation, transactions)
    ↓
Repositories (interface + EF Core implementation; all IQueryable/filter/pagination logic)
    ↓
LibraryDbContext (EF Core, SQLite provider)
```

- `IBookRepository` / `BookRepository`, `IAuthorRepository` / `AuthorRepository`, `IReadingListRepository` / `ReadingListRepository`, `IReviewRepository` / `ReviewRepository`, `IUserRepository` / `UserRepository`.
- Repositories return domain entities; services map to response DTOs.
- Unit of work: `LibraryDbContext` owns transactions. Services use `await using var tx = await db.Database.BeginTransactionAsync()` when multiple aggregates change (e.g., creating a reading list + first item; deleting a book + cascades). Repositories accept the scoped DbContext — never construct their own.
- Pagination is repository-owned: each list method takes `PageRequest { page, pageSize }` and returns `PagedResult<T> { items, page, pageSize, totalCount, totalPages }`.

## 5. Global Data Layer

### 5.1 Backend envelope

Every successful or failed endpoint returns the unified envelope (wrapped via a shared `OkEnvelope`/`ErrorEnvelope` helper or an `IActionResult` extension):

```json
{
  "success": true,
  "data": { },
  "error": null,
  "meta": { "page": 1, "pageSize": 12, "totalCount": 248, "totalPages": 21, "requestId": "b7f3…" }
}
```

- `error` uses `{ code, message, details? }`; codes are stable strings (`VALIDATION_ERROR`, `NOT_FOUND`, `UNAUTHORIZED`, `FORBIDDEN`, `CONFLICT`, `RATE_LIMITED`, `INTERNAL`).
- `meta` always carries `requestId` (generated by error-handling middleware) for log correlation; list endpoints add pagination fields.

### 5.2 Frontend stores

- Angular signals-based store factory: `createStore<T>(fetcher)` exposes `signal` state `{ status: 'idle' | 'loading' | 'ready' | 'error', data?: T, error?: ApiError }` plus `refresh()`, `loadMore()` (cursor/page append), and `select()` projections.
- `HttpClient` interceptor chain: `authInterceptor` (attach JWT), `envelopeInterceptor` (unwrap `ApiResponseEnvelope<T>`; throw typed `ApiError` on `success === false`), `retryInterceptor` (1 retry on 502/503 only), `loadingInterceptor` (increments a signal counter consumed by a global progress indicator).
- All server errors funnel to a global `ErrorHandler` that maps `ApiError` → toast + store error state; never silent catches.

### 5.3 Transactions & consistency

- SQLite is single-writer: all writes are short transactions; `busy_timeout` connection string parameter set (e.g., `Cache=Shared;busy_timeout=5000`).
- Availability transitions (below) are enforced inside the same transaction as the triggering write, guarded by optimistic concurrency (`xmin`-style row version column `row_version BLOB` on `books` and `reading_list_items`).

## 6. Security

- **JWT auth:** ASP.NET Core JWT bearer (latest). Access token 15 min, refresh token 7 days stored httpOnly cookie scoped to `/api/auth/refresh`. Roles: `Reader`, `Admin`. Password hashing with PBKDF2 (or latest ASP.NET identity primitives) — never plaintext.
- **Token types (SEC-05):** access and refresh tokens share key/issuer/audience, so `token_type` (`access` | `refresh`) is the only thing that separates them. `POST /api/auth/refresh` only accepts a `refresh` token (`TokenService.ValidateRefreshToken`); `ValidateAccessToken` rejects `refresh` tokens; and the JwtBearer handler rejects `token_type=refresh` in `OnTokenValidated`, so a 7-day refresh token cannot be used as a bearer credential. Access tokens minted before this change carry no `token_type` claim and are still treated as access tokens. Tests: `apps/backend-tests/TokenServiceTests.cs` (9 xunit tests).
- **Refresh cookie transport (SEC-06):** the cookie used to be hard-coded `Secure = false` (local http). Set `Jwt__RefreshCookieSecure=true` in a TLS deployment; `Jwt:RefreshCookieSecure` in `appsettings.json` stays `false` so the local http compose stack keeps working.
- **Signing key (SEC-01):** `Jwt:Key` is a committed development value; `Program.cs` refuses to start outside `Development` when it is still that value or shorter than 32 bytes. Set `Jwt__Key` in any deployment.
- **CORS:** policy explicitly allowing origin `http://localhost:5106` (and `http://localhost:5106` only in dev); allowed methods `GET, POST, PUT, PATCH, DELETE, OPTIONS`; allowed headers `Authorization, Content-Type`; credentials enabled (refresh cookie). No wildcard origins.
- **Rate limiting:** .NET rate limiting middleware (latest) — sliding window 100 req/min per IP for reads, fixed window 10 req/min for auth endpoints, 5 req/min for review writes; 429 responses return the envelope with `RATE_LIMITED`.
- **Error handling:** global exception-handling middleware + `GlobalExceptionFilter` (`IExceptionFilter`) mapping `AppException` subtypes to status codes; unhandled exceptions → 500 with `INTERNAL` code and `requestId`, never stack traces to clients.
- Additional hardening: `X-Content-Type-Options: nosniff`, strict model binding (no overposting — request DTOs only), input length limits on search and free-text fields, and parameterized queries guaranteed by EF Core LINQ (no raw SQL string concatenation).

## 7. Frontend Shell

- Standalone components + lazy `provideRouter` routes: `/` (catalog), `/books/:id`, `/lists`, `/lists/:id`, `/admin`; route-level `loadComponent`.
- Global layout: sticky paper-white header with `SearchBar`, `ThemeToggle` (light/dark via `prefers-color-scheme`), and a `Drawer` for reading lists on mobile.
- Responsive strategy detailed in specs/02; verification matrix detailed in Tasks 5.

---

## Runtime & dependency notes (2026-12-26)

- **.NET 10 LTS:** both `DigitalBookLibrary.Api` and `DigitalBookLibrary.Tests` target `net10.0`; `Microsoft.AspNetCore.Authentication.JwtBearer`,
  `Microsoft.EntityFrameworkCore.Sqlite` and `Microsoft.EntityFrameworkCore.Design` are pinned to `10.0.16`; Docker images use
  `mcr.microsoft.com/dotnet/sdk:10.0` / `aspnet:10.0`; CI runs `dotnet-version: '10.0.x'`. Test project uses `Microsoft.NET.Test.Sdk` 18.13.0,
  `xunit` 2.9.3 (test runner unchanged). A transitive high `Microsoft.Bcl.Cryptography 10.0.2` (GHSA-jhxf-6qff-p2jg) is overridden with
  `10.0.16`; `dotnet list package --vulnerable --include-transitive` reports **no vulnerable packages** for API and test projects.
- **Frontend:** Angular 22.3.4 / `@angular/build` 22.3.2, vitest 5.1.2; transitive overrides in `pnpm-workspace.yaml` (`vite 8.4.6`,
  `tinypool 2.2.0`, `ws 8.23.4`, `parse5 8.1.1`, `domutils 4.1.2`, `zod 4.6.7`). `pnpm audit --prod` clean; full audit leaves 6 moderate /
  2 low dev-tooling advisories (fast-uri, css-what, semver) — disclosed. Dev/preview binds `127.0.0.1:5106`; compose publishes ports on
  `127.0.0.1:8106` / `127.0.0.1:5106`.
- **Demo accounts vs production:** `DemoSeeding.Resolve` seeds only when `ASPNETCORE_ENVIRONMENT=Development`; `SEED_DEMO=true` outside
  Development fails startup (verified: Production + `SEED_DEMO=true` exits with InvalidOperationException; fresh Production DB accepts
  no demo credentials — login 401). SQLite compatibility with the previous revision verified: DB created by the net9 revision starts and
  serves reader login/catalog under the net10 build.
- **Generated artifacts:** `apps/frontend/.turbo/turbo-build.log` is no longer tracked (`.turbo/` is ignored); `bin/`, `obj/`, `dist/`, `*.db` ignored.
