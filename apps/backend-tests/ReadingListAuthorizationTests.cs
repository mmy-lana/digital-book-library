using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Repositories;
using DigitalBookLibrary.Api.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DigitalBookLibrary.Tests;

/// <summary>
/// The read path deliberately answers 404, not 403, for a private list the caller
/// does not own ("no existence leak" in ReadingListService.GetByIdAsync). The
/// modify path answered 403, so a caller could OR the two status codes to learn
/// that a private list exists at a given id. Both paths now answer NotFound.
/// </summary>
public sealed class ReadingListAuthorizationTests
{
    private const string Owner = "owner-user";
    private const string Stranger = "other-user";
    private readonly string listId = Guid.NewGuid().ToString();

    [Fact]
    public async Task A_stranger_modifying_a_private_list_is_told_not_found()
    {
        var (service, repo) = Make(isPublic: false);

        var ex = await Assert.ThrowsAsync<NotFoundAppException>(
            () => service.DeleteAsync(listId, Stranger, isAdmin: false, CancellationToken.None));

        Assert.Equal(404, ex.StatusCode);
        Assert.Equal("NOT_FOUND", ex.Code);
        Assert.False(repo.Deleted);
    }

    [Fact]
    public async Task The_modify_path_answers_the_same_as_the_read_path()
    {
        var (service, _) = Make(isPublic: false);

        var read = await Assert.ThrowsAsync<NotFoundAppException>(
            () => service.GetByIdAsync(listId, Stranger, isAdmin: false, CancellationToken.None));
        var write = await Assert.ThrowsAsync<NotFoundAppException>(
            () => service.DeleteAsync(listId, Stranger, isAdmin: false, CancellationToken.None));

        Assert.Equal(read.StatusCode, write.StatusCode);
        Assert.Equal(read.Code, write.Code);
    }

    [Fact]
    public async Task An_unknown_list_still_answers_not_found()
    {
        var (service, _) = Make(isPublic: true);

        var ex = await Assert.ThrowsAsync<NotFoundAppException>(
            () => service.DeleteAsync(Guid.NewGuid().ToString(), Stranger, isAdmin: false, CancellationToken.None));

        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task The_owner_can_still_modify_the_list()
    {
        var (service, repo) = Make(isPublic: false);

        await service.DeleteAsync(listId, Owner, isAdmin: false, CancellationToken.None);

        Assert.True(repo.Deleted);
    }

    [Fact]
    public async Task An_admin_can_still_modify_someone_elses_list()
    {
        var (service, repo) = Make(isPublic: false);

        await service.DeleteAsync(listId, Stranger, isAdmin: true, CancellationToken.None);

        Assert.True(repo.Deleted);
    }

    private (ReadingListService Service, FakeReadingLists Repo) Make(bool isPublic)
    {
        var repo = new FakeReadingLists
        {
            List = new ReadingList { Id = listId, OwnerId = Owner, Name = "Weekend reads", IsPublic = isPublic },
        };
        var db = new LibraryDbContext(
            new DbContextOptionsBuilder<LibraryDbContext>().UseSqlite("Data Source=:memory:").Options);
        return (new ReadingListService(repo, db), repo);
    }

    /// <summary>Only the members the delete/read paths call are implemented.</summary>
    private sealed class FakeReadingLists : IReadingListRepository
    {
        public ReadingList? List { get; init; }
        public bool Deleted { get; private set; }

        public Task<ReadingList?> GetByIdAsync(string id, CancellationToken ct) =>
            Task.FromResult(id == List?.Id ? List : null);

        public Task DeleteAsync(ReadingList list, CancellationToken ct)
        {
            Deleted = true;
            return Task.CompletedTask;
        }

        public Task<PagedResult<ReadingList>> ListByOwnerAsync(string ownerId, PageRequest page, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task AddAsync(ReadingList list, CancellationToken ct) => throw new NotSupportedException();
        public Task UpdateAsync(ReadingList list, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> NameExistsAsync(string ownerId, string name, string? excludeListId, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<ReadingListItem?> GetItemAsync(string listId, string itemId, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<ReadingListItem>> GetItemsAsync(string listId, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task AddItemAsync(ReadingListItem item, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> ItemExistsAsync(string listId, string bookId, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task UpdateItemAsync(ReadingListItem item, CancellationToken ct) => throw new NotSupportedException();
        public Task RemoveItemAsync(ReadingListItem item, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> NextPositionAsync(string listId, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountItemsAsync(string listId, CancellationToken ct) => throw new NotSupportedException();
    }
}
