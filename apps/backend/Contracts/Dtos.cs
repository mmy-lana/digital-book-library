using System.ComponentModel.DataAnnotations;

namespace DigitalBookLibrary.Api.Contracts;

// ---- DTOs (mirror packages/shared) ----

public record AuthorDto(string Id, string FullName, string SortName, string? Biography);
public record GenreDto(string Id, string Name);

public record BookSummaryDto(
    string Id, string Title, string? Subtitle, string? CoverUrl,
    int? PublishedYear, BookStatus Status, double? AverageRating, int ReviewCount,
    IReadOnlyList<AuthorDto> Authors, IReadOnlyList<GenreDto> Genres);

public record BookDto(
    string Id, string Title, string? Subtitle, string? Isbn, string? Description,
    string? CoverUrl, string Language, int? PageCount, int? PublishedYear, BookStatus Status,
    int CopiesTotal, int CopiesOnLoan, double? AverageRating, int ReviewCount,
    IReadOnlyList<AuthorDto> Authors, IReadOnlyList<GenreDto> Genres,
    DateTime CreatedAt, DateTime UpdatedAt);

public record ReviewDto(string Id, string BookId, ReviewUserDto User, int Rating,
    string? Title, string? Body, bool IsPublished, DateTime CreatedAt, DateTime UpdatedAt);
public record ReviewUserDto(string Id, string DisplayName);

public record ReadingListDto(string Id, string Name, string? Description, bool IsPublic,
    string OwnerId, int ItemCount, DateTime CreatedAt, DateTime UpdatedAt);

public record ReadingListItemDto(string Id, string BookId, BookSummaryDto Book, int Position,
    string? Note, ReadingItemStatus Status, DateTime AddedAt);

public record AuthResponseDto(string AccessToken, AuthUserDto User, DateTime ExpiresAtUtc);
public record AuthUserDto(string Id, string Email, string DisplayName, UserRole Role);

// ---- Requests ----

public record BookQuery
{
    public int Page { get; init; } = 1;
    [Range(1, 100)] public int PageSize { get; init; } = 12;
    public string? Query { get; init; }
    public string? Genre { get; init; }
    public string? AuthorId { get; init; }
    public BookStatus? Status { get; init; }
    public BookSortBy SortBy { get; init; } = BookSortBy.Title;
    public string? SortDir { get; init; }
    [Range(1, 1000)] public int? PublishedYearFrom { get; init; }
    [Range(1000, 2100)] public int? PublishedYearTo { get; init; }
}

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
public record UpdateBookRequest : CreateBookRequest;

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

public record UpdateReviewRequest : CreateReviewRequest;

public record CreateReadingListRequest
{
    [Required, MaxLength(120)] public string Name { get; init; } = default!;
    [MaxLength(1000)] public string? Description { get; init; }
    public bool IsPublic { get; init; }
}

public record UpdateReadingListRequest : CreateReadingListRequest;

public record AddListItemRequest
{
    [Required] public string BookId { get; init; } = default!;
    [EnumDataType(typeof(ReadingItemStatus))] public ReadingItemStatus Status { get; init; } = ReadingItemStatus.WantToRead;
    [MaxLength(500)] public string? Note { get; init; }
    public int? Position { get; init; }
}

public record UpdateListItemRequest
{
    public ReadingItemStatus? Status { get; init; }
    [MaxLength(500)] public string? Note { get; init; }
    public int? Position { get; init; }
}

public record ReorderItemsRequest
{
    [Required, MinLength(1)] public IReadOnlyList<string> ItemIds { get; init; } = Array.Empty<string>();
}

public record LoginRequestDto
{
    [Required, EmailAddress] public string Email { get; init; } = default!;
    [Required] public string Password { get; init; } = default!;
}

public record RegisterRequestDto
{
    [Required, EmailAddress] public string Email { get; init; } = default!;
    [Required, MaxLength(80)] public string DisplayName { get; init; } = default!;
    [Required, MinLength(8), MaxLength(128)] public string Password { get; init; } = default!;
}

public record CreateAuthorRequest
{
    [Required, MaxLength(200)] public string FullName { get; init; } = default!;
    [Required, MaxLength(200)] public string SortName { get; init; } = default!;
    [MaxLength(4000)] public string? Biography { get; init; }
}

public record PublishReviewRequest
{
    [Required] public bool IsPublished { get; init; }
}
