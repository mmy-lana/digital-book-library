using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;

namespace DigitalBookLibrary.Api.Repositories;

public interface IBookRepository
{
    Task<PagedResult<Book>> SearchAsync(BookQuery query, bool includeRetired, CancellationToken ct);
    Task<Book?> GetByIdAsync(string id, CancellationToken ct);
    Task<bool> IsbnExistsAsync(string isbn, string? excludeBookId, CancellationToken ct);
    Task AddAsync(Book book, CancellationToken ct);
    Task DeleteAsync(Book book, CancellationToken ct);
    Task<IReadOnlyList<Author>> GetAuthorsAsync(string bookId, CancellationToken ct);
}

public interface IAuthorRepository
{
    Task<PagedResult<Author>> ListAsync(PageRequest page, string? search, CancellationToken ct);
    Task<Author?> GetByIdAsync(string id, CancellationToken ct);
    Task AddAsync(Author author, CancellationToken ct);
    Task DeleteAsync(string id, CancellationToken ct);
    Task<bool> HasBooksAsync(string id, CancellationToken ct);
    Task<int> CountAsync(CancellationToken ct);
}

public interface IReadingListRepository
{
    Task<PagedResult<ReadingList>> ListByOwnerAsync(string ownerId, PageRequest page, CancellationToken ct);
    Task<ReadingList?> GetByIdAsync(string id, CancellationToken ct);
    Task AddAsync(ReadingList list, CancellationToken ct);
    Task UpdateAsync(ReadingList list, CancellationToken ct);
    Task DeleteAsync(ReadingList list, CancellationToken ct);
    Task<bool> NameExistsAsync(string ownerId, string name, string? excludeListId, CancellationToken ct);
    Task<ReadingListItem?> GetItemAsync(string listId, string itemId, CancellationToken ct);
    Task<IReadOnlyList<ReadingListItem>> GetItemsAsync(string listId, CancellationToken ct);
    Task AddItemAsync(ReadingListItem item, CancellationToken ct);
    Task<bool> ItemExistsAsync(string listId, string bookId, CancellationToken ct);
    Task UpdateItemAsync(ReadingListItem item, CancellationToken ct);
    Task RemoveItemAsync(ReadingListItem item, CancellationToken ct);
    Task<int> NextPositionAsync(string listId, CancellationToken ct);
    Task<int> CountItemsAsync(string listId, CancellationToken ct);
}

public interface IReviewRepository
{
    Task<PagedResult<Review>> ListByBookAsync(string bookId, PageRequest page, bool includeUnpublished, CancellationToken ct);
    Task<PagedResult<Review>> ListAllAsync(bool? isPublished, PageRequest page, CancellationToken ct);
    Task<Review?> GetByIdAsync(string id, CancellationToken ct);
    Task<Review?> GetByUserAndBookAsync(string userId, string bookId, CancellationToken ct);
    Task AddAsync(Review review, CancellationToken ct);
    Task UpdateAsync(Review review, CancellationToken ct);
    Task DeleteAsync(Review review, CancellationToken ct);
    Task<double> AverageRatingAsync(string bookId, CancellationToken ct);
}

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email, CancellationToken ct);
    Task<User?> GetByIdAsync(string id, CancellationToken ct);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct);
    Task AddAsync(User user, CancellationToken ct);
}

public interface IAdminRepository
{
    Task<AdminStatsDto> GetStatsAsync(CancellationToken ct);
}
