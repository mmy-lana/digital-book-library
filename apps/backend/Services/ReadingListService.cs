using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DigitalBookLibrary.Api.Services;

public interface IReadingListService
{
    Task<PagedResult<ReadingListDto>> ListForOwnerAsync(string requesterId, bool isAdmin, string? ownerId, PageRequest page, CancellationToken ct);
    Task<(ReadingListDto List, IReadOnlyList<ReadingListItemDto> Items)> GetByIdAsync(string id, string? requesterId, bool isAdmin, CancellationToken ct);
    Task<ReadingListDto> CreateAsync(string ownerId, CreateReadingListRequest request, CancellationToken ct);
    Task<ReadingListDto> UpdateAsync(string id, string requesterId, bool isAdmin, UpdateReadingListRequest request, CancellationToken ct);
    Task DeleteAsync(string id, string requesterId, bool isAdmin, CancellationToken ct);
    Task<ReadingListItemDto> AddItemAsync(string id, string requesterId, bool isAdmin, AddListItemRequest request, CancellationToken ct);
    Task<ReadingListItemDto> UpdateItemAsync(string id, string itemId, string requesterId, bool isAdmin, UpdateListItemRequest request, CancellationToken ct);
    Task RemoveItemAsync(string id, string itemId, string requesterId, bool isAdmin, CancellationToken ct);
    Task<IReadOnlyList<ReadingListItemDto>> ReorderAsync(string id, string requesterId, bool isAdmin, ReorderItemsRequest request, CancellationToken ct);
}

public sealed class ReadingListService(IReadingListRepository lists, LibraryDbContext db) : IReadingListService
{
    public async Task<PagedResult<ReadingListDto>> ListForOwnerAsync(string requesterId, bool isAdmin, string? ownerId, PageRequest page, CancellationToken ct)
    {
        var target = isAdmin && !string.IsNullOrWhiteSpace(ownerId) ? ownerId : requesterId;
        var result = await lists.ListByOwnerAsync(target, page, ct);
        return new PagedResult<ReadingListDto>
        {
            Items = result.Items.Select(l => l.ToDto()).ToList(),
            Page = result.Page, PageSize = result.PageSize, TotalCount = result.TotalCount, TotalPages = result.TotalPages
        };
    }

    public async Task<(ReadingListDto, IReadOnlyList<ReadingListItemDto>)> GetByIdAsync(string id, string? requesterId, bool isAdmin, CancellationToken ct)
    {
        ValidateGuid(id);
        var list = await lists.GetByIdAsync(id, ct) ?? throw new NotFoundAppException();
        if (!list.IsPublic && list.OwnerId != requesterId && !isAdmin)
            throw new NotFoundAppException(); // no existence leak
        var itemDtos = await LoadItemDtos(list);
        return (list.ToDto(), itemDtos);
    }

    public async Task<ReadingListDto> CreateAsync(string ownerId, CreateReadingListRequest request, CancellationToken ct)
    {
        if (await lists.NameExistsAsync(ownerId, request.Name, null, ct))
            throw new ConflictAppException("LIST_NAME_EXISTS", "You already have a list with this name.");
        var list = new ReadingList
        {
            OwnerId = ownerId, Name = request.Name.Trim(), Description = request.Description,
            IsPublic = request.IsPublic, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        await lists.AddAsync(list, ct);
        return list.ToDto();
    }

    public async Task<ReadingListDto> UpdateAsync(string id, string requesterId, bool isAdmin, UpdateReadingListRequest request, CancellationToken ct)
    {
        ValidateGuid(id);
        var list = await RequireOwnedAsync(id, requesterId, isAdmin, ct);
        if (await lists.NameExistsAsync(list.OwnerId, request.Name, id, ct))
            throw new ConflictAppException("LIST_NAME_EXISTS", "You already have a list with this name.");
        list.Name = request.Name.Trim();
        list.Description = request.Description;
        list.IsPublic = request.IsPublic;
        await lists.UpdateAsync(list, ct);
        return list.ToDto();
    }

    public async Task DeleteAsync(string id, string requesterId, bool isAdmin, CancellationToken ct)
    {
        ValidateGuid(id);
        var list = await RequireOwnedAsync(id, requesterId, isAdmin, ct);
        await lists.DeleteAsync(list, ct);
    }

    public async Task<ReadingListItemDto> AddItemAsync(string id, string requesterId, bool isAdmin, AddListItemRequest request, CancellationToken ct)
    {
        ValidateGuid(id);
        var list = await RequireOwnedAsync(id, requesterId, isAdmin, ct);
        if (!Guid.TryParse(request.BookId, out _))
            throw new ValidationAppException(new Dictionary<string, string[]> { ["bookId"] = new[] { "BookId must be a valid GUID." } });

        var book = await db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BookId, ct)
            ?? throw new NotFoundAppException("Book not found.");
        if (book.Status == BookStatus.Retired)
            throw new ConflictAppException("BOOK_RETIRED", "This book has been withdrawn and cannot be added to lists.");
        if (await lists.ItemExistsAsync(id, request.BookId, ct))
            throw new ConflictAppException("BOOK_ALREADY_IN_LIST", "This book is already in the list.");

        var position = request.Position ?? await lists.NextPositionAsync(id, ct);
        var item = new ReadingListItem
        {
            ReadingListId = id, BookId = request.BookId, Position = position,
            Note = request.Note, Status = request.Status, AddedAt = DateTime.UtcNow,
            RowVersion = Guid.NewGuid().ToByteArray()
        };
        await lists.AddItemAsync(item, ct);
        if (request.Position is not null) await RenumberAsync(id, ct);
        list.UpdatedAt = DateTime.UtcNow;
        await lists.UpdateAsync(list, ct);

        var fresh = await lists.GetItemAsync(id, item.Id, ct);
        return (fresh ?? item).ToDto();
    }

    public async Task<ReadingListItemDto> UpdateItemAsync(string id, string itemId, string requesterId, bool isAdmin, UpdateListItemRequest request, CancellationToken ct)
    {
        ValidateGuid(id);
        var list = await RequireOwnedAsync(id, requesterId, isAdmin, ct);
        var item = await lists.GetItemAsync(id, itemId, ct) ?? throw new NotFoundAppException();
        if (request.Status is not null) item.Status = request.Status.Value;
        if (request.Note is not null) item.Note = request.Note;
        await lists.UpdateItemAsync(item, ct);
        if (request.Position is not null && request.Position != item.Position)
        {
            item.Position = request.Position.Value;
            await lists.UpdateItemAsync(item, ct);
            await RenumberAsync(id, ct);
        }
        list.UpdatedAt = DateTime.UtcNow;
        await lists.UpdateAsync(list, ct);
        var fresh = await lists.GetItemAsync(id, itemId, ct);
        return (fresh ?? item).ToDto();
    }

    public async Task RemoveItemAsync(string id, string itemId, string requesterId, bool isAdmin, CancellationToken ct)
    {
        ValidateGuid(id);
        var list = await RequireOwnedAsync(id, requesterId, isAdmin, ct);
        var item = await lists.GetItemAsync(id, itemId, ct) ?? throw new NotFoundAppException();
        await lists.RemoveItemAsync(item, ct);
        await RenumberAsync(id, ct);
        list.UpdatedAt = DateTime.UtcNow;
        await lists.UpdateAsync(list, ct);
    }

    public async Task<IReadOnlyList<ReadingListItemDto>> ReorderAsync(string id, string requesterId, bool isAdmin, ReorderItemsRequest request, CancellationToken ct)
    {
        ValidateGuid(id);
        await RequireOwnedAsync(id, requesterId, isAdmin, ct);
        var items = (await lists.GetItemsAsync(id, ct)).ToList();
        if (request.ItemIds.Count != items.Count || request.ItemIds.Any(iid => items.All(i => i.Id != iid)))
            throw new ValidationAppException(new Dictionary<string, string[]>
                { ["itemIds"] = new[] { "Reorder array must contain every item id exactly once." } });

        var order = 1;
        foreach (var iid in request.ItemIds)
        {
            var item = items.First(i => i.Id == iid);
            item.Position = order++;
            await lists.UpdateItemAsync(item, ct);
        }
        var fresh = await lists.GetItemsAsync(id, ct);
        return await LoadItemDtos(new ReadingList { Id = id, Items = fresh.ToList() });
    }

    private static void ValidateGuid(string id)
    {
        if (!Guid.TryParse(id, out _))
            throw new ValidationAppException(new Dictionary<string, string[]> { ["id"] = new[] { "Id must be a valid GUID." } });
    }

    private async Task<ReadingList> RequireOwnedAsync(string id, string requesterId, bool isAdmin, CancellationToken ct)
    {
        var list = await lists.GetByIdAsync(id, ct) ?? throw new NotFoundAppException();
        // 404, not 403, for a list the requester does not own — the same answer
        // GetByIdAsync gives for a private list (see the "no existence leak"
        // note there). A 403 here would let a caller OR the two status codes to
        // learn that a private list exists at a given id.
        if (list.OwnerId != requesterId && !isAdmin) throw new NotFoundAppException();
        return list;
    }

    private async Task RenumberAsync(string listId, CancellationToken ct)
    {
        var items = (await lists.GetItemsAsync(listId, ct)).OrderBy(i => i.Position).ToList();
        var position = 1;
        foreach (var item in items)
        {
            if (item.Position != position)
            {
                item.Position = position;
                await lists.UpdateItemAsync(item, ct);
            }
            position++;
        }
    }

    private async Task<IReadOnlyList<ReadingListItemDto>> LoadItemDtos(ReadingList list)
    {
        var bookIds = list.Items.Select(i => i.BookId).ToList();
        var books = await db.Books.AsNoTracking()
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Include(b => b.BookGenres).ThenInclude(bg => bg.Genre)
            .Include(b => b.Reviews.Where(r => r.IsPublished))
            .Where(b => bookIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id);
        return list.Items.OrderBy(i => i.Position)
            .Where(i => books.ContainsKey(i.BookId))
            .Select(i => { i.Book = books[i.BookId]; return i.ToDto(); })
            .ToList();
    }
}
