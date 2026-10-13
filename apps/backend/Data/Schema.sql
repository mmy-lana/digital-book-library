-- Digital Book Library — authoritative SQLite schema (specs/01-core.md §1)
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS users (
    id            TEXT PRIMARY KEY,
    email         TEXT NOT NULL UNIQUE COLLATE NOCASE,
    display_name  TEXT NOT NULL,
    role          TEXT NOT NULL DEFAULT 'Reader' CHECK (role IN ('Reader','Admin')),
    password_hash TEXT NOT NULL,
    created_at    TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    updated_at    TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
);

CREATE TABLE IF NOT EXISTS authors (
    id          TEXT PRIMARY KEY,
    full_name   TEXT NOT NULL,
    sort_name   TEXT NOT NULL,
    biography   TEXT,
    created_at  TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
);

CREATE TABLE IF NOT EXISTS books (
    id             TEXT PRIMARY KEY,
    title          TEXT NOT NULL,
    subtitle       TEXT,
    isbn           TEXT UNIQUE,
    description    TEXT,
    cover_url      TEXT,
    language       TEXT NOT NULL DEFAULT 'en',
    page_count     INTEGER CHECK (page_count IS NULL OR page_count > 0),
    published_year INTEGER CHECK (published_year IS NULL OR (published_year BETWEEN 1000 AND 2100)),
    status         TEXT NOT NULL DEFAULT 'Available' CHECK (status IN ('Available','OnLoan','InCataloguing','Retired')),
    copies_total   INTEGER NOT NULL DEFAULT 1 CHECK (copies_total >= 0),
    copies_on_loan INTEGER NOT NULL DEFAULT 0 CHECK (copies_on_loan >= 0 AND copies_on_loan <= copies_total),
    row_version    BLOB NOT NULL,
    created_at     TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    updated_at     TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
);

CREATE TABLE IF NOT EXISTS book_authors (
    book_id      TEXT NOT NULL REFERENCES books(id) ON DELETE CASCADE,
    author_id    TEXT NOT NULL REFERENCES authors(id) ON DELETE CASCADE,
    author_order INTEGER NOT NULL DEFAULT 0,
    PRIMARY KEY (book_id, author_id)
);

CREATE TABLE IF NOT EXISTS genres (
    id   TEXT PRIMARY KEY,
    name TEXT NOT NULL UNIQUE
);

CREATE TABLE IF NOT EXISTS book_genres (
    book_id  TEXT NOT NULL REFERENCES books(id) ON DELETE CASCADE,
    genre_id TEXT NOT NULL REFERENCES genres(id) ON DELETE CASCADE,
    PRIMARY KEY (book_id, genre_id)
);

CREATE TABLE IF NOT EXISTS reading_lists (
    id          TEXT PRIMARY KEY,
    owner_id    TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    name        TEXT NOT NULL CHECK (length(name) BETWEEN 1 AND 120),
    description TEXT,
    is_public   INTEGER NOT NULL DEFAULT 0,
    created_at  TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    updated_at  TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
);

CREATE TABLE IF NOT EXISTS reading_list_items (
    id              TEXT PRIMARY KEY,
    reading_list_id TEXT NOT NULL REFERENCES reading_lists(id) ON DELETE CASCADE,
    book_id         TEXT NOT NULL REFERENCES books(id) ON DELETE CASCADE,
    position        INTEGER NOT NULL CHECK (position > 0),
    note            TEXT,
    status          TEXT NOT NULL DEFAULT 'WantToRead' CHECK (status IN ('WantToRead','Reading','Finished','Paused')),
    added_at        TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    row_version     BLOB NOT NULL,
    UNIQUE (reading_list_id, book_id),
    UNIQUE (reading_list_id, position)
);

CREATE TABLE IF NOT EXISTS reviews (
    id           TEXT PRIMARY KEY,
    book_id      TEXT NOT NULL REFERENCES books(id) ON DELETE CASCADE,
    user_id      TEXT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    rating       INTEGER NOT NULL CHECK (rating BETWEEN 1 AND 5),
    title        TEXT CHECK (title IS NULL OR length(title) <= 140),
    body         TEXT CHECK (body IS NULL OR length(body) <= 4000),
    is_published INTEGER NOT NULL DEFAULT 1,
    created_at   TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    updated_at   TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
    UNIQUE (book_id, user_id)
);

CREATE INDEX IF NOT EXISTS idx_books_title     ON books(title COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS idx_books_status    ON books(status);
CREATE INDEX IF NOT EXISTS idx_books_published ON books(published_year DESC);
CREATE INDEX IF NOT EXISTS idx_authors_name    ON authors(full_name COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS idx_book_authors_auth ON book_authors(author_id);
CREATE INDEX IF NOT EXISTS idx_reading_lists_own ON reading_lists(owner_id);
CREATE INDEX IF NOT EXISTS idx_rli_list        ON reading_list_items(reading_list_id, position);
CREATE INDEX IF NOT EXISTS idx_rli_book        ON reading_list_items(book_id);
CREATE INDEX IF NOT EXISTS idx_reviews_user    ON reviews(user_id);

CREATE VIRTUAL TABLE IF NOT EXISTS books_fts USING fts5(
    title, subtitle, description,
    content='books', content_rowid='rowid',
    tokenize='porter unicode61'
);
