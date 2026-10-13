using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;

namespace DigitalBookLibrary.Api.Services;

public static class MappingExtensions
{
    public static AuthorDto ToDto(this Author a) => new(a.Id, a.FullName, a.SortName, a.Biography);
    public static GenreDto ToDto(this Genre g) => new(g.Id, g.Name);
    public static ReviewDto ToDto(this Review r) =>
        new(r.Id, r.BookId, new ReviewUserDto(r.UserId, r.User?.DisplayName ?? "Reader"), r.Rating, r.Title, r.Body, r.IsPublished, r.CreatedAt, r.UpdatedAt);

    public static BookSummaryDto ToSummaryDto(this Book b)
    {
        var published = b.Reviews.Where(r => r.IsPublished).ToList();
        return new BookSummaryDto(
            b.Id, b.Title, b.Subtitle, b.CoverUrl, b.PublishedYear, b.Status,
            published.Count > 0 ? Math.Round(published.Average(r => (double)r.Rating), 1) : null,
            published.Count,
            b.BookAuthors.OrderBy(ba => ba.AuthorOrder).Select(ba => ba.Author.ToDto()).ToList(),
            b.BookGenres.Select(bg => bg.Genre.ToDto()).ToList());
    }

    public static BookDto ToDto(this Book b)
    {
        var s = b.ToSummaryDto();
        return new BookDto(s.Id, s.Title, s.Subtitle, b.Isbn, b.Description, s.CoverUrl, b.Language,
            b.PageCount, b.PublishedYear, b.Status, b.CopiesTotal, b.CopiesOnLoan,
            s.AverageRating, s.ReviewCount, s.Authors, s.Genres, b.CreatedAt, b.UpdatedAt);
    }

    public static ReadingListDto ToDto(this ReadingList l) =>
        new(l.Id, l.Name, l.Description, l.IsPublic, l.OwnerId, l.Items.Count, l.CreatedAt, l.UpdatedAt);

    public static ReadingListItemDto ToDto(this ReadingListItem i) =>
        new(i.Id, i.BookId, i.Book.ToSummaryDto(), i.Position, i.Note, i.Status, i.AddedAt);
}
