using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Repositories;
using DigitalBookLibrary.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DigitalBookLibrary.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Produces("application/json")]
[Authorize(Roles = "Admin")]
public sealed class AdminController(IReviewService reviews, IBookService books, IReadingListService lists, IAdminRepository adminRepo) : ControllerBase
{
    [HttpGet("reviews")]
    public async Task<IActionResult> Reviews([FromQuery] bool? isPublished, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await reviews.ModerateListAsync(isPublished, new PageRequest { Page = page, PageSize = pageSize }, ct);
        return this.EnvelopeOk(result, EnvelopeMetaFactory.ForPage(HttpContext, result.Page, result.PageSize, result.TotalCount, result.TotalPages));
    }

    [HttpPatch("reviews/{id}/publish")]
    public async Task<IActionResult> Publish(string id, [FromBody] PublishReviewRequest request, CancellationToken ct)
        => this.EnvelopeOk(await reviews.SetPublishedAsync(id, request.IsPublished, ct));

    [HttpDelete("reviews/{id}")]
    public async Task<IActionResult> DeleteReview(string id, CancellationToken ct)
    {
        await reviews.AdminDeleteAsync(id, ct);
        return this.EnvelopeNoContent();
    }

    [HttpGet("reading-lists")]
    public async Task<IActionResult> ReadingLists([FromQuery] string? ownerId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await lists.ListForOwnerAsync(User.CurrentUserId(), isAdmin: true, ownerId,
            new PageRequest { Page = page, PageSize = pageSize }, ct);
        return this.EnvelopeOk(result, EnvelopeMetaFactory.ForPage(HttpContext, result.Page, result.PageSize, result.TotalCount, result.TotalPages));
    }

    [HttpPatch("books/{id}/availability")]
    public async Task<IActionResult> Availability(string id, [FromBody] AvailabilityUpdateRequest request, CancellationToken ct)
        => this.EnvelopeOk(await books.UpdateAvailabilityAsync(id, request, ct));

    [HttpGet("stats")]
    public async Task<IActionResult> Stats(CancellationToken ct)
        => this.EnvelopeOk(await adminRepo.GetStatsAsync(ct));
}
