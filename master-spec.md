# Project 6 of 14 — Digital Book Library & Reading API — Master Specification

- SLUG: digital-book-library
- TITLE: Digital Book Library & Reading API
- STACK: Angular (latest) + C# (ASP.NET Core latest, controller-based Web API) + Turso (embedded SQLite)
- PORTS: FE 5106 | BE 8106 | DB Embedded SQLite (no external DB port)
- THEME: Paper-white library with book cards
- NOTES: Controller-based architecture, OpenAPI/Swashbuckle, repository pattern.

---

##### ARCHITECTURE.md

## 1. Turborepo Monorepo Topology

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
- **CORS:** policy explicitly allowing origin `http://localhost:5106` (and `http://localhost:5106` only in dev); allowed methods `GET, POST, PUT, PATCH, DELETE, OPTIONS`; allowed headers `Authorization, Content-Type`; credentials enabled (refresh cookie). No wildcard origins.
- **Rate limiting:** .NET rate limiting middleware (latest) — sliding window 100 req/min per IP for reads, fixed window 10 req/min for auth endpoints, 5 req/min for review writes; 429 responses return the envelope with `RATE_LIMITED`.
- **Error handling:** global exception-handling middleware + `GlobalExceptionFilter` (`IExceptionFilter`) mapping `AppException` subtypes to status codes; unhandled exceptions → 500 with `INTERNAL` code and `requestId`, never stack traces to clients.
- Additional hardening: `X-Content-Type-Options: nosniff`, strict model binding (no overposting — request DTOs only), input length limits on search and free-text fields, and parameterized queries guaranteed by EF Core LINQ (no raw SQL string concatenation).

## 7. Frontend Shell

- Standalone components + lazy `provideRouter` routes: `/` (catalog), `/books/:id`, `/lists`, `/lists/:id`, `/admin`; route-level `loadComponent`.
- Global layout: sticky paper-white header with `SearchBar`, `ThemeToggle` (light/dark via `prefers-color-scheme`), and a `Drawer` for reading lists on mobile.
- Responsive strategy detailed in specs/02; verification matrix detailed in Tasks 5.

---

##### TASKS.md

## Task Checklist

- [ ] **Task 1 — Environment baseline, shared contracts, and DB init.** Scaffold Turborepo with pnpm workspaces; create Angular 5106 dev server proxy and ASP.NET Core 8106 Kestrel config; define `packages/shared` TS DTOs and backend `Contracts/` mirror; write full SQLite DDL + EF Core entities/migrations; implement `DbInitializer` with seed data (≥24 sample books across ≥8 authors, 2 seeded users: one `Reader`, one `Admin`); wire Swashbuckle at `/swagger`; verify CORS allows http://localhost:5106 and envelope wraps a health endpoint `GET /api/health`.
- [ ] **Task 2 — Design system primitives and atomic UI.** Tailwind v4 `@theme` paper-white token layer (warm neutrals, serif display type, book-card shadows); build Button, Badge, BookCard, RatingStars, SearchBar, Pagination, Drawer, Skeleton, Toast, EmptyState, Modal with the exact component signatures from specs/02; unit tests per primitive; Storybook-free visual checklist at 360/390/430/768/1024px; all interactive primitives ≥ 44×44px touch targets.
- [ ] **Task 3 — Feature Module 1 end-to-end (catalog + book detail).** BooksController + AuthorsController endpoints per specs/03; repository methods for filtered/paginated queries and FTS search; frontend signal stores for catalog (page, filters, query), book detail, and availability; BookCard grid, search bar with debounce, pagination, detail page with availability state machine and cover loading; e2e happy path: browse → search → open detail → see availability.
- [ ] **Task 4 — Feature Module 2 end-to-end (reading lists + reviews).** ReadingListsController + ReviewsController endpoints per specs/04; reading list CRUD + item add/remove with reorder; review submission with one-review-per-user-per-book enforcement and rating validation; frontend list manager (Drawer + list pages), review form with optimistic UI; admin review moderation endpoints; e2e happy path: login → create list → add book → submit review → see own review.
- [ ] **Task 5 — Routing shell, state, and responsive verification.** Lazy route shell with titles, scroll restoration, 404 route; auth guard + role guard for `/admin`; error/loading/empty states wired through envelope interceptor; verify 360px, 390px, 430px, 768px, 1024px+ layouts against specs/02 matrix; keyboard navigation and focus traps in Drawer/Modal; Lighthouse a11y ≥ 95.
- [ ] **Task 6 — Production docker orchestration and build verification.** Multi-stage backend/frontend Dockerfiles; nginx.conf SPA fallback + `/api` proxy; docker-compose with frontend (5106) + backend (8106) only — no DB service, SQLite volume-mounted `library.db`; production build passes (`turbo build`), Swagger reachable in container, seeded DB present on first run, smoke test of both feature modules against the compose stack.

---

##### specs/01-core.md

## 1. SQLite DDL (authoritative schema)

```sql
PRAGMA foreign_keys = ON;
PRAGMA journal_mode = WAL;

CREATE TABLE users (
    id            TEXT PRIMARY KEY,                       -- UUIDv4 string
    email         TEXT NOT NULL UNIQUE COLLATE NOCASE,
    display_name  TEXT NOT NULL,
    role          TEXT NOT NULL DEFAULT 'Reader'
                  CHECK (role IN ('Reader','Admin')),
    password_hash TEXT NOT NULL,
    created_at    TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    updated_at    TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
);

CREATE TABLE authors (
    id          TEXT PRIMARY KEY,
    full_name   TEXT NOT NULL,
    sort_name   TEXT NOT NULL,                            -- "Morrison, Toni"
    biography   TEXT,
    created_at  TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
);

CREATE TABLE books (
    id             TEXT PRIMARY KEY,
    title          TEXT NOT NULL,
    subtitle       TEXT,
    isbn           TEXT UNIQUE,                           -- nullable; format-validated
    description    TEXT,
    cover_url      TEXT,
    language       TEXT NOT NULL DEFAULT 'en',
    page_count     INTEGER CHECK (page_count IS NULL OR page_count > 0),
    published_year INTEGER CHECK (published_year IS NULL OR (published_year BETWEEN 1000 AND 2100)),
    status         TEXT NOT NULL DEFAULT 'Available'
                   CHECK (status IN ('Available','OnLoan','InCataloguing','Retired')),
    copies_total   INTEGER NOT NULL DEFAULT 1 CHECK (copies_total >= 0),
    copies_on_loan INTEGER NOT NULL DEFAULT 0 CHECK (copies_on_loan >= 0 AND copies_on_loan <= copies_total),
    row_version    BLOB NOT NULL,                         -- EF Core concurrency token
    created_at     TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    updated_at     TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
);

CREATE TABLE book_authors (                               -- many-to-many
    book_id   TEXT NOT NULL REFERENCES books(id) ON DELETE CASCADE,
    author_id TEXT NOT NULL REFERENCES authors(id) ON DELETE CASCADE,
    author_order INTEGER NOT NULL DEFAULT 0,
    PRIMARY KEY (book_id, author_id)
);

CREATE TABLE genres (
    id   TEXT PRIMARY KEY,
    name TEXT NOT NULL UNIQUE
);

CREATE TABLE book_genres (
    book_id  TEXT NOT NULL REFERENCES books(id) ON DELETE CASCADE,
    genre_id TEXT NOT NULL REFERENCES genres(id) ON DELETE CASCADE,
    PRIMARY KEY (book_id, genre_id)
);

CREATE TABLE reading_lists (
    id          TEXT PRIMARY KEY,
    owner_id    TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    name        TEXT NOT NULL CHECK (length(name) BETWEEN 1 AND 120),
    description TEXT,
    is_public   INTEGER NOT NULL DEFAULT 0,               -- boolean 0/1
    created_at  TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    updated_at  TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
);

CREATE TABLE reading_list_items (
    id            TEXT PRIMARY KEY,
    reading_list_id TEXT NOT NULL REFERENCES reading_lists(id) ON DELETE CASCADE,
    book_id         TEXT NOT NULL REFERENCES books(id) ON DELETE CASCADE,
    position        INTEGER NOT NULL CHECK (position > 0),
    note            TEXT,
    status          TEXT NOT NULL DEFAULT 'WantToRead'
                    CHECK (status IN ('WantToRead','Reading','Finished','Paused')),
    added_at        TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    UNIQUE (reading_list_id, book_id),
    UNIQUE (reading_list_id, position)                    -- dense ordering maintained by service
);

CREATE TABLE reviews (
    id         TEXT PRIMARY KEY,
    book_id    TEXT NOT NULL REFERENCES books(id) ON DELETE CASCADE,
    user_id    TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    rating     INTEGER NOT NULL CHECK (rating BETWEEN 1 AND 5),
    title      TEXT CHECK (title IS NULL OR length(title) <= 140),
    body       TEXT CHECK (body IS NULL OR length(body) <= 4000),
    is_published INTEGER NOT NULL DEFAULT 1,               -- admin moderation flag
    created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    updated_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    UNIQUE (book_id, user_id)                             -- one review per user per book
);

CREATE INDEX idx_books_title        ON books(title COLLATE NOCASE);
CREATE INDEX idx_books_status       ON books(status);
CREATE INDEX idx_books_published    ON books(published_year DESC);
CREATE INDEX idx_authors_name       ON authors(full_name COLLATE NOCASE);
CREATE INDEX idx_book_authors_auth  ON book_authors(author_id);
CREATE INDEX idx_reading_lists_own  ON reading_lists(owner_id);
CREATE INDEX idx_rli_list           ON reading_list_items(reading_list_id, position);
CREATE INDEX idx_rli_book           ON reading_list_items(book_id);
CREATE INDEX idx_reviews_book       ON reviews(book_id) WHERE is_published = 1;
CREATE INDEX idx_reviews_user       ON reviews(user_id);

CREATE VIRTUAL TABLE books_fts USING fts5(              -- full-text search
    title, subtitle, description,
    content='books', content_rowid='rowid',
    tokenize='porter unicode61'
);
CREATE TRIGGER books_ai AFTER INSERT ON books BEGIN
  INSERT INTO books_fts(rowid, title, subtitle, description)
  VALUES (new.rowid, new.title, new.subtitle, new.description);
END;
CREATE TRIGGER books_ad AFTER DELETE ON books BEGIN
  INSERT INTO books_fts(books_fts, rowid, title, subtitle, description)
  VALUES ('delete', old.rowid, old.title, old.subtitle, old.description);
END;
CREATE TRIGGER books_au AFTER UPDATE ON books BEGIN
  INSERT INTO books_fts(books_fts, rowid, title, subtitle, description)
  VALUES ('delete', old.rowid, old.title, old.subtitle, old.description);
  INSERT INTO books_fts(rowid, title, subtitle, description)
  VALUES (new.rowid, new.title, new.subtitle, new.description);
END;
```

Note: with EF Core SQLite, `TEXT` timestamps map to `DateTime`; `is_public`/`is_published` map to `bool`; `row_version` is configured with `.IsRowVersion()`.

## 2. EF Core Entities (C#, latest)

```csharp
public sealed class User
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Email { get; set; } = default!;
    public string DisplayName { get; set; } = default!;
    public UserRole Role { get; set; } = UserRole.Reader;
    public string PasswordHash { get; set; } = default!;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public ICollection<ReadingList> ReadingLists { get; set; } = new List<ReadingList>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}

public sealed class Author
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string FullName { get; set; } = default!;
    public string SortName { get; set; } = default!;
    public string? Biography { get; set; }
    public DateTime CreatedAt { get; set; }
    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
}

public sealed class Book
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = default!;
    public string? Subtitle { get; set; }
    public string? Isbn { get; set; }
    public string? Description { get; set; }
    public string? CoverUrl { get; set; }
    public string Language { get; set; } = "en";
    public int? PageCount { get; set; }
    public int? PublishedYear { get; set; }
    public BookStatus Status { get; set; } = BookStatus.Available;
    public int CopiesTotal { get; set; } = 1;
    public int CopiesOnLoan { get; set; }
    public byte[] RowVersion { get; set; } = default!;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
    public ICollection<BookGenre> BookGenres { get; set; } = new List<BookGenre>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}

public sealed class BookAuthor
{
    public string BookId { get; set; } = default!;
    public Book Book { get; set; } = default!;
    public string AuthorId { get; set; } = default!;
    public Author Author { get; set; } = default!;
    public int AuthorOrder { get; set; }
}

public sealed class BookGenre
{
    public string BookId { get; set; } = default!;
    public Book Book { get; set; } = default!;
    public string GenreId { get; set; } = default!;
    public Genre Genre { get; set; } = default!;
}

public sealed class Genre { public string Id { get; set; } = Guid.NewGuid().ToString(); public string Name { get; set; } = default!; }

public sealed class ReadingList
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string OwnerId { get; set; } = default!;
    public User Owner { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public bool IsPublic { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public ICollection<ReadingListItem> Items { get; set; } = new List<ReadingListItem>();
}

public sealed class ReadingListItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ReadingListId { get; set; } = default!;
    public ReadingList ReadingList { get; set; } = default!;
    public string BookId { get; set; } = default!;
    public Book Book { get; set; } = default!;
    public int Position { get; set; }
    public string? Note { get; set; }
    public ReadingItemStatus Status { get; set; } = ReadingItemStatus.WantToRead;
    public DateTime AddedAt { get; set; }
}

public sealed class Review
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string BookId { get; set; } = default!;
    public Book Book { get; set; } = default!;
    public string UserId { get; set; } = default!;
    public User User { get; set; } = default!;
    public int Rating { get; set; }
    public string? Title { get; set; }
    public string? Body { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
```

DbContext highlights: `modelBuilder.Entity<Book>().Property(b => b.RowVersion).IsRowVersion();` many-to-many via explicit join entities; enum → `TEXT` conversion; cascade delete on all FKs as per DDL.

## 3. Repository Interfaces (C#)

```csharp
public interface IBookRepository
{
    Task<PagedResult<Book>> SearchAsync(BookQuery query, CancellationToken ct);
    Task<Book?> GetByIdAsync(string id, CancellationToken ct);
    Task<bool> IsbnExistsAsync(string isbn, string? excludeBookId, CancellationToken ct);
    Task AddAsync(Book book, CancellationToken ct);
    Task UpdateAsync(Book book, CancellationToken ct);
    Task DeleteAsync(Book book, CancellationToken ct);
    Task<IReadOnlyList<Author>> GetAuthorsAsync(string bookId, CancellationToken ct);
}

public interface IAuthorRepository
{
    Task<PagedResult<Author>> ListAsync(PageRequest page, string? search, CancellationToken ct);
    Task<Author?> GetByIdAsync(string id, CancellationToken ct);
    Task AddAsync(Author author, CancellationToken ct);
    Task UpdateAsync(Author author, CancellationToken ct);
    Task DeleteAsync(string id, CancellationToken ct);
}

public interface IReadingListRepository
{
    Task<PagedResult<ReadingList>> ListByOwnerAsync(string ownerId, PageRequest page, CancellationToken ct);
    Task<ReadingList?> GetByIdAsync(string id, CancellationToken ct);
    Task AddAsync(ReadingList list, CancellationToken ct);
    Task UpdateAsync(ReadingList list, CancellationToken ct);
    Task DeleteAsync(ReadingList list, CancellationToken ct);
    Task<ReadingListItem?> GetItemAsync(string listId, string itemId, CancellationToken ct);
    Task AddItemAsync(ReadingListItem item, CancellationToken ct);
    Task UpdateItemAsync(ReadingListItem item, CancellationToken ct);
    Task RemoveItemAsync(ReadingListItem item, CancellationToken ct);
    Task<int> NextPositionAsync(string listId, CancellationToken ct);
}

public interface IReviewRepository
{
    Task<PagedResult<Review>> ListByBookAsync(string bookId, PageRequest page, bool includeUnpublished, CancellationToken ct);
    Task<Review?> GetByIdAsync(string id, CancellationToken ct);
    Task<Review?> GetByUserAndBookAsync(string userId, string bookId, CancellationToken ct);
    Task AddAsync(Review review, CancellationToken ct);
    Task UpdateAsync(Review review, CancellationToken ct);
    Task DeleteAsync(Review review, CancellationToken ct);
    Task<double> AverageRatingAsync(string bookId, CancellationToken ct);
}
```

`PageRequest { int Page = 1; int PageSize = 12 }` (PageSize clamped 1–100); `PagedResult<T> { IReadOnlyList<T> Items; int Page; int PageSize; int TotalCount; int TotalPages; }`.

## 4. TypeScript DTOs (packages/shared)

```typescript
export type UserRole = 'Reader' | 'Admin';
export type BookStatus = 'Available' | 'OnLoan' | 'InCataloguing' | 'Retired';
export type ReadingItemStatus = 'WantToRead' | 'Reading' | 'Finished' | 'Paused';

export interface ApiError { code: string; message: string; details?: Record<string, string[]>; }
export interface ApiResponseEnvelope<T> { success: boolean; data: T | null; error: ApiError | null;
  meta: { requestId: string; page?: number; pageSize?: number; totalCount?: number; totalPages?: number }; }
export interface PagedResult<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number; }

export interface AuthorDto { id: string; fullName: string; sortName: string; biography?: string; }
export interface GenreDto { id: string; name: string; }

export interface BookSummaryDto {
  id: string; title: string; subtitle?: string; coverUrl?: string;
  publishedYear?: number; status: BookStatus; averageRating?: number; reviewCount: number;
  authors: AuthorDto[]; genres: GenreDto[];
}
export interface BookDto extends BookSummaryDto {
  isbn?: string; description?: string; language: string; pageCount?: number;
  copiesTotal: number; copiesOnLoan: number; createdAt: string; updatedAt: string;
}
export interface BookQuery { page?: number; pageSize?: number; query?: string; genre?: string; authorId?: string; status?: BookStatus; sortBy?: 'relevance' | 'title' | 'publishedYear' | 'rating'; sortDir?: 'asc' | 'desc'; }

export interface ReadingListDto { id: string; name: string; description?: string; isPublic: boolean;
  ownerId: string; itemCount: number; createdAt: string; updatedAt: string; }
export interface ReadingListItemDto { id: string; bookId: string; book: BookSummaryDto; position: number;
  note?: string; status: ReadingItemStatus; addedAt: string; }

export interface ReviewDto { id: string; bookId: string; user: { id: string; displayName: string };
  rating: number; title?: string; body?: string; isPublished: boolean; createdAt: string; updatedAt: string; }

export interface AuthResponseDto { accessToken: string; user: { id: string; email: string; displayName: string; role: UserRole }; }
export interface LoginRequestDto { email: string; password: string; }
export interface RegisterRequestDto { email: string; displayName: string; password: string; }
```

## 5. C# Request/Response Models & Enumerations

```csharp
public enum UserRole { Reader, Admin }
public enum BookStatus { Available, OnLoan, InCataloguing, Retired }
public enum ReadingItemStatus { WantToRead, Reading, Finished, Paused }

public record BookQuery
{
    public int Page { get; init; } = 1;
    [Range(1, 100)] public int PageSize { get; init; } = 12;
    public string? Query { get; init; }                       // FTS
    public string? Genre { get; init; }
    public string? AuthorId { get; init; }
    public BookStatus? Status { get; init; }
    public BookSortBy SortBy { get; init; } = BookSortBy.Title;
    [Range(1, 1000)] public int? PublishedYearFrom { get; init; }
    [Range(1000, 2100)] public int? PublishedYearTo { get; init; }
}
public enum BookSortBy { Relevance, Title, PublishedYear, Rating }

// Requests
public record CreateBookRequest
{
    [Required, MaxLength(300)] public string Title { get; init; } = default!;
    [MaxLength(300)] public string? Subtitle { get; init; }
    [MaxLength(17)] public string? Isbn { get; init; }
    [MaxLength(8000)] public string? Description { get; init; }
    [Url, MaxLength(500)] public string? CoverUrl { get; init; }
    [Range(1, 10000)] public int? PageCount { get; init; }
    [Range(1000, 2100)] public int? PublishedYear { get; init; }
    [MinLength(1)] public IReadOnlyList<string> AuthorIds { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> GenreIds { get; init; } = Array.Empty<string>();
}
public record UpdateBookRequest : CreateBookRequest;   // full replace semantics via PUT
public record AvailabilityUpdateRequest
{
    [Required, EnumDataType(typeof(BookStatus))] public BookStatus Status { get; init; }
    [Range(0, 10000)] public int CopiesTotal { get; init; }
    [Range(0, 10000)] public int CopiesOnLoan { get; init; }
}
public record CreateReviewRequest
{
    [Range(1, 5)] public int Rating { get; init; }
    [MaxLength(140)] public string? Title { get; init; }
    [MaxLength(4000)] public string? Body { get; init; }
}
public record CreateReadingListRequest
{
    [Required, MaxLength(120)] public string Name { get; init; } = default!;
    [MaxLength(1000)] public string? Description { get; init; }
    public bool IsPublic { get; init; }
}
public record AddListItemRequest
{
    [Required] public string BookId { get; init; } = default!;
    [EnumDataType(typeof(ReadingItemStatus))] public ReadingItemStatus Status { get; init; } = ReadingItemStatus.WantToRead;
    [MaxLength(500)] public string? Note { get; init; }
    public int? Position { get; init; }                       // default: append at end
}

// Responses (mirror TS DTOs)
public record BookSummaryDto(string Id, string Title, string? Subtitle, string? CoverUrl,
    int? PublishedYear, BookStatus Status, double? AverageRating, int ReviewCount,
    IReadOnlyList<AuthorDto> Authors, IReadOnlyList<GenreDto> Genres);
public record BookDto(string Id, string Title, string? Subtitle, string Isbn, string? Description,
    string? CoverUrl, string Language, int? PageCount, int? PublishedYear, BookStatus Status,
    int CopiesTotal, int CopiesOnLoan, double? AverageRating, int ReviewCount,
    IReadOnlyList<AuthorDto> Authors, IReadOnlyList<GenreDto> Genres,
    DateTime CreatedAt, DateTime UpdatedAt);
```

## 6. Seed Requirements

- 8+ authors with real public-domain-adjacent names (e.g., Toni Morrison, Umberto Eco, Ursula K. Le Guin, Borges, Atwood, Calvino, Butler, Le Carré) — fictional metadata only.
- 24+ books: each with ≥1 author, ≥1 genre, realistic title/ISBN-13/description/cover (placeholder covers allowed via a stable neutral SVG asset), a spread of `publishedYear` 1960–2023, `pageCount` 120–900.
- Availability spread: ~70% `Available`, rest `OnLoan` (with consistent `copiesOnLoan ≤ copiesTotal`), 2 `InCataloguing`, 1 `Retired`.
- Genres: Fiction, Non-fiction, Fantasy, Sci-Fi, Mystery, Poetry, History, Biography.
- Users: `admin@library.test` (Admin) and `reader@library.test` (Reader), both seeded with a known dev-only password documented in the seed file header.
- Reviews: 1–4 published reviews on at least 10 books (never both from the same user on the same book), ratings spanning 2–5 to exercise `RatingStars`.
- One seeded reading list "Demo Shelf" for the Reader user with 3 items.

---

##### specs/02-ui-primitives.md

## 1. Design Tokens — Paper-White Library

| Token                  | Value (light)                        | Purpose                                        |
|------------------------|--------------------------------------|------------------------------------------------|
| `--color-paper`        | `#FBF8F3`                            | page background (warm paper white)             |
| `--color-paper-raised` | `#FFFFFF`                            | cards, drawers, modals                         |
| `--color-paper-sunken` | `#F1EBE1`                            | wells, skeletons, subtle insets                |
| `--color-ink`          | `#221D17`                            | primary text                                   |
| `--color-ink-soft`     | `#5C5347`                            | secondary text                                 |
| `--color-ink-faint`    | `#8C8272`                            | meta text, placeholders                        |
| `--color-accent`       | `#7A4A24`                            | leather-brown: links, active states, focus ring|
| `--color-accent-soft`  | `#EAD9C6`                            | accent tint backgrounds                        |
| `--color-spine-red`    | `#A03A2C`                            | badges: OnLoan, destructive                    |
| `--color-spine-green`  | `#3E6B4F`                            | badges: Available, success                     |
| `--color-gold`         | `#B98A2F`                            | rating stars                                   |
| `--color-line`         | `#E5DDD0`                            | hairline borders                               |
| `--shadow-book`        | `0 1px 2px rgb(34 29 23 / .06), 0 8px 24px -8px rgb(34 29 23 / .18)` | resting book-card shadow |
| `--shadow-book-hover`  | `0 2px 4px rgb(34 29 23 / .08), 0 14px 32px -8px rgb(34 29 23 / .26)` | hover lift |
| `--font-display`       | `"Fraunces", "Iowan Old Style", Georgia, serif` | serif display type for headings/titles |
| `--font-body`          | `"Inter", system-ui, sans-serif`     | body/UI text                                   |
| `--radius-card`        | `10px`                               | book cards (slight, like a physical cover)     |
| `--radius-control`     | `8px`                                | buttons, inputs                                |
| `--radius-pill`        | `999px`                              | badges, chips                                  |
| `--duration-fast/base` | `120ms / 220ms`                      | transitions, ease `cubic-bezier(.2,0,.2,1)`    |
| `--z-drawer/modal/toast` | `40 / 50 / 60`                     | stacking order                                 |

Dark mode: same hue family inverted (`paper → #1D1913`, `raised → #262019`, `ink → #EFE9DF`), gold and accent unchanged; driven by `prefers-color-scheme` with a manual toggle persisted in localStorage.

## 2. Tailwind v4 `@theme` Mapping

```css
@import "tailwindcss";

@theme {
  --color-paper: #FBF8F3;
  --color-paper-raised: #FFFFFF;
  --color-paper-sunken: #F1EBE1;
  --color-ink: #221D17;
  --color-ink-soft: #5C5347;
  --color-ink-faint: #8C8272;
  --color-accent: #7A4A24;
  --color-accent-soft: #EAD9C6;
  --color-spine-red: #A03A2C;
  --color-spine-green: #3E6B4F;
  --color-gold: #B98A2F;
  --color-line: #E5DDD0;

  --font-display: "Fraunces", "Iowan Old Style", Georgia, serif;
  --font-body: "Inter", system-ui, sans-serif;

  --radius-card: 10px;
  --radius-control: 8px;
  --radius-pill: 999px;

  --shadow-book: 0 1px 2px rgb(34 29 23 / .06), 0 8px 24px -8px rgb(34 29 23 / .18);
  --shadow-book-hover: 0 2px 4px rgb(34 29 23 / .08), 0 14px 32px -8px rgb(34 29 23 / .26);

  --ease-paper: cubic-bezier(.2, 0, .2, 1);
  --touch-target: 44px;   /* enforced min size for all interactive elements */
}
```

Usage conventions: `bg-paper text-ink font-body` on `<body>`; headings `font-display tracking-tight`; cards `bg-paper-raised rounded-card shadow-book hover:shadow-book-hover transition-shadow duration-base`; focus ring `ring-2 ring-accent ring-offset-2 ring-offset-paper` (visible keyboard focus everywhere).

## 3. Mobile-First Breakpoints & Behavior

| Width     | Layout contract                                                                                                        |
|-----------|------------------------------------------------------------------------------------------------------------------------|
| **360px** | Single-column book grid (1-up, card full-width with 96×144px cover left / text right); header collapses to logo + icon buttons; search is icon → expands to full-width SearchBar below header; filters/pagination live in a bottom-anchored Drawer; tap targets ≥44×44px. |
| **390px** | Same as 360px; SearchBar permanently visible under header; book grid still 1-up with roomier padding.                    |
| **430px** | 2-column grid of compact BookCards (cover-top); Drawer remains for filters; bottom safe-area padding respects `env(safe-area-inset-bottom)`. |
| **768px** | 3-column grid; header shows full SearchBar inline; filters become a left sidebar; detail page becomes 2-pane (cover/meta left, description+reviews right). |
| **1024px+** | 4–5-column grid (auto-fill, min 200px per card); max content width 1200px centered; hover states active (card lift, quick "Add to list" button appears); sticky right rail on detail page. |

Interaction rules: all transitions respect `prefers-reduced-motion` (no lift/shadow animation, instant states); infinite-feel pagination uses explicit page controls (not scroll-jacking) on all widths; Drawer and Modal trap focus and close on Escape / backdrop tap; every icon-only button has an `aria-label`.

## 4. Atomic Component Signatures (Angular, standalone + signals)

```typescript
// Button — primary/secondary/ghost/danger, sizes sm|md|lg, loading & disabled states
@Component({ selector: 'ui-button' })
export class ButtonComponent {
  variant = input<'primary' | 'secondary' | 'ghost' | 'danger'>('primary');
  size = input<'sm' | 'md' | 'lg'>('md');            // md & lg ≥ 44px tall; sm used only in dense desktop UIs
  type = input<'button' | 'submit'>('button');
  loading = input(false, { transform: booleanAttribute });
  disabled = input(false, { transform: booleanAttribute });
  clicked = output<MouseEvent>();
}
// <ui-button variant="primary" size="lg" [loading]="saving()" (clicked)="save()">Save</ui-button>

// BookCard — the signature primitive; renders cover, serif title, authors, status badge, rating
@Component({ selector: 'ui-book-card' })
export class BookCardComponent {
  book = input.required<BookSummaryDto>();
  showQuickActions = input(false);                    // desktop hover "Add to list"
  opened = output<string>();                          // book id → /books/:id
  addedToList = output<{ bookId: string; listId: string }>();
}
// Cover aspect 2:3, lazy-loaded image with paper-sunken skeleton; status badge color:
// Available=spine-green, OnLoan=spine-red, InCataloguing=ink-faint, Retired=ink-faint/50%.

// RatingStars — read-only display or interactive input
@Component({ selector: 'ui-rating-stars' })
export class RatingStarsComponent {
  value = input.required<number>();                   // 0–5, supports halves for averages
  interactive = input(false);
  size = input<'sm' | 'md'>('sm');
  changed = output<number>();                         // 1–5 when interactive
}
// aria: role="radiogroup" when interactive, each star a labeled radio ≥ 44×44px hit area.

// SearchBar — debounced full-text search input
@Component({ selector: 'ui-search-bar' })
export class SearchBarComponent {
  query = model<string>('');
  placeholder = input('Search titles, authors, descriptions…');
  debounceMs = input(300);
  submitted = output<string>();
  cleared = output<void>();
}
// Emits model updates after debounce; shows clear (×) button when non-empty; Enter triggers submit.

// Pagination — explicit page controls
@Component({ selector: 'ui-pagination' })
export class PaginationComponent {
  page = input.required<number>();
  totalPages = input.required<number>();
  pageSize = input.required<number>();
  totalCount = input.required<number>();
  changed = output<number>();                         // new page
}
// Renders « ‹ 1 … n › »; window of 5 page buttons; on mobile shows "Page 2 of 21" + prev/next only.

// Drawer — side panel (mobile filters, reading lists)
@Component({ selector: 'ui-drawer' })
export class DrawerComponent {
  open = model.required<boolean>();
  side = input<'left' | 'right' | 'bottom'>('right');
  title = input('');
  closed = output<void>();
}
// Focus trap, Escape closes, backdrop tap closes, body scroll lock, aria-modal dialog.

// Badge / Chip
@Component({ selector: 'ui-badge' })
export class BadgeComponent {
  tone = input<'neutral' | 'success' | 'danger' | 'accent'>('neutral');
  label = input.required<string>();
}

// Skeleton — loading placeholder
@Component({ selector: 'ui-skeleton' })
export class SkeletonComponent {
  shape = input<'text' | 'rect' | 'cover'>('text');
  lines = input(1);
}

// Toast — global error/success notifications
@Component({ selector: 'ui-toast' })
export class ToastViewportComponent { /* renders signal-driven ToastService queue */
  toasts = input.required<Toast[]>();                 // { id, tone: 'success'|'error'|'info', message, ttlMs }
  dismissed = output<string>();
}

// EmptyState — zero-result / first-run
@Component({ selector: 'ui-empty-state' })
export class EmptyStateComponent {
  icon = input('book');
  title = input.required<string>();
  description = input('');
  actionLabel = input('');
  actioned = output<void>();
}

// Modal — confirm destructive actions
@Component({ selector: 'ui-modal' })
export class ModalComponent {
  open = model.required<boolean>();
  title = input.required<string>();
  confirmed = output<void>();
  cancelled = output<void>();
}
```

Additional composed primitives: `ui-cover` (image with fallback spine-colored placeholder showing title initials), `ui-filter-bar` (genre chips + status select), `ui-review-card` (review display), `ui-status-select` (reading item status changer).

---

##### specs/03-book-catalog-and-detail.md

## 1. Availability State Machine

```
Available ──(loan)──▶ OnLoan ──(return, copiesOnLoan < copiesTotal)──▶ Available
Available/OnLoan ──(admin: under maintenance/acquisition)──▶ InCataloguing ──(admin: ready)──▶ Available
Available/OnLoan/InCataloguing ──(admin: withdraw)──▶ Retired (terminal; hidden from default catalog, visible in admin)
```

Rules:
- `copiesOnLoan` may never exceed `copiesTotal` (DB check + service validation); loan = increment `copiesOnLoan` and set `Status = OnLoan` in one transaction; return = decrement; if `copiesOnLoan == 0` after return → `Available`.
- `Retired` is terminal — no transition back; retired books return 404 from the public detail endpoint and are excluded from catalog/search, but remain in admin listings.
- `InCataloguing` blocks loans and hides from default catalog but is searchable by admin with a flag.

## 2. Controller Endpoints — BooksController

Route prefix: `api/books`. All responses wrapped in `ApiResponseEnvelope<T>`. All 400/404/409/500 bodies are `{ success: false, error: { code, message, details? }, data: null, meta: { requestId } }`.

### `GET api/books` — paginated catalog with filters, sort, FTS
- Attributes: `[ApiController]`, `[Route("api/[controller]")]`, `[HttpGet]`, `[AllowAnonymous]`
- Query params (bind `BookQuery`): `page` (default 1), `pageSize` (default 12, max 100), `query` (FTS5 match syntax; sanitized), `genre`, `authorId`, `status`, `sortBy` (`relevance|title|publishedYear|rating`; default `title`; forced to `relevance` when `query` present), `sortDir`, `publishedYearFrom`, `publishedYearTo`.
- Response 200: envelope `data: PagedResult<BookSummaryDto>` — excludes `Retired`, excludes unpublished reviews from rating.
- Errors: 400 `VALIDATION_ERROR` (pageSize > 100, malformed enum), 429 `RATE_LIMITED`.

### `GET api/books/{id}` — book detail
- `[HttpGet("{id}")]`, `[AllowAnonymous]`
- Response 200: `data: BookDto` with authors, genres, aggregated `averageRating`/`reviewCount` (published only).
- Errors: 404 `NOT_FOUND` (unknown id, or book is `Retired` for non-admin), 400 `VALIDATION_ERROR` (id not a GUID).

### `GET api/books/{id}/reviews` — published reviews for a book (paginated)
- `[HttpGet("{id}/reviews")]`, `[AllowAnonymous]`; query `page`, `pageSize`.
- 200: `PagedResult<ReviewDto>` sorted `createdAt desc`. 404 if book missing/retired.

### `GET api/books/search-suggest?q=…` — lightweight typeahead
- `[HttpGet("search-suggest")]`, `[AllowAnonymous]`, top 8 by FTS prefix match; 200: `data: BookSummaryDto[]`.

### `POST api/books` — create (admin)
- `[HttpPost]`, `[Authorize(Roles = "Admin")]`; body `CreateBookRequest`.
- 201 `Created` with `Location: api/books/{id}` and `data: BookDto`. Validations: authorIds must exist; ISBN format (13 or 10) + uniqueness → 409 `CONFLICT` with code `ISBN_EXISTS`; 400 `VALIDATION_ERROR` otherwise.

### `PUT api/books/{id}` — full update (admin)
- `[HttpPut("{id}")]`, `[Authorize(Roles = "Admin")]`; body `UpdateBookRequest`.
- 200 with `data: BookDto`; 404; 409 `ISBN_EXISTS`; 400.

### `PATCH api/books/{id}/availability` — availability transition (admin)
- `[HttpPatch("{id}/availability")]`, `[Authorize(Roles = "Admin")]`; body `AvailabilityUpdateRequest`.
- Enforces the state machine + `copiesOnLoan ≤ copiesTotal`; 409 `CONFLICT` with message describing the illegal transition (e.g., `RETIRED_TERMINAL`); 200 with updated `BookDto`.

### `DELETE api/books/{id}` — withdraw (admin)
- `[HttpDelete("{id}")]`, `[Authorize(Roles = "Admin")]`. Soft semantics: sets `Retired` if the book has reading-list items or reviews; hard delete otherwise (cascades reviews/items per FK).
- 204 `NoContent` (envelope `{ success: true, data: null }`); 404.

## 3. Controller Endpoints — AuthorsController

- `GET api/authors` — `[HttpGet]`, `[AllowAnonymous]`; `page`, `pageSize`, `search` (name prefix/FTS); 200 `PagedResult<AuthorDto>`.
- `GET api/authors/{id}` — 200 `data: { author: AuthorDto, books: BookSummaryDto[] }` (sorted by publishedYear desc, excluding Retired); 404.
- `POST api/authors` / `PUT api/authors/{id}` / `DELETE api/authors/{id}` — `[Authorize(Roles = "Admin")]`; 201/200/204; 409 `CONFLICT` if delete would orphan a book (authors are removed from `book_authors` instead — service chooses: delete allowed only when no books, otherwise 409 `AUTHOR_HAS_BOOKS`).

## 4. Full-Text Search Details

- Query is passed to FTS5 via `books_fts MATCH`; user input sanitized: strip FTS operators (`* " ( ) NEAR OR AND NOT -`), wrap tokens as `token*` for prefix matching, cap length at 100 chars.
- Ranking: `bm25(books_fts)` ascending joined to books; relevance sort uses this; ties broken by title asc.
- Empty/whitespace query → plain paginated catalog with chosen sort (no FTS join).
- Performance: search endpoint must stay < 150 ms on the seeded corpus; indexes per DDL section; `EXPLAIN QUERY PLAN` check documented in Task 3 acceptance.

## 5. Frontend Behavior (Feature Module 1)

- Catalog store: `createStore<PagedResult<BookSummaryDto>>` holds `page`, filters (`genre`, `status`, `authorId`), `sortBy`, `query`; `refresh()` on filter change resets to page 1; URL-synced via query params (shareable/refresh-safe).
- BookCard grid uses `@for` track `book.id`; loading shows 12 Skeleton `cover` shapes; error shows EmptyState with retry.
- Detail store fetches book + reviews (separate stores); "Add to reading list" quick action opens Drawer listing the user's lists with create-new inline; unauthenticated users are routed to login with return URL.
- Edge cases handled in UI: 404 book → friendly "This book has been withdrawn" EmptyState; rate-limit toast on 429; offline/offline-retry banner via retry interceptor; cover image error → fallback spine placeholder; empty search results → EmptyState with "Clear search" action.

## 6. Edge Cases (backend contract)

1. `pageSize=0` or `>100` → 400 `VALIDATION_ERROR` with per-field details.
2. Non-GUID `{id}` → 400; unknown GUID → 404; Retired book as Reader → 404; as Admin → 200.
3. Concurrent availability updates → EF `DbUpdateConcurrencyException` → 409 `CONFLICT` (`STALE_VERSION`), client re-fetches.
4. `query` containing only FTS operators → treated as empty query.
5. `genre` that doesn't exist → empty page 200 result (not an error).
6. `page` beyond `totalPages` → 200 with empty `items`, correct `totalCount`.
7. Loan when `copiesOnLoan == copiesTotal` → 409 `CONFLICT` (`NO_COPIES_AVAILABLE`).
8. Create with nonexistent `authorIds` → 400 `VALIDATION_ERROR` (field `authorIds`).
9. Retired book returned by search-suggest → filtered out for Readers.

---

##### specs/04-reading-list-and-reviews.md

## 1. Reading Lists — Domain Rules

- Every authenticated user owns unlimited lists; lists have `name` (unique per owner, case-insensitive — service enforced), optional description, `isPublic` visibility.
- Items are ordered by dense `position` starting at 1; add appends by default; reorder renumbers all affected positions in one transaction; `(listId, bookId)` unique — re-adding an existing book is a 409 `BOOK_ALREADY_IN_LIST` (not an update).
- Visibility: owner or Admin sees any list; other users see only `isPublic` lists; 404 otherwise (no existence leak).
- Deleting a list cascades items; deleting a book removes its items from all lists (FK cascade).

## 2. ReadingListsController Endpoints

Prefix `api/reading-lists`; all require `[Authorize]` unless noted.

- `GET api/reading-lists` — `[HttpGet]`, own lists (Admin may pass `?ownerId=`); `page`, `pageSize`; 200 `PagedResult<ReadingListDto>` with `itemCount`.
- `POST api/reading-lists` — `[HttpPost]`; body `CreateReadingListRequest`; 201 + `Location` + `ReadingListDto`; 409 `LIST_NAME_EXISTS` for duplicate per-owner name; 400 on validation.
- `GET api/reading-lists/{id}` — `[HttpGet("{id}")]`, `[AllowAnonymous]` if `isPublic`; returns `data: { list: ReadingListDto, items: ReadingListItemDto[] }` sorted by `position`; 403 `FORBIDDEN` when private and not owner/admin.
- `PUT api/reading-lists/{id}` — `[HttpPut("{id}")]` (owner/admin); body `CreateReadingListRequest`; 200 updated; 404; 409 name conflict.
- `DELETE api/reading-lists/{id}` — `[HttpDelete("{id}")]` (owner/admin); 204.
- `POST api/reading-lists/{id}/items` — `[HttpPost("{id}/items")]` (owner/admin); body `AddListItemRequest`; validates book exists and is not `Retired` (404 / 409 `BOOK_RETIRED`); 201 + `ReadingListItemDto` at appended position; 409 `BOOK_ALREADY_IN_LIST`.
- `PATCH api/reading-lists/{id}/items/{itemId}` — update `status` (`ReadingItemStatus`), `note`, or `position`; body `{ status?, note?, position? }`; moving to an occupied position swaps/shifts (service renumbers); 200 with updated item; 404 item/list mismatch.
- `DELETE api/reading-lists/{id}/items/{itemId}` — 204; positions compacted afterwards.
- `POST api/reading-lists/{id}/items/reorder` — body `{ itemIds: string[] }` full order array; service renumbers 1..n; 200 with items in new order; 400 if array length ≠ item count or contains foreign ids.

## 3. Reviews — Validation Rules

- **One review per user per book**: enforced by DB `UNIQUE (book_id, user_id)` **and** service pre-check; second submission → 409 `REVIEW_EXISTS` with message "You have already reviewed this book"; user may edit their existing review instead (`PUT`).
- `rating` required integer 1–5; `title` ≤ 140; `body` ≤ 4000; at least one of title/body required (rating-only reviews allowed).
- Reviews attach to books regardless of availability, but not to `Retired` books (404 from user perspective).
- New reviews default `isPublished = true`; admins may unpublish (`isPublished = false`), which hides from listings and aggregate rating.
- Own review editing: full replace of rating/title/body; `updatedAt` bumped.
- Aggregate `averageRating` = mean of published reviews rounded to 1 decimal; recomputed in queries, not stored.

## 4. ReviewsController Endpoints

Prefix `api/books/{bookId}/reviews` (reviews are book-scoped) + admin surface.

- `GET api/books/{bookId}/reviews` — `[HttpGet]`, `[AllowAnonymous]`; published only; `page`, `pageSize`; 200 `PagedResult<ReviewDto>`.
- `POST api/books/{bookId}/reviews` — `[HttpPost]`, `[Authorize]`; body `CreateReviewRequest`; 201 + `ReviewDto`; 404 book missing/retired; 409 `REVIEW_EXISTS`; 400 validation; 429 rate limit (5/min/user).
- `GET api/books/{bookId}/reviews/me` — `[HttpGet("me")]`, `[Authorize]`; 200 with the caller's review or `data: null`.
- `PUT api/books/{bookId}/reviews/{id}` — `[HttpPut("{id}")]`, `[Authorize]`; owner only (403 otherwise); 200 updated; 404 mismatch.
- `DELETE api/books/{bookId}/reviews/{id}` — owner or Admin; 204.
- Admin (AdminController, `[Authorize(Roles = "Admin")]`):
  - `GET api/admin/reviews?isPublished=&page=` — moderation queue/list, includes unpublished, sorted `createdAt desc`.
  - `PATCH api/admin/reviews/{id}/publish` — body `{ isPublished: boolean }`; 200; 404.
  - `DELETE api/admin/reviews/{id}` — hard delete; 204.
  - `GET api/admin/reading-lists?ownerId=&page=` — oversight listing of all lists.
  - `PATCH api/admin/books/{id}/availability` — alias of the availability transition (same contract).

## 5. Filtering & Telemetry

- Frontend list page filters: by item status chip row (`WantToRead | Reading | Finished | Paused`), sorted by `position` (custom order), title, or `addedAt`; filters are local to the loaded list (lists are bounded in size), synced to query params.
- Backend telemetry (OpenTelemetry-compatible logger scopes, no external service required):
  - Structured log per request: `requestId`, route, userId, latency ms, status code; logged by middleware.
  - Domain counters logged on transitions: `book.loaned`, `book.returned`, `list.item_added`, `review.created`, `review.moderated` — emitted as log events with dimensions `{ bookId, userId, listId }`.
  - Aggregated readout endpoint `GET api/admin/stats` (Admin): totals for books, reviews, lists, items, plus 7-day counter summaries — used by a simple admin dashboard card.
- Frontend telemetry: `loadingInterceptor` durations pushed to the same envelope `meta.requestId`; console-safe (no third-party SDK in scope).

## 6. Error Handling Summary (Feature Module 2)

| Situation                                   | Status | Error code            |
|---------------------------------------------|--------|-----------------------|
| Unauthenticated write                       | 401    | `UNAUTHORIZED`        |
| Private list of another user                | 403/404| `FORBIDDEN` / `NOT_FOUND` |
| Duplicate list name (per owner)             | 409    | `LIST_NAME_EXISTS`    |
| Book already in list                        | 409    | `BOOK_ALREADY_IN_LIST`|
| Re-add retired book to list                 | 409    | `BOOK_RETIRED`        |
| Reorder array mismatch                      | 400    | `VALIDATION_ERROR`    |
| Second review by same user                  | 409    | `REVIEW_EXISTS`       |
| Edit someone else's review                  | 403    | `FORBIDDEN`           |
| Rating out of range / fields too long       | 400    | `VALIDATION_ERROR`    |
| Review write rate limit                     | 429    | `RATE_LIMITED`        |
| Stale concurrent edit                       | 409    | `STALE_VERSION`       |
| Unhandled server fault                      | 500    | `INTERNAL` (+requestId)|

All failures surface as envelope errors; the frontend toasts the `message`, stores set error state, and optimistic item updates roll back on any non-2xx.

---

## Cross-Cutting Acceptance Criteria

1. Both feature modules work end-to-end against the seeded SQLite DB with FE 5106 ↔ BE 8106.
2. Every endpoint documented above exists in Swagger UI at `/swagger` with envelope response types.
3. No endpoint returns a raw (non-envelope) body, including errors and 204s.
4. Repository pattern honored: no `DbContext` usage in controllers.
5. `turbo build` and `docker compose up` both succeed; the compose stack contains no database service.


## Audit hardening (verified)
- Runtime ports are immutable: frontend `5106`, backend `8106`, database `embedded-sqlite`; CORS allows `http://localhost:5106` only.
- Tailwind CSS v4 is mandatory: use `@import "tailwindcss";` and an inline `@theme` block; no `tailwind.config.js` or legacy directives.
- Mobile-first acceptance is explicit at 360px, 390px, and 430px card layouts; every interactive control has a minimum 44x44px touch envelope.
- API contracts include versioned DTOs, validation/error envelopes, pagination, and matching persistence DDL/ORM migrations with no placeholders.
