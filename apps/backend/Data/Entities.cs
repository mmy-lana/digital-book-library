namespace DigitalBookLibrary.Api.Data;

public sealed class User
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Email { get; set; } = default!;
    public string DisplayName { get; set; } = default!;
    public Contracts.UserRole Role { get; set; } = Contracts.UserRole.Reader;
    public string PasswordHash { get; set; } = default!;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public ICollection<ReadingList> ReadingLists { get; set; } = new List<ReadingList>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}

public sealed class Author
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string FullName { get; set; } = default!;
    public string SortName { get; set; } = default!;
    public string? Biography { get; set; }
    public DateTime CreatedAt { get; set; }
    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
}

public sealed class Book
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = default!;
    public string? Subtitle { get; set; }
    public string? Isbn { get; set; }
    public string? Description { get; set; }
    public string? CoverUrl { get; set; }
    public string Language { get; set; } = "en";
    public int? PageCount { get; set; }
    public int? PublishedYear { get; set; }
    public Contracts.BookStatus Status { get; set; } = Contracts.BookStatus.Available;
    public int CopiesTotal { get; set; } = 1;
    public int CopiesOnLoan { get; set; }
    public byte[] RowVersion { get; set; } = default!;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
    public ICollection<BookGenre> BookGenres { get; set; } = new List<BookGenre>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}

public sealed class BookAuthor
{
    public string BookId { get; set; } = default!;
    public Book Book { get; set; } = default!;
    public string AuthorId { get; set; } = default!;
    public Author Author { get; set; } = default!;
    public int AuthorOrder { get; set; }
}

public sealed class BookGenre
{
    public string BookId { get; set; } = default!;
    public Book Book { get; set; } = default!;
    public string GenreId { get; set; } = default!;
    public Genre Genre { get; set; } = default!;
}

public sealed class Genre
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = default!;
}

public sealed class ReadingList
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string OwnerId { get; set; } = default!;
    public User Owner { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public bool IsPublic { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public ICollection<ReadingListItem> Items { get; set; } = new List<ReadingListItem>();
}

public sealed class ReadingListItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ReadingListId { get; set; } = default!;
    public ReadingList ReadingList { get; set; } = default!;
    public string BookId { get; set; } = default!;
    public Book Book { get; set; } = default!;
    public int Position { get; set; }
    public string? Note { get; set; }
    public Contracts.ReadingItemStatus Status { get; set; } = Contracts.ReadingItemStatus.WantToRead;
    public DateTime AddedAt { get; set; }
    public byte[] RowVersion { get; set; } = default!;
}

public sealed class Review
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string BookId { get; set; } = default!;
    public Book Book { get; set; } = default!;
    public string UserId { get; set; } = default!;
    public User User { get; set; } = default!;
    public int Rating { get; set; }
    public string? Title { get; set; }
    public string? Body { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
