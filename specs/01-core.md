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
