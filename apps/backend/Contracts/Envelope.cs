namespace DigitalBookLibrary.Api.Contracts;

public enum UserRole { Reader, Admin }
public enum BookStatus { Available, OnLoan, InCataloguing, Retired }
public enum ReadingItemStatus { WantToRead, Reading, Finished, Paused }
public enum BookSortBy { Relevance, Title, PublishedYear, Rating }

public sealed record ApiError(string Code, string Message, Dictionary<string, string[]>? Details = null);

public sealed record EnvelopeMeta
{
    public string RequestId { get; init; } = default!;
    public int? Page { get; init; }
    public int? PageSize { get; init; }
    public int? TotalCount { get; init; }
    public int? TotalPages { get; init; }
}

public sealed record ApiResponseEnvelope<T>(bool Success, T? Data, ApiError? Error, EnvelopeMeta? Meta);

public sealed record PageRequest
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 12;
}

public sealed record PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}

public sealed record AdminStatsDto(
    int TotalBooks, int TotalReviews, int TotalReadingLists, int TotalListItems,
    int ReviewsLast7Days, int ItemsAddedLast7Days);
