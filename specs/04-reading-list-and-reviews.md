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
