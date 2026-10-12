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
