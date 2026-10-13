using DigitalBookLibrary.Api.Contracts;
using Microsoft.EntityFrameworkCore;

namespace DigitalBookLibrary.Api.Data;

public sealed class LibraryDbContext(DbContextOptions<LibraryDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Author> Authors => Set<Author>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookAuthor> BookAuthors => Set<BookAuthor>();
    public DbSet<Genre> Genres => Set<Genre>();
    public DbSet<BookGenre> BookGenres => Set<BookGenre>();
    public DbSet<ReadingList> ReadingLists => Set<ReadingList>();
    public DbSet<ReadingListItem> ReadingListItems => Set<ReadingListItem>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Email).HasColumnName("email").IsRequired();
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.DisplayName).HasColumnName("display_name").IsRequired();
            e.Property(x => x.Role).HasColumnName("role").HasConversion<string>().IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<Author>(e =>
        {
            e.ToTable("authors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FullName).HasColumnName("full_name").IsRequired();
            e.Property(x => x.SortName).HasColumnName("sort_name").IsRequired();
            e.Property(x => x.Biography).HasColumnName("biography");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.FullName);
        });

        modelBuilder.Entity<Book>(e =>
        {
            e.ToTable("books");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Title).HasColumnName("title").IsRequired();
            e.Property(x => x.Subtitle).HasColumnName("subtitle");
            e.Property(x => x.Isbn).HasColumnName("isbn");
            e.HasIndex(x => x.Isbn).IsUnique();
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.CoverUrl).HasColumnName("cover_url");
            e.Property(x => x.Language).HasColumnName("language").IsRequired();
            e.Property(x => x.PageCount).HasColumnName("page_count");
            e.Property(x => x.PublishedYear).HasColumnName("published_year");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().IsRequired();
            e.Property(x => x.CopiesTotal).HasColumnName("copies_total");
            e.Property(x => x.CopiesOnLoan).HasColumnName("copies_on_loan");
            e.Property(x => x.RowVersion).HasColumnName("row_version").IsConcurrencyToken();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.Title);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.PublishedYear);
        });

        modelBuilder.Entity<BookAuthor>(e =>
        {
            e.ToTable("book_authors");
            e.HasKey(x => new { x.BookId, x.AuthorId });
            e.Property(x => x.BookId).HasColumnName("book_id");
            e.Property(x => x.AuthorId).HasColumnName("author_id");
            e.Property(x => x.AuthorOrder).HasColumnName("author_order");
            e.HasOne(x => x.Book).WithMany(b => b.BookAuthors).HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Author).WithMany(a => a.BookAuthors).HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Genre>(e =>
        {
            e.ToTable("genres");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Name).HasColumnName("name").IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<BookGenre>(e =>
        {
            e.ToTable("book_genres");
            e.HasKey(x => new { x.BookId, x.GenreId });
            e.Property(x => x.BookId).HasColumnName("book_id");
            e.Property(x => x.GenreId).HasColumnName("genre_id");
            e.HasOne(x => x.Book).WithMany(b => b.BookGenres).HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Genre).WithMany().HasForeignKey(x => x.GenreId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReadingList>(e =>
        {
            e.ToTable("reading_lists");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.OwnerId).HasColumnName("owner_id").IsRequired();
            e.HasOne(x => x.Owner).WithMany(u => u.ReadingLists).HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Name).HasColumnName("name").IsRequired();
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.IsPublic).HasColumnName("is_public");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.OwnerId);
        });

        modelBuilder.Entity<ReadingListItem>(e =>
        {
            e.ToTable("reading_list_items");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ReadingListId).HasColumnName("reading_list_id").IsRequired();
            e.HasOne(x => x.ReadingList).WithMany(l => l.Items).HasForeignKey(x => x.ReadingListId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.BookId).HasColumnName("book_id").IsRequired();
            e.HasOne(x => x.Book).WithMany().HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Position).HasColumnName("position");
            e.Property(x => x.Note).HasColumnName("note");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().IsRequired();
            e.Property(x => x.AddedAt).HasColumnName("added_at");
            e.Property(x => x.RowVersion).HasColumnName("row_version").IsConcurrencyToken();
            e.HasIndex(x => new { x.ReadingListId, x.Position }).IsUnique();
            e.HasIndex(x => new { x.ReadingListId, x.BookId }).IsUnique();
        });

        modelBuilder.Entity<Review>(e =>
        {
            e.ToTable("reviews");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.BookId).HasColumnName("book_id").IsRequired();
            e.HasOne(x => x.Book).WithMany(b => b.Reviews).HasForeignKey(x => x.BookId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.UserId).HasColumnName("user_id").IsRequired();
            e.HasOne(x => x.User).WithMany(u => u.Reviews).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Rating).HasColumnName("rating");
            e.Property(x => x.Title).HasColumnName("title");
            e.Property(x => x.Body).HasColumnName("body");
            e.Property(x => x.IsPublished).HasColumnName("is_published");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => new { x.BookId, x.UserId }).IsUnique();
        });
    }
}
