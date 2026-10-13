using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DigitalBookLibrary.Api.Services;

public interface IReviewService
{
    Task<PagedResult<ReviewDto>> ListByBookAsync(string bookId, PageRequest page, CancellationToken ct);
    Task<ReviewDto?> GetMineAsync(string bookId, string userId, CancellationToken ct);
    Task<ReviewDto> CreateAsync(string bookId, string userId, CreateReviewRequest request, CancellationToken ct);
    Task<ReviewDto> UpdateAsync(string bookId, string reviewId, string userId, bool isAdmin, UpdateReviewRequest request, CancellationToken ct);
    Task DeleteAsync(string bookId, string reviewId, string userId, bool isAdmin, CancellationToken ct);
    Task<PagedResult<ReviewDto>> ModerateListAsync(bool? isPublished, PageRequest page, CancellationToken ct);
    Task<ReviewDto> SetPublishedAsync(string reviewId, bool isPublished, CancellationToken ct);
    Task AdminDeleteAsync(string reviewId, CancellationToken ct);
}

public sealed class ReviewService(IReviewRepository reviews, LibraryDbContext db) : IReviewService
{
    public Task<PagedResult<ReviewDto>> ListByBookAsync(string bookId, PageRequest page, CancellationToken ct)
        => ListCoreAsync(bookId, page, includeUnpublished: false, ct);

    public async Task<ReviewDto?> GetMineAsync(string bookId, string userId, CancellationToken ct)
    {
        var review = await reviews.GetByUserAndBookAsync(userId, bookId, ct);
        return review?.ToDto();
    }

    public async Task<ReviewDto> CreateAsync(string bookId, string userId, CreateReviewRequest request, CancellationToken ct)
    {
        ValidateRequest(request);
        var book = await db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bookId, ct)
            ?? throw new NotFoundAppException("Book not found.");
        if (book.Status == BookStatus.Retired)
            throw new NotFoundAppException("This book has been withdrawn.");
        if (await reviews.GetByUserAndBookAsync(userId, bookId, ct) is not null)
            throw new ConflictAppException("REVIEW_EXISTS", "You have already reviewed this book.");
        var review = new Review
        {
            BookId = bookId, UserId = userId, Rating = request.Rating,
            Title = request.Title, Body = request.Body,
            IsPublished = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        await reviews.AddAsync(review, ct);
        review.User = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        return review.ToDto();
    }

    public async Task<ReviewDto> UpdateAsync(string bookId, string reviewId, string userId, bool isAdmin, UpdateReviewRequest request, CancellationToken ct)
    {
        ValidateRequest(request);
        var review = await reviews.GetByIdAsync(reviewId, ct) ?? throw new NotFoundAppException();
        if (review.BookId != bookId) throw new NotFoundAppException();
        if (review.UserId != userId && !isAdmin) throw new ForbiddenAppException("You may only edit your own reviews.");
        review.Rating = request.Rating;
        review.Title = request.Title;
        review.Body = request.Body;
        await reviews.UpdateAsync(review, ct);
        return review.ToDto();
    }

    public async Task DeleteAsync(string bookId, string reviewId, string userId, bool isAdmin, CancellationToken ct)
    {
        var review = await reviews.GetByIdAsync(reviewId, ct) ?? throw new NotFoundAppException();
        if (review.BookId != bookId) throw new NotFoundAppException();
        if (review.UserId != userId && !isAdmin) throw new ForbiddenAppException("You may only delete your own reviews.");
        await reviews.DeleteAsync(review, ct);
    }

    public Task<PagedResult<ReviewDto>> ModerateListAsync(bool? isPublished, PageRequest page, CancellationToken ct) =>
        reviews.ListAllAsync(isPublished, page, ct).ContinueWith(t =>
        {
            var r = t.Result;
            return new PagedResult<ReviewDto>
            {
                Items = r.Items.Select(x => x.ToDto()).ToList(),
                Page = r.Page, PageSize = r.PageSize, TotalCount = r.TotalCount, TotalPages = r.TotalPages
            };
        }, ct);

    public async Task<ReviewDto> SetPublishedAsync(string reviewId, bool isPublished, CancellationToken ct)
    {
        var review = await reviews.GetByIdAsync(reviewId, ct) ?? throw new NotFoundAppException();
        review.IsPublished = isPublished;
        await reviews.UpdateAsync(review, ct);
        return review.ToDto();
    }

    public async Task AdminDeleteAsync(string reviewId, CancellationToken ct)
    {
        var review = await reviews.GetByIdAsync(reviewId, ct) ?? throw new NotFoundAppException();
        await reviews.DeleteAsync(review, ct);
    }

    private async Task<PagedResult<ReviewDto>> ListCoreAsync(string bookId, PageRequest page, bool includeUnpublished, CancellationToken ct)
    {
        var result = await reviews.ListByBookAsync(bookId, page, includeUnpublished, ct);
        return new PagedResult<ReviewDto>
        {
            Items = result.Items.Select(r => r.ToDto()).ToList(),
            Page = result.Page, PageSize = result.PageSize, TotalCount = result.TotalCount, TotalPages = result.TotalPages
        };
    }

    private static void ValidateRequest(CreateReviewRequest request)
    {
        var details = new Dictionary<string, string[]>();
        if (request.Rating is < 1 or > 5) details["rating"] = new[] { "Rating must be between 1 and 5." };
        if (string.IsNullOrWhiteSpace(request.Title) && string.IsNullOrWhiteSpace(request.Body))
            details["review"] = new[] { "Provide a title or a body for your review." };
        if (request.Title is { Length: > 140 }) details["title"] = new[] { "Title must be 140 characters or fewer." };
        if (request.Body is { Length: > 4000 }) details["body"] = new[] { "Body must be 4000 characters or fewer." };
        if (details.Count > 0) throw new ValidationAppException(details);
    }
}
