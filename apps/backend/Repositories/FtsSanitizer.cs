using DigitalBookLibrary.Api.Data;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Text.RegularExpressions;

namespace DigitalBookLibrary.Api.Repositories;

public static partial class FtsSanitizer
{
    /// <summary>Keeps the FTS5 index in sync (triggers are disabled under Microsoft.Data.Sqlite by default).</summary>
    public static void RebuildFts(LibraryDbContext db)
        => db.Database.ExecuteSqlRaw("INSERT INTO books_fts(books_fts) VALUES('rebuild');");

    [GeneratedRegex(@"[^\p{L}\p{N}\s]")]
    private static partial Regex StripChars();

    /// <summary>
    /// Strips FTS5 operators and punctuation, wraps tokens as prefix queries ("token*").
    /// Returns null for an empty/all-operator query (treated as "no FTS").
    /// </summary>
    public static string? Build(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var capped = input.Length > 100 ? input[..100] : input;
        var cleaned = StripChars().Replace(capped, " ");
        var tokens = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var sb = new StringBuilder();
        foreach (var token in tokens.Take(8))
        {
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(token).Append('*');
        }
        return sb.Length == 0 ? null : sb.ToString();
    }
}
