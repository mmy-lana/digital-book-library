using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DigitalBookLibrary.Api.Repositories;

public sealed class BookRepository(LibraryDbContext db) : IBookRepository
{
    private static PagedResult<T> Page<T>(IReadOnlyList<T> items, int page, int pageSize, int total)
        => new() { Items = items, Page = page, PageSize = pageSize, TotalCount = total, TotalPages = (int)Math.Ceiling(total / (double)pageSize) };

    public async Task<PagedResult<Book>> SearchAsync(BookQuery q, bool includeRetired, CancellationToken ct)
    {
        var page = Math.Max(1, q.Page);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var books = db.Books
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Include(b => b.BookGenres).ThenInclude(bg => bg.Genre)
            .Include(b => b.Reviews.Where(r => r.IsPublished))
            .AsNoTracking()
            .AsQueryable();

        if (!includeRetired) books = books.Where(b => b.Status != BookStatus.Retired);

        // FTS search via books_fts (bm25-ranked id list, then filtered/joined in LINQ)
        var ftsQuery = FtsSanitizer.Build(q.Query);
        List<string>? rankedIds = null;
        if (ftsQuery is not null)
        {
            rankedIds = await db.Database.SqlQuery<string>($"""
                SELECT b.id AS Value
                FROM books_fts f
                JOIN books b ON b.rowid = f.rowid
                WHERE books_fts MATCH {ftsQuery}
                ORDER BY bm25(books_fts), b.title
                LIMIT 500
                """).ToListAsync(ct);
            books = books.Where(b => rankedIds.Contains(b.Id));
        }

        if (!string.IsNullOrWhiteSpace(q.Genre))
            books = books.Where(b => b.BookGenres.Any(bg => bg.Genre.Name == q.Genre));
        if (!string.IsNullOrWhiteSpace(q.AuthorId) && Guid.TryParse(q.AuthorId, out var authorGuid))
            books = books.Where(b => b.BookAuthors.Any(ba => ba.AuthorId == authorGuid.ToString()));
        if (q.Status is not null)
            books = books.Where(b => b.Status == q.Status);
        if (q.PublishedYearFrom is not null)
            books = books.Where(b => b.PublishedYear >= q.PublishedYearFrom);
        if (q.PublishedYearTo is not null)
            books = books.Where(b => b.PublishedYear <= q.PublishedYearTo);

        var total = await books.CountAsync(ct);
        var allLookup = (await books.ToListAsync(ct)).ToDictionary(b => b.Id);

        var sortBy = ftsQuery is not null ? BookSortBy.Relevance : q.SortBy;
        var desc = string.Equals(q.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        if (sortBy == BookSortBy.Relevance && rankedIds is not null)
        {
            // bm25 order from FTS, then paginate in memory
            var ranked = rankedIds
                .Select(id => allLookup[id])
                .Where(b => b is not null)
                .ToList();
            var rankTotal = ranked.Count;
            var rankItems = ranked.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Page(rankItems, page, pageSize, rankTotal);
        }
        IOrderedQueryable<Book> ordered = sortBy switch
        {
            BookSortBy.PublishedYear => desc ? books.OrderByDescending(b => b.PublishedYear ?? 0).ThenBy(b => b.Title) : books.OrderBy(b => b.PublishedYear ?? 0).ThenBy(b => b.Title),
            BookSortBy.Rating => books.OrderByDescending(b => b.Reviews.Any() ? b.Reviews.Average(r => r.Rating) : 0).ThenBy(b => b.Title),
            BookSortBy.Relevance => books.OrderBy(b => b.Title),
            _ => desc ? books.OrderByDescending(b => b.Title) : books.OrderBy(b => b.Title),
        };

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Page(items, page, pageSize, total);
    }

    public Task<Book?> GetByIdAsync(string id, CancellationToken ct) =>
        db.Books
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Include(b => b.BookGenres).ThenInclude(bg => bg.Genre)
            .Include(b => b.Reviews.Where(r => r.IsPublished))
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, ct);

    public Task<bool> IsbnExistsAsync(string isbn, string? excludeBookId, CancellationToken ct) =>
        db.Books.AnyAsync(b => b.Isbn == isbn && (excludeBookId == null || b.Id != excludeBookId), ct);

    public async Task AddAsync(Book book, CancellationToken ct)
    {
        db.Books.Add(book);
        await db.SaveChangesAsync(ct);
        FtsSanitizer.RebuildFts(db);
    }

    public async Task DeleteAsync(Book book, CancellationToken ct)
    {
        db.Books.Remove(book);
        await db.SaveChangesAsync(ct);
        FtsSanitizer.RebuildFts(db);
    }

    public Task<IReadOnlyList<Author>> GetAuthorsAsync(string bookId, CancellationToken ct) =>
        db.BookAuthors.Where(ba => ba.BookId == bookId).OrderBy(ba => ba.AuthorOrder)
            .Select(ba => ba.Author).ToListAsync(ct).ContinueWith(t => (IReadOnlyList<Author>)t.Result, ct);
}

public sealed class AuthorRepository(LibraryDbContext db) : IAuthorRepository
{
    private static PagedResult<T> Page<T>(IReadOnlyList<T> items, int page, int pageSize, int total)
        => new() { Items = items, Page = page, PageSize = pageSize, TotalCount = total, TotalPages = (int)Math.Ceiling(total / (double)pageSize) };

    public async Task<PagedResult<Author>> ListAsync(PageRequest page, string? search, CancellationToken ct)
    {
        var p = Math.Max(1, page.Page);
        var ps = Math.Clamp(page.PageSize, 1, 100);
        var query = db.Authors.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(a => a.FullName.ToLower().Contains(search.ToLower()));
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(a => a.SortName).Skip((p - 1) * ps).Take(ps).ToListAsync(ct);
        return Page(items, p, ps, total);
    }

    public Task<Author?> GetByIdAsync(string id, CancellationToken ct) =>
        db.Authors.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task AddAsync(Author author, CancellationToken ct)
    {
        db.Authors.Add(author);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(string id, CancellationToken ct)
    {
        await db.Authors.Where(a => a.Id == id).ExecuteDeleteAsync(ct);
    }

    public Task<bool> HasBooksAsync(string id, CancellationToken ct) =>
        db.BookAuthors.AnyAsync(ba => ba.AuthorId == id, ct);

    public Task<int> CountAsync(CancellationToken ct) => db.Authors.CountAsync(ct);
}

public sealed class ReadingListRepository(LibraryDbContext db) : IReadingListRepository
{
    private static PagedResult<T> Page<T>(IReadOnlyList<T> items, int page, int pageSize, int total)
        => new() { Items = items, Page = page, PageSize = pageSize, TotalCount = total, TotalPages = (int)Math.Ceiling(total / (double)pageSize) };

    public async Task<PagedResult<ReadingList>> ListByOwnerAsync(string ownerId, PageRequest page, CancellationToken ct)
    {
        var p = Math.Max(1, page.Page);
        var ps = Math.Clamp(page.PageSize, 1, 100);
        var query = db.ReadingLists.AsNoTracking().Where(l => l.OwnerId == ownerId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(l => l.CreatedAt).Skip((p - 1) * ps).Take(ps)
            .Include(l => l.Items).ToListAsync(ct);
        return Page(items, p, ps, total);
    }

    public Task<ReadingList?> GetByIdAsync(string id, CancellationToken ct) =>
        db.ReadingLists.Include(l => l.Items.OrderBy(i => i.Position)).FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task AddAsync(ReadingList list, CancellationToken ct)
    {
        db.ReadingLists.Add(list);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ReadingList list, CancellationToken ct)
    {
        list.UpdatedAt = DateTime.UtcNow;
        db.ReadingLists.Update(list);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(ReadingList list, CancellationToken ct)
    {
        db.ReadingLists.Remove(list);
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> NameExistsAsync(string ownerId, string name, string? excludeListId, CancellationToken ct) =>
        db.ReadingLists.AnyAsync(l => l.OwnerId == ownerId && l.Name.ToLower() == name.ToLower() && (excludeListId == null || l.Id != excludeListId), ct);

    public Task<ReadingListItem?> GetItemAsync(string listId, string itemId, CancellationToken ct) =>
        db.ReadingListItems.FirstOrDefaultAsync(i => i.Id == itemId && i.ReadingListId == listId, ct);

    public Task<IReadOnlyList<ReadingListItem>> GetItemsAsync(string listId, CancellationToken ct) =>
        db.ReadingListItems.AsNoTracking().Where(i => i.ReadingListId == listId).OrderBy(i => i.Position)
            .ToListAsync(ct).ContinueWith(t => (IReadOnlyList<ReadingListItem>)t.Result, ct);

    public async Task AddItemAsync(ReadingListItem item, CancellationToken ct)
    {
        item.RowVersion = Guid.NewGuid().ToByteArray();
        db.ReadingListItems.Add(item);
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> ItemExistsAsync(string listId, string bookId, CancellationToken ct) =>
        db.ReadingListItems.AnyAsync(i => i.ReadingListId == listId && i.BookId == bookId, ct);

    public async Task UpdateItemAsync(ReadingListItem item, CancellationToken ct)
    {
        item.RowVersion = Guid.NewGuid().ToByteArray();
        db.ReadingListItems.Update(item);
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveItemAsync(ReadingListItem item, CancellationToken ct)
    {
        db.ReadingListItems.Remove(item);
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> NextPositionAsync(string listId, CancellationToken ct)
    {
        var hasItems = await db.ReadingListItems.Where(i => i.ReadingListId == listId).AnyAsync(ct);
        return hasItems ? await db.ReadingListItems.Where(i => i.ReadingListId == listId).MaxAsync(i => i.Position, ct) + 1 : 1;
    }

    public Task<int> CountItemsAsync(string listId, CancellationToken ct) =>
        db.ReadingListItems.CountAsync(i => i.ReadingListId == listId, ct);
}

public sealed class ReviewRepository(LibraryDbContext db) : IReviewRepository
{
    private static PagedResult<T> Page<T>(IReadOnlyList<T> items, int page, int pageSize, int total)
        => new() { Items = items, Page = page, PageSize = pageSize, TotalCount = total, TotalPages = (int)Math.Ceiling(total / (double)pageSize) };

    public async Task<PagedResult<Review>> ListByBookAsync(string bookId, PageRequest page, bool includeUnpublished, CancellationToken ct)
    {
        var p = Math.Max(1, page.Page);
        var ps = Math.Clamp(page.PageSize, 1, 100);
        var query = db.Reviews.AsNoTracking().Where(r => r.BookId == bookId);
        if (!includeUnpublished) query = query.Where(r => r.IsPublished);
        var total = await query.CountAsync(ct);
        var items = await query.Include(r => r.User).OrderByDescending(r => r.CreatedAt).Skip((p - 1) * ps).Take(ps).ToListAsync(ct);
        return Page(items, p, ps, total);
    }

    public async Task<PagedResult<Review>> ListAllAsync(bool? isPublished, PageRequest page, CancellationToken ct)
    {
        var p = Math.Max(1, page.Page);
        var ps = Math.Clamp(page.PageSize, 1, 100);
        var query = db.Reviews.AsNoTracking().Include(r => r.User).Include(r => r.Book).AsQueryable();
        if (isPublished is not null) query = query.Where(r => r.IsPublished == isPublished);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(r => r.CreatedAt).Skip((p - 1) * ps).Take(ps).ToListAsync(ct);
        return Page(items, p, ps, total);
    }

    public Task<Review?> GetByIdAsync(string id, CancellationToken ct) =>
        db.Reviews.Include(r => r.User).FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<Review?> GetByUserAndBookAsync(string userId, string bookId, CancellationToken ct) =>
        db.Reviews.FirstOrDefaultAsync(r => r.UserId == userId && r.BookId == bookId, ct);

    public async Task AddAsync(Review review, CancellationToken ct)
    {
        db.Reviews.Add(review);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Review review, CancellationToken ct)
    {
        review.UpdatedAt = DateTime.UtcNow;
        db.Reviews.Update(review);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Review review, CancellationToken ct)
    {
        db.Reviews.Remove(review);
        await db.SaveChangesAsync(ct);
    }

    public async Task<double> AverageRatingAsync(string bookId, CancellationToken ct)
    {
        var hasReviews = await db.Reviews.Where(r => r.BookId == bookId && r.IsPublished).AnyAsync(ct);
        return hasReviews
            ? await db.Reviews.Where(r => r.BookId == bookId && r.IsPublished).AverageAsync(r => (double)r.Rating, ct)
            : 0.0;
    }
}

public sealed class UserRepository(LibraryDbContext db) : IUserRepository
{
    public Task<User?> GetByEmailAsync(string email, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower(), ct);

    public Task<User?> GetByIdAsync(string id, CancellationToken ct) => db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Email.ToLower() == email.ToLower(), ct);

    public async Task AddAsync(User user, CancellationToken ct)
    {
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class AdminRepository(LibraryDbContext db) : IAdminRepository
{
    public async Task<AdminStatsDto> GetStatsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return new AdminStatsDto(
            await db.Books.CountAsync(ct),
            await db.Reviews.CountAsync(ct),
            await db.ReadingLists.CountAsync(ct),
            await db.ReadingListItems.CountAsync(ct),
            await db.Reviews.CountAsync(r => r.CreatedAt >= now.AddDays(-7), ct),
            await db.ReadingListItems.CountAsync(i => i.AddedAt >= now.AddDays(-7), ct));
    }
}
