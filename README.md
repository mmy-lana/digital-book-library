# Digital Book Library

A book catalog with reading lists, reviews and an admin view for moderation and stats — built as an
Angular 22 single-page app on an ASP.NET Core 10 Web API with EF Core and SQLite.

> **Local Docker demonstration only.** Nothing is deployed publicly and there is no hosted demo.

## Screenshots

Captured from the production build (desktop 1440×900 @2×; mobile 390×844 @2×).

| Catalog | Book detail |
|---|---|
| ![Catalog](docs/screenshots/catalog.png) | ![Book detail](docs/screenshots/book-detail.png) |

| Admin: stats + review moderation | Reading lists |
|---|---|
| ![Admin](docs/screenshots/admin-reviews.png) | ![Reading lists](docs/screenshots/reading-lists.png) |

<img src="docs/screenshots/mobile-catalog.png" alt="Mobile catalog" width="260">

## Features

- **Catalog** — seeded books with a cover panel (CSS-drawn, no third-party artwork), status badges
  ("Available" / "On loan"), a search bar visible at every width, and a filter bar.
- **Book detail** — metadata, rating stars, availability, reviews.
- **Reading lists** — "Demo Shelf" seeded for the reader account; add/remove books, rename and view a
  list (`/reading-lists`).
- **Reviews** — signed-in readers write reviews; an admin sees the moderation queue and publishes or
  deletes.
- **Admin screen** (`/admin`) — real statistics (books, reviews, lists, list items) and the review
  moderation queue, role-gated by the API (a reader gets `403`).
- **Auth** — `POST /api/auth/login` returns a short-lived access token (15 min) and sets a refresh
  token (7 days) in an `HttpOnly` cookie scoped to `/api/auth/refresh`; `POST /api/auth/refresh`
  rotates it; `GET /api/auth/me` returns the session identity. Roles: `Reader`, `Admin`.

### HTTP API (backend, port 8106)

| Route base | Notes |
|---|---|
| `/api/auth` | `login`, `register`, `refresh`, `me` |
| `/api/books` | list/search, `{id}`, `search-suggest`, `{id}` availability, `{id}/reviews` |
| `/api/authors` | author list/details |
| `/api/reading-lists` | lists, list items (`/{id}/items/{itemId}`), `me` |
| `/api/admin` | stats, review moderation (`reviews`, `reviews/{id}/publish`, `DELETE reviews/{id}`) |
| `/api/health` | enveloped health payload |
| `/swagger` | Swagger UI (available in every environment; see limitations) |

## Architecture

```
digital-book-library/
├── apps/backend/            ASP.NET Core 10 Web API (controller-based) + EF Core + SQLite  :8106
│   ├── Program.cs           JWT key guards, CORS, rate limiter, auth, swagger, envelope fallback
│   ├── Controllers/         Auth · Books · Authors · ReadingLists · Admin
│   ├── Services/            TokenService (access/refresh token types, refresh-cookie policy)
│   ├── Data/                DbContext, DbInitializer, DemoSeeding (fail-closed), seed data
│   ├── Middleware/          envelope + exception mapping (429 / 400 / 404 shaped as the envelope)
│   └── Contracts/ Dtos.cs · appsettings.json
├── apps/backend-tests/       xunit project (net10.0): TokenServiceTests, DemoSeedingTests
├── apps/frontend/            Angular 22.3 SPA (standalone components, signals, Tailwind v4)  :5106
│   ├── src/app/core/        interceptors, API client, error handler, feature stores
│   ├── src/app/features/    catalog · reading · auth · admin
│   └── proxy.conf.json      /api → http://localhost:8106 (dev server proxy)
├── packages/shared/          TypeScript DTO types shared by the SPA
├── docker/                   backend.Dockerfile · frontend.Dockerfile (nginx) · docker-compose.yml
├── .github/workflows/ci.yml  api-tests (dotnet test) + web-tests (vitest + ng build)
├── ARCHITECTURE.md           topology, token model, security notes, per-task history
└── specs/ · master-spec.md · TASKS.md   original design documents
```

## Getting started

### Docker (the supported local demo)

```bash
docker compose -f docker/docker-compose.yml up -d --build
# web http://localhost:5106 · API http://localhost:8106 — both published on 127.0.0.1 only
```

- One container each for backend and frontend; SQLite is embedded in the backend and the file lives
  in the `library-db` volume — there is no database container.
- The compose file defaults to `ASPNETCORE_ENVIRONMENT=Development` and `SEED_DEMO=true`, which seeds
  the demo catalog and the two demo accounts. **Outside Development those defaults are refused**: a
  `SEED_DEMO=true` start is an error, and the committed development JWT key is rejected (see below).
- For a non-development run, set `ASPNETCORE_ENVIRONMENT=Production`, `SEED_DEMO=false` (or unset) and
  a real `JWT__KEY`.

### Local development

```bash
pnpm install
pnpm dev:backend     # dotnet run --project apps/backend    → http://localhost:8106
pnpm --filter frontend dev   # ng serve on http://localhost:5106 (proxies /api to 8106)
```

### Environment variables (backend)

| Variable | Default | Meaning |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Development` in compose | Only `Development` seeds demo data |
| `SEED_DEMO` | `true` in compose | `true` outside Development fails startup (fail-closed) |
| `ConnectionStrings__Library` | `Data Source=…/library.db` | SQLite file (volume `/data/library.db` in Docker) |
| `JWT__KEY` | dev key in compose | Signing key; **≥ 32 bytes** and must not be the committed development key outside Development |
| `API_PORT` / `FE_PORT` | `8106` / `5106` | Ports used by the local stack |

## Tests

```bash
dotnet test apps/backend-tests/DigitalBookLibrary.Tests.csproj    # 18 xunit tests
pnpm --filter frontend test                                        # 31 Vitest tests
pnpm --filter frontend build                                       # ng build
```

- `TokenServiceTests` (13) cover access/refresh token separation: a refresh token is rejected where
  an access token is required (`ValidateAccessToken`, and the JwtBearer `OnTokenValidated` check),
  the refresh-cookie policy (HttpOnly, `SameSite=Strict`, path `/api/auth/refresh`), and the key
  guards.
- `DemoSeedingTests` (5 cases) cover the fail-closed seeding rule: `SEED_DEMO=true` outside
  Development throws, `Development` always seeds.
- `.github/workflows/ci.yml` runs both jobs on push and pull request (`api-tests` with
  `actions/setup-dotnet` 10.0.x; `web-tests` with pnpm + Node 24).

## Security notes

- **Token types are enforced.** Access and refresh tokens share key, issuer and audience, so the
  `token_type` claim is the only thing that separates them: refresh validation only accepts
  `refresh`, access validation refuses `refresh`, and the JwtBearer handler rejects
  `token_type=refresh` in `OnTokenValidated`. A 7-day refresh token cannot be used as a bearer
  credential.
- **JWT key guards fail closed.** `Program.cs` refuses a missing `Jwt:Key`, a key shorter than 32
  bytes, and the committed development key whenever the environment is not `Development`.
- **Demo seeding fails closed.** `DemoSeeding.Resolve` seeds only in `Development`; `SEED_DEMO=true`
  elsewhere stops startup with an explanatory error instead of creating an administrator with a
  published password.
- **Refresh cookie policy is asserted**, not assumed: `TokenService.AssertRefreshCookiePolicy` runs
  at startup and the policy is covered by unit tests.
- **Server-side authorization.** Admin routes require the Admin role; a reader gets `403`. The SPA's
  route guards are convenience only.
- **CORS** is an explicit allow-list (the local SPA origin); no wildcard.
- **Rate limiting** through ASP.NET Core's rate limiter with named policies: `reads` (100/min
  sliding window), `auth` (10/min fixed window), `review-writes` (5/min fixed window); `429`
  responses use the same envelope as every other error.
- **Dependencies.** .NET 10 (LTS) with the patched `Microsoft.Bcl.Cryptography` 10.0.16, EF Core
  10.0.16 and `JwtBearer` 10.0.16; Angular 22.3.4 with `@angular/build` 22.3.2 and patched transitive
  overrides. The API and the frontend audit clean (NuGet vulnerable scan empty, `pnpm audit` prod
  clean).

## Known limitations

- **Local Docker only** — no hosted demo.
- **SQLite, single instance.** The database is one file in a volume; no replication or concurrent
  writers beyond SQLite's own locking.
- **Demo accounts use published credentials** and exist only in the Development environment
  (`apps/backend/Data/DbInitializer.cs`); the production path refuses them. Never run the compose
  defaults on an exposed host.
- **The compose default `Jwt__Key` is a development key** — the API refuses it outside Development,
  and a real deployment must supply `JWT__KEY`.
- **Swagger UI is mapped in every environment** (`/swagger`), which is convenient locally and
  should be disabled for any public deployment.
- **No end-to-end browser test suite is committed.** The flows (catalog → detail → lists, admin
  stats/moderation, reader blocked from `/admin`) were verified with scripted browser runs against
  the built frontend during development.
- **`master-spec.md`, `specs/` and `TASKS.md`** are the original design documents kept for
  provenance; where they differ from the as-built code, the code and this README are authoritative —
  see the note at the top of `ARCHITECTURE.md`.

## License

[MIT](LICENSE)
