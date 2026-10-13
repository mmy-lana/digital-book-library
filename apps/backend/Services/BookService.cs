using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DigitalBookLibrary.Api.Services;

public interface IBookService
{
    Task<PagedResult<BookSummaryDto>> SearchAsync(BookQuery query, bool isAdmin, CancellationToken ct);
    Task<BookDto> GetByIdAsync(string id, bool isAdmin, CancellationToken ct);
    Task<BookDto> CreateAsync(CreateBookRequest request, CancellationToken ct);
    Task<BookDto> UpdateAsync(string id, UpdateBookRequest request, CancellationToken ct);
    Task<BookDto> UpdateAvailabilityAsync(string id, AvailabilityUpdateRequest request, CancellationToken ct);
    Task DeleteAsync(string id, bool isAdmin, CancellationToken ct);
    Task<IReadOnlyList<BookSummaryDto>> SearchSuggestAsync(string? q, bool isAdmin, CancellationToken ct);
}

public sealed class BookService(
    IBookRepository books, LibraryDbContext db) : IBookService
{
    public async Task<PagedResult<BookSummaryDto>> SearchAsync(BookQuery query, bool isAdmin, CancellationToken ct)
    {
        var result = await books.SearchAsync(query, isAdmin, ct);
        return new PagedResult<BookSummaryDto>
        {
            Items = result.Items.Select(b => b.ToSummaryDto()).ToList(),
            Page = result.Page, PageSize = result.PageSize, TotalCount = result.TotalCount, TotalPages = result.TotalPages
        };
    }

    public async Task<BookDto> GetByIdAsync(string id, bool isAdmin, CancellationToken ct)
    {
        ValidateGuid(id);
        var book = await books.GetByIdAsync(id, ct)
            ?? throw new NotFoundAppException("This book has been withdrawn or does not exist.");
        if (book.Status == BookStatus.Retired && !isAdmin)
            throw new NotFoundAppException("This book has been withdrawn or does not exist.");
        return book.ToDto();
    }

    public async Task<BookDto> CreateAsync(CreateBookRequest request, CancellationToken ct)
    {
        var book = await BuildBookAsync(new Book(), request, ct);
        if (!string.IsNullOrWhiteSpace(book.Isbn) && await books.IsbnExistsAsync(book.Isbn, null, ct))
            throw new ConflictAppException("ISBN_EXISTS", "A book with this ISBN already exists.");
        await books.AddAsync(book, ct);
        var fresh = (await books.GetByIdAsync(book.Id, ct))!;
        return fresh.ToDto();
    }

    public async Task<BookDto> UpdateAsync(string id, UpdateBookRequest request, CancellationToken ct)
    {
        ValidateGuid(id);
        var book = await db.Books
            .Include(b => b.BookAuthors)
            .Include(b => b.BookGenres)
            .FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new NotFoundAppException();

        if (!string.IsNullOrWhiteSpace(request.Isbn) && await books.IsbnExistsAsync(request.Isbn, id, ct))
            throw new ConflictAppException("ISBN_EXISTS", "A book with this ISBN already exists.");

        book.Title = request.Title;
        book.Subtitle = request.Subtitle;
        book.Isbn = request.Isbn;
        book.Description = request.Description;
        book.CoverUrl = request.CoverUrl;
        book.PageCount = request.PageCount;
        book.PublishedYear = request.PublishedYear;
        book.UpdatedAt = DateTime.UtcNow;
        book.RowVersion = Guid.NewGuid().ToByteArray();

        db.BookAuthors.RemoveRange(book.BookAuthors);
        db.BookGenres.RemoveRange(book.BookGenres);
        await db.SaveChangesAsync(ct);

        await AttachAuthorsAndGenres(book, request.AuthorIds, request.GenreIds, ct);
        book.RowVersion = Guid.NewGuid().ToByteArray();
        await db.SaveChangesAsync(ct);
        FtsSanitizer.RebuildFts(db);
        return (await books.GetByIdAsync(id, ct))!.ToDto();
    }

    public async Task<BookDto> UpdateAvailabilityAsync(string id, AvailabilityUpdateRequest request, CancellationToken ct)
    {
        ValidateGuid(id);
        if (request.CopiesOnLoan > request.CopiesTotal)
            throw new ValidationAppException(new Dictionary<string, string[]>
                { ["copiesOnLoan"] = new[] { "copiesOnLoan may not exceed copiesTotal." } });

        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new NotFoundAppException();

        var from = book.Status;
        var to = request.Status;
        if (!IsLegalTransition(from, to))
            throw new ConflictAppException("RETIRED_TERMINAL", $"Illegal availability transition: {from} → {to}. Retired is terminal; InCataloguing can only return to Available.");

        book.Status = to;
        book.CopiesTotal = request.CopiesTotal;
        book.CopiesOnLoan = Math.Min(request.CopiesOnLoan, request.CopiesTotal);
        book.UpdatedAt = DateTime.UtcNow;
        book.RowVersion = Guid.NewGuid().ToByteArray();
        await db.SaveChangesAsync(ct);
        FtsSanitizer.RebuildFts(db);
        return (await books.GetByIdAsync(id, ct))!.ToDto();
    }

    public async Task DeleteAsync(string id, bool isAdmin, CancellationToken ct)
    {
        ValidateGuid(id);
        var book = await db.Books
            .Include(b => b.Reviews)
            .Include(b => b.BookAuthors)
            .Include(b => b.BookGenres)
            .FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw new NotFoundAppException();

        var hasRefs = await db.ReadingListItems.AnyAsync(i => i.BookId == id, ct);
        if (hasRefs || !isAdmin)
        {
            // soft semantics: retire
            book.Status = BookStatus.Retired;
            book.CopiesOnLoan = 0;
            book.UpdatedAt = DateTime.UtcNow;
            book.RowVersion = Guid.NewGuid().ToByteArray();
            await db.SaveChangesAsync(ct);
        }
        else
        {
            await books.DeleteAsync(book, ct);
        }
    }

    public async Task<IReadOnlyList<BookSummaryDto>> SearchSuggestAsync(string? q, bool isAdmin, CancellationToken ct)
    {
        var result = await books.SearchAsync(new BookQuery { Query = q, PageSize = 8, SortBy = BookSortBy.Relevance }, isAdmin, ct);
        return result.Items.Select(b => b.ToSummaryDto()).ToList();
    }

    private static bool IsLegalTransition(BookStatus from, BookStatus to) => from switch
    {
        BookStatus.Retired => to == BookStatus.Retired,
        BookStatus.InCataloguing => to is BookStatus.Available or BookStatus.Retired or BookStatus.InCataloguing,
        _ => true
    };

    private static void ValidateGuid(string id)
    {
        if (!Guid.TryParse(id, out _))
            throw new ValidationAppException(new Dictionary<string, string[]> { ["id"] = new[] { "Id must be a valid GUID." } });
    }

    private async Task<Book> BuildBookAsync(Book book, CreateBookRequest request, CancellationToken ct)
    {
        book.Title = request.Title;
        book.Subtitle = request.Subtitle;
        book.Isbn = string.IsNullOrWhiteSpace(request.Isbn) ? null : request.Isbn;
        book.Description = request.Description;
        book.CoverUrl = request.CoverUrl;
        book.PageCount = request.PageCount;
        book.PublishedYear = request.PublishedYear;
        book.RowVersion = Guid.NewGuid().ToByteArray();
        book.CreatedAt = DateTime.UtcNow;
        book.UpdatedAt = DateTime.UtcNow;
        await AttachAuthorsAndGenres(book, request.AuthorIds, request.GenreIds, ct);
        return book;
    }

    private async Task AttachAuthorsAndGenres(Book book, IReadOnlyList<string> authorIds, IReadOnlyList<string> genreIds, CancellationToken ct)
    {
        var order = 0;
        foreach (var authorId in authorIds)
        {
            if (!Guid.TryParse(authorId, out _) || await db.Authors.FindAsync([authorId], ct) is null)
                throw new ValidationAppException(new Dictionary<string, string[]>
                    { ["authorIds"] = new[] { $"Author '{authorId}' does not exist." } });
            book.BookAuthors.Add(new BookAuthor { BookId = book.Id, AuthorId = authorId, AuthorOrder = order++ });
        }
        foreach (var genreId in genreIds)
        {
            if (!Guid.TryParse(genreId, out _) || await db.Genres.FindAsync([genreId], ct) is null)
                throw new ValidationAppException(new Dictionary<string, string[]>
                    { ["genreIds"] = new[] { $"Genre '{genreId}' does not exist." } });
            book.BookGenres.Add(new BookGenre { BookId = book.Id, GenreId = genreId });
        }
    }
}
