using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DigitalBookLibrary.Api.Controllers;

[ApiController]
[Route("api/reading-lists")]
[Produces("application/json")]
[Authorize]
public sealed class ReadingListsController(IReadingListService lists) : ControllerBase
{
    private bool IsAdmin => User.IsInRole("Admin");

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 12,
        [FromQuery] string? ownerId = null, CancellationToken ct = default)
    {
        var result = await lists.ListForOwnerAsync(User.CurrentUserId(), IsAdmin, ownerId,
            new PageRequest { Page = page, PageSize = pageSize }, ct);
        return this.EnvelopeOk(result, EnvelopeMetaFactory.ForPage(HttpContext, result.Page, result.PageSize, result.TotalCount, result.TotalPages));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateReadingListRequest request, CancellationToken ct)
    {
        var dto = await lists.CreateAsync(User.CurrentUserId(), request, ct);
        return this.EnvelopeCreated(dto, $"api/reading-lists/{dto.Id}");
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        var (list, items) = await lists.GetByIdAsync(id, User.OptionalUserId(), IsAdmin, ct);
        return this.EnvelopeOk(new { list, items });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateReadingListRequest request, CancellationToken ct)
        => this.EnvelopeOk(await lists.UpdateAsync(id, User.CurrentUserId(), IsAdmin, request, ct));

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await lists.DeleteAsync(id, User.CurrentUserId(), IsAdmin, ct);
        return this.EnvelopeNoContent();
    }

    [HttpPost("{id}/items")]
    public async Task<IActionResult> AddItem(string id, [FromBody] AddListItemRequest request, CancellationToken ct)
    {
        var dto = await lists.AddItemAsync(id, User.CurrentUserId(), IsAdmin, request, ct);
        return this.EnvelopeCreated(dto, $"api/reading-lists/{id}/items/{dto.Id}");
    }

    [HttpPatch("{id}/items/{itemId}")]
    public async Task<IActionResult> UpdateItem(string id, string itemId, [FromBody] UpdateListItemRequest request, CancellationToken ct)
        => this.EnvelopeOk(await lists.UpdateItemAsync(id, itemId, User.CurrentUserId(), IsAdmin, request, ct));

    [HttpDelete("{id}/items/{itemId}")]
    public async Task<IActionResult> RemoveItem(string id, string itemId, CancellationToken ct)
    {
        await lists.RemoveItemAsync(id, itemId, User.CurrentUserId(), IsAdmin, ct);
        return this.EnvelopeNoContent();
    }

    [HttpPost("{id}/items/reorder")]
    public async Task<IActionResult> Reorder(string id, [FromBody] ReorderItemsRequest request, CancellationToken ct)
        => this.EnvelopeOk(await lists.ReorderAsync(id, User.CurrentUserId(), IsAdmin, request, ct));
}
