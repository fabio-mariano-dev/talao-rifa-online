using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Talao.Core.Common;

public static partial class Text
{
    public static string Clean(string? value) => Whitespace().Replace(value ?? "", " ").Trim();

    public static string DigitsOnly(string? value) =>
        string.IsNullOrEmpty(value) ? "" : new string(value.Where(char.IsAsciiDigit).ToArray());

    public static string RemoveDiacritics(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public static string Slugify(string value, int maxLength = 60)
    {
        var ascii = RemoveDiacritics(Clean(value)).ToLowerInvariant();
        var slug = NonSlugChars().Replace(ascii, "-").Trim('-');
        if (slug.Length > maxLength)
            slug = slug[..maxLength].TrimEnd('-');
        return slug.Length == 0 ? "rifa" : slug;
    }

    public static string FirstName(string name)
    {
        var clean = Clean(name);
        var space = clean.IndexOf(' ');
        return space < 0 ? clean : clean[..space];
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugChars();
}
