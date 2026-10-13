using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Repositories;
using DigitalBookLibrary.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DigitalBookLibrary.Api.Controllers;

[ApiController]
[Route("api/authors")]
[Produces("application/json")]
public sealed class AuthorsController(
    IAuthorRepository authors, LibraryDbContext db) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 12, [FromQuery] string? search = null, CancellationToken ct = default)
    {
        var result = await authors.ListAsync(new PageRequest { Page = page, PageSize = pageSize }, search, ct);
        return this.EnvelopeOk(
            new PagedResult<AuthorDto> { Items = result.Items.Select(a => a.ToDto()).ToList(), Page = result.Page, PageSize = result.PageSize, TotalCount = result.TotalCount, TotalPages = result.TotalPages },
            EnvelopeMetaFactory.ForPage(HttpContext, result.Page, result.PageSize, result.TotalCount, result.TotalPages));
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out _))
            throw new ValidationAppException(new Dictionary<string, string[]> { ["id"] = new[] { "Id must be a valid GUID." } });
        var author = await authors.GetByIdAsync(id, ct) ?? throw new NotFoundAppException();
        var authorBooks = await db.Books.AsNoTracking()
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Include(b => b.BookGenres).ThenInclude(bg => bg.Genre)
            .Include(b => b.Reviews.Where(r => r.IsPublished))
            .Where(b => b.BookAuthors.Any(ba => ba.AuthorId == id) && b.Status != BookStatus.Retired)
            .OrderByDescending(b => b.PublishedYear ?? 0)
            .ToListAsync(ct);
        return this.EnvelopeOk(new { author = author.ToDto(), books = authorBooks.Select(b => b.ToSummaryDto()).ToList() });
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] CreateAuthorRequest request, CancellationToken ct)
    {
        var author = new Data.Author
        {
            FullName = request.FullName, SortName = request.SortName, Biography = request.Biography,
            CreatedAt = DateTime.UtcNow
        };
        await authors.AddAsync(author, ct);
        return this.EnvelopeCreated(author.ToDto(), $"api/authors/{author.Id}");
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(string id, [FromBody] CreateAuthorRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out _)) throw new ValidationAppException(new Dictionary<string, string[]> { ["id"] = new[] { "Id must be a valid GUID." } });
        var author = await db.Authors.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundAppException();
        author.FullName = request.FullName;
        author.SortName = request.SortName;
        author.Biography = request.Biography;
        db.Authors.Update(author);
        await db.SaveChangesAsync(ct);
        return this.EnvelopeOk(author.ToDto());
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out _)) throw new ValidationAppException(new Dictionary<string, string[]> { ["id"] = new[] { "Id must be a valid GUID." } });
        var author = await authors.GetByIdAsync(id, ct) ?? throw new NotFoundAppException();
        if (await authors.HasBooksAsync(id, ct))
            throw new ConflictAppException("AUTHOR_HAS_BOOKS", "This author still has books in the catalog; remove the books first.");
        await authors.DeleteAsync(id, ct);
        return this.EnvelopeNoContent();
    }
}
