using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DigitalBookLibrary.Api.Controllers;

[ApiController]
[Route("api/books")]
[Produces("application/json")]
public sealed class BooksController(IBookService books, IReviewService reviews) : ControllerBase
{
    private bool IsAdmin => User.IsInRole("Admin");

    [EnableRateLimiting("reads")]
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List([FromQuery] BookQuery query, CancellationToken ct)
    {
        // A model property named "Query" is shadowed by the reserved query-string key; bind it explicitly.
        if (Request.Query.TryGetValue("query", out var q) && !string.IsNullOrWhiteSpace(q))
            query = query with { Query = q.ToString() };
        var result = await books.SearchAsync(query, IsAdmin, ct);
        return this.EnvelopeOk(result, EnvelopeMetaFactory.ForPage(HttpContext, result.Page, result.PageSize, result.TotalCount, result.TotalPages));
    }

    [HttpGet("search-suggest")]
    [AllowAnonymous]
    public async Task<IActionResult> Suggest([FromQuery(Name = "q")] string? query, CancellationToken ct)
        => this.EnvelopeOk(await books.SearchSuggestAsync(query, IsAdmin, ct));

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
        => this.EnvelopeOk(await books.GetByIdAsync(id, IsAdmin, ct));

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] CreateBookRequest request, CancellationToken ct)
    {
        var dto = await books.CreateAsync(request, ct);
        return this.EnvelopeCreated(dto, $"api/books/{dto.Id}");
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateBookRequest request, CancellationToken ct)
        => this.EnvelopeOk(await books.UpdateAsync(id, request, ct));

    [HttpPatch("{id}/availability")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Availability(string id, [FromBody] AvailabilityUpdateRequest request, CancellationToken ct)
        => this.EnvelopeOk(await books.UpdateAvailabilityAsync(id, request, ct));

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await books.DeleteAsync(id, IsAdmin, ct);
        return this.EnvelopeNoContent();
    }

    // ---- book-scoped reviews ----

    [HttpGet("{bookId}/reviews")]
    [AllowAnonymous]
    public async Task<IActionResult> ListReviews(string bookId, [FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default)
    {
        if (!Guid.TryParse(bookId, out _))
            throw new ValidationAppException(new Dictionary<string, string[]> { ["bookId"] = new[] { "BookId must be a valid GUID." } });
        var result = await reviews.ListByBookAsync(bookId, new PageRequest { Page = page, PageSize = pageSize }, ct);
        return this.EnvelopeOk(result, EnvelopeMetaFactory.ForPage(HttpContext, result.Page, result.PageSize, result.TotalCount, result.TotalPages));
    }

    [HttpGet("{bookId}/reviews/me")]
    [Authorize]
    public async Task<IActionResult> MyReview(string bookId, CancellationToken ct)
        => this.EnvelopeOk(await reviews.GetMineAsync(bookId, User.CurrentUserId(), ct));

    [EnableRateLimiting("review-writes")]
    [HttpPost("{bookId}/reviews")]
    [Authorize]
    public async Task<IActionResult> CreateReview(string bookId, [FromBody] CreateReviewRequest request, CancellationToken ct)
    {
        var dto = await reviews.CreateAsync(bookId, User.CurrentUserId(), request, ct);
        return this.EnvelopeCreated(dto, $"api/books/{bookId}/reviews/{dto.Id}");
    }

    [HttpPut("{bookId}/reviews/{reviewId}")]
    [Authorize]
    public async Task<IActionResult> UpdateReview(string bookId, string reviewId, [FromBody] UpdateReviewRequest request, CancellationToken ct)
        => this.EnvelopeOk(await reviews.UpdateAsync(bookId, reviewId, User.CurrentUserId(), IsAdmin, request, ct));

    [HttpDelete("{bookId}/reviews/{reviewId}")]
    [Authorize]
    public async Task<IActionResult> DeleteReview(string bookId, string reviewId, CancellationToken ct)
    {
        await reviews.DeleteAsync(bookId, reviewId, User.CurrentUserId(), IsAdmin, ct);
        return this.EnvelopeNoContent();
    }
}
