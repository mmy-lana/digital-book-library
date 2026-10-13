using System.Security.Cryptography;
using System.Text;
using DigitalBookLibrary.Api.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;

namespace DigitalBookLibrary.Api.Data;

// Dev-only seeded credentials (documented per specs/01 §6):
//   admin@library.test / Admin#Library2026   (Admin)
//   reader@library.test / Reader#Library2026 (Reader)
public static class DbInitializer
{
    public static void Initialize(LibraryDbContext db, bool seedDemo = true)
    {
        db.Database.OpenConnection();
        var conn = db.Database.GetDbConnection();
        using (var pragma = conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA busy_timeout=5000; PRAGMA journal_mode=WAL;";
            pragma.ExecuteNonQuery();
        }

        var schema = ReadSchema(db);
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = schema;
            cmd.ExecuteNonQuery();
        }

        if (!seedDemo) return;
        if (db.Users.Any()) return;

        Seed(db);
    }

    private static string ReadSchema(LibraryDbContext db)
    {
        var assembly = typeof(DbInitializer).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .Single(n => n.EndsWith("Schema.sql", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static void Seed(LibraryDbContext db)
    {
        var now = DateTime.UtcNow;

        var admin = new User
        {
            Email = "admin@library.test", DisplayName = "Avery Admin", Role = UserRole.Admin,
            PasswordHash = HashPassword("Admin#Library2026"), CreatedAt = now, UpdatedAt = now
        };
        var reader = new User
        {
            Email = "reader@library.test", DisplayName = "Riley Reader", Role = UserRole.Reader,
            PasswordHash = HashPassword("Reader#Library2026"), CreatedAt = now, UpdatedAt = now
        };
        db.Users.AddRange(admin, reader);

        var genreNames = new[] { "Fiction", "Non-fiction", "Fantasy", "Sci-Fi", "Mystery", "Poetry", "History", "Biography" };
        var genres = genreNames.ToDictionary(n => n, n => new Genre { Name = n });
        db.Genres.AddRange(genres.Values);

        var authors = new Dictionary<string, Author>
        {
            ["morrison"] = new() { FullName = "Toni Morrison", SortName = "Morrison, Toni", Biography = "American novelist celebrated for epic themes and vivid dialogue." },
            ["eco"] = new() { FullName = "Umberto Eco", SortName = "Eco, Umberto", Biography = "Italian medievalist, philosopher, and novelist." },
            ["leguin"] = new() { FullName = "Ursula K. Le Guin", SortName = "Le Guin, Ursula K.", Biography = "Author of imaginative fiction across worlds and cultures." },
            ["borges"] = new() { FullName = "Jorge Luis Borges", SortName = "Borges, Jorge Luis", Biography = "Argentine short-story writer of labyrinths and libraries." },
            ["atwood"] = new() { FullName = "Margaret Atwood", SortName = "Atwood, Margaret", Biography = "Canadian poet and novelist of speculative futures." },
            ["calvino"] = new() { FullName = "Italo Calvino", SortName = "Calvino, Italo", Biography = "Italian fabulist of invisible cities and cosmicomics." },
            ["butler"] = new() { FullName = "Octavia E. Butler", SortName = "Butler, Octavia E.", Biography = "Pioneer of Afrofuturist science fiction." },
            ["lecarre"] = new() { FullName = "John le Carré", SortName = "le Carré, John", Biography = "Master of the espionage novel." },
            ["carr"] = new() { FullName = "Caleb Carr", SortName = "Carr, Caleb", Biography = "Historian and novelist of old New York." },
            ["mcewan"] = new() { FullName = "Ian McEwan", SortName = "McEwan, Ian", Biography = "British novelist of moral intricacy." },
        };
        db.Authors.AddRange(authors.Values);

        // title, authorKey, genres, year, pages, isbn, status, total, onLoan, subtitle, description
        var books = new List<(string T, string A, string[] G, int Y, int P, string I, BookStatus S, int CT, int OL, string? Sub, string D)>
        {
            ("Beloved", "morrison", new[]{"Fiction","History"}, 1987, 324, "9781400033416", BookStatus.Available, 3, 0, null, "A former enslaved woman is haunted by the ghost of the daughter she lost, in a masterpiece of American memory."),
            ("Song of Solomon", "morrison", new[]{"Fiction"}, 1977, 337, "9780452260114", BookStatus.OnLoan, 2, 1, null, "Milkman Dead's search for a lost gold becomes a search for his own family's flight into legend."),
            ("Sula", "morrison", new[]{"Fiction"}, 1973, 192, "9780452284630", BookStatus.Available, 2, 0, null, "Two girls in an Ohio bottom-land choose lives that will define, and defy, their community."),
            ("The Name of the Rose", "eco", new[]{"Mystery","History"}, 1980, 512, "9780156001311", BookStatus.OnLoan, 2, 2, "Il nome della rosa", "A Franciscan friar investigates a chain of deaths in a richly stocked Benedictine abbey, 1327."),
            ("Foucault's Pendulum", "eco", new[]{"Fiction","Mystery"}, 1988, 641, "9780156030472", BookStatus.InCataloguing, 1, 0, null, "Three editors toy with a machine built of every conspiracy ever invented, and the conspirators come calling."),
            ("The Left Hand of Darkness", "leguin", new[]{"Sci-Fi"}, 1969, 304, "9780441478125", BookStatus.Available, 4, 1, null, "An envoy to the planet Gethen must bridge an ambiguity of gender and a winter crossing of a nation."),
            ("The Dispossessed", "leguin", new[]{"Sci-Fi","Fiction"}, 1974, 387, "9780061054884", BookStatus.Available, 3, 0, "An Ambiguous Utopia", "A physicist walks between a scarce anarchist moon and a plentiful capitalist world, finding neither whole."),
            ("A Wizard of Earthsea", "leguin", new[]{"Fantasy"}, 1968, 183, "9780547773742", BookStatus.OnLoan, 2, 1, null, "The young mage Ged looses a shadow upon the world and must sail the archipelago to name it."),
            ("Ficciones", "borges", new[]{"Fiction"}, 1944, 174, "9780802130303", BookStatus.Available, 3, 0, null, "Labyrinths, mirrors, and infinite libraries in the stories that reshaped world literature."),
            ("The Aleph and Other Stories", "borges", new[]{"Fiction"}, 1949, 210, "9780142437889", BookStatus.Available, 2, 0, null, "A point containing all points; a lottery ruling life; Borges at his most vertiginous."),
            ("The Handmaid's Tale", "atwood", new[]{"Fiction","Sci-Fi"}, 1985, 311, "9780385490818", BookStatus.OnLoan, 3, 2, null, "Offred records a theocracy that has claimed her body, her name, and her daughter."),
            ("Alias Grace", "atwood", new[]{"Fiction","Mystery","History"}, 1996, 546, "9780385490443", BookStatus.Available, 2, 0, null, "A murderess and the doctor who believes her, narrated by a quilt of evidence and invention."),
            ("The Blind Assassin", "atwood", new[]{"Fiction"}, 2000, 521, "9780385720953", BookStatus.InCataloguing, 1, 0, null, "A novel within a novel within a family's careful lies."),
            ("Invisible Cities", "calvino", new[]{"Fiction"}, 1972, 165, "9780156453806", BookStatus.Available, 4, 0, "Le città invisibili", "Marco Polo describes fifty-five impossible cities to Kublai Khan; all of them are Venice."),
            ("If on a winter's night a traveler", "calvino", new[]{"Fiction"}, 1979, 260, "9780156439619", BookStatus.Available, 3, 1, "Se una notte d'inverno un viaggiatore", "You begin a novel that is interrupted; you hunt the rest across false starts and coups."),
            ("Cosmicomics", "calvino", new[]{"Sci-Fi","Fiction"}, 1965, 153, "9780156226006", BookStatus.Available, 2, 0, null, "Qfwfq remembers when the universe was young and everything was much closer together."),
            ("Kindred", "butler", new[]{"Fiction","Sci-Fi","History"}, 1979, 287, "9780807083697", BookStatus.OnLoan, 3, 2, null, "Dana is pulled between 1976 Los Angeles and a Maryland plantation that owns her ancestors."),
            ("Parable of the Sower", "butler", new[]{"Sci-Fi"}, 1993, 345, "9781538732182", BookStatus.Available, 3, 1, null, "Lauren Olamina walks north through a crumbling America, carrying a new faith in her pocket."),
            ("Wild Seed", "butler", new[]{"Fantasy","Sci-Fi"}, 1980, 290, "9781538721445", BookStatus.Available, 2, 0, null, "An immortal shapeshifter and a body-hopping breeder bargain across two centuries of American history."),
            ("The Spy Who Came in from the Cold", "lecarre", new[]{"Mystery","Fiction"}, 1963, 240, "9780743442535", BookStatus.OnLoan, 2, 1, null, "A burnt-out agent takes one last operation that turns him into the expendable part of the wall."),
            ("Tinker Tailor Soldier Spy", "lecarre", new[]{"Mystery"}, 1974, 427, "9780345312866", BookStatus.Available, 3, 0, null, "Smiley hunts a mole at the top of the Circus, one chair at a time."),
            ("The Constant Gardener", "lecarre", new[]{"Mystery","Fiction"}, 2001, 496, "9780743275362", BookStatus.Retired, 1, 0, null, "A diplomat investigates his wife's murder and finds his own government's fingerprints."),
            ("The Alienist", "carr", new[]{"Mystery","History"}, 1994, 498, "9780812977644", BookStatus.Available, 3, 0, null, "1896 New York: an alienist and a newspaper illustrator hunt a killer the city denies exists."),
            ("Atonement", "mcewan", new[]{"Fiction"}, 2001, 371, "9780307455421", BookStatus.Available, 3, 1, null, "A child's false accusation and a novelist's lifelong attempt to repair it in fiction."),
            ("On Chesil Beach", "mcewan", new[]{"Fiction"}, 2007, 221, "9780307386155", BookStatus.Available, 2, 0, null, "A wedding night in 1962 that lasts only hours and rearranges two lives entirely."),
            ("North of Boston", "atwood", new[]{"Poetry"}, 1963, 180, null, BookStatus.Available, 2, 0, null, "A gathering of spare northern verses on weather, work, and memory."),
        };

        var rnd = new Random(42);
        var isbnSeed = 9780000000000;
        var bookIndex = 0;
        foreach (var (title, authorKey, genreNamesForBook, year, pages, isbn, status, total, onLoan, subtitle, description) in books)
        {
            var finalIsbn = isbn ?? $"978{isbnSeed + bookIndex * 7:D10}";
            var book = new Book
            {
                Title = title, Subtitle = subtitle, Isbn = finalIsbn, Description = description,
                CoverUrl = null, Language = "en", PageCount = pages, PublishedYear = year,
                Status = status, CopiesTotal = total, CopiesOnLoan = onLoan,
                RowVersion = RandomNumberGenerator.GetBytes(8),
                CreatedAt = now, UpdatedAt = now
            };
            book.BookAuthors.Add(new BookAuthor { BookId = book.Id, AuthorId = authors[authorKey].Id, AuthorOrder = 0 });
            foreach (var g in genreNamesForBook)
            {
                var genre = genres[g];
                book.BookGenres.Add(new BookGenre { BookId = book.Id, GenreId = genre.Id });
            }
            db.Books.Add(book);
            bookIndex++;
        }

        db.SaveChanges();

        // Reviews: 1-2 published reviews spanning 10+ books, ratings 2-5
        var reviewPlan = new (int BookIdx, int Rating, string? Title, string? Body)[]
        {
            (0, 5, "A haunting masterpiece", "Morrison writes memory like weather — it settles into you and does not leave."),
            (0, 4, "Devastating and beautiful", "Requires patience, and pays it back tenfold."),
            (3, 5, "A labyrinth of a mystery", "The abbey library is a character in itself. Brilliant."),
            (5, 4, "Winter of the soul", "Quiet, rigorous, and deeply humane speculative fiction."),
            (6, 5, "The best of Le Guin", "An ambivalent utopia that still teaches."),
            (10, 4, "Chilling and prescient", "Reads even heavier today than it must have in 1985."),
            (13, 5, "A jewel box of a book", "Fifty-five cities, fifty-five moods. Read one city per night."),
            (16, 5, "Time travel with teeth", "Butler turns the genre inside out; the dread is earned."),
            (19, 4, "Bleak, brilliant tradecraft", "The last page still stings."),
            (20, 3, "Slow burn espionage", "Patient plotting rewards the attentive reader."),
            (23, 4, "Guilt rendered in prose", "The structure is the argument."),
            (22, 2, "Grim but gripping", "Very dark; excellent period detail carries it."),
        };
        var reviewPos = 0;
        foreach (var (idx, rating, rTitle, rBody) in reviewPlan)
        {
            var book = db.Books.OrderBy(b => b.CreatedAt).ThenBy(b => b.Title).ToList()[idx];
            var user = reviewPos % 2 == 0 ? reader : admin;
            reviewPos++;
            if (db.Reviews.Any(r => r.BookId == book.Id && r.UserId == user.Id)) continue;
            db.Reviews.Add(new Review
            {
                BookId = book.Id, UserId = user.Id, Rating = rating, Title = rTitle, Body = rBody,
                IsPublished = true, CreatedAt = now, UpdatedAt = now
            });
        }
        db.SaveChanges();

        // Demo Shelf for the Reader user with 3 items
        var allBooks = db.Books.OrderBy(b => b.CreatedAt).ThenBy(b => b.Title).ToList();
        var shelf = new ReadingList
        {
            OwnerId = reader.Id, Name = "Demo Shelf", Description = "A starter shelf for the seeded reader account.",
            IsPublic = true, CreatedAt = now, UpdatedAt = now
        };
        db.ReadingLists.Add(shelf);
        db.SaveChanges();
        var shelfBooks = new[] { allBooks[6], allBooks[13], allBooks[16] };
        var pos = 1;
        foreach (var b in shelfBooks)
        {
            db.ReadingListItems.Add(new ReadingListItem
            {
                ReadingListId = shelf.Id, BookId = b.Id, Position = pos++,
                Status = ReadingItemStatus.WantToRead, AddedAt = now, RowVersion = RandomNumberGenerator.GetBytes(8)
            });
        }
        db.SaveChanges();
        RebuildFts(db);
    }

    public static void RebuildFts(LibraryDbContext db)
    {
        db.Database.ExecuteSqlRaw("INSERT INTO books_fts(books_fts) VALUES('rebuild');");
    }

    public static string HashPassword(string password)
    {
        const int iterations = 100_000;
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, 32);
        return $"PBKDF2${iterations}${Convert.ToHexString(salt).ToLowerInvariant()}${Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    public static bool VerifyPassword(string password, string stored)
    {
        var parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "PBKDF2") return false;
        var iterations = int.Parse(parts[1]);
        var salt = Convert.FromHexString(parts[2]);
        var expected = Convert.FromHexString(parts[3]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
