namespace Talao.Core.Common;

/// <summary>Validation and formatting for Brazilian phone numbers (DDD + 8 or 9 digits).</summary>
public static class BrazilianPhone
{
    /// <summary>
    /// Returns the number as digits only (e.g. "11987654321"), accepting an optional +55 prefix,
    /// or null when it is not a plausible Brazilian number.
    /// </summary>
    public static string? Normalize(string? input)
    {
        var digits = Text.DigitsOnly(input);
        if (digits.Length is 12 or 13 && digits.StartsWith("55"))
            digits = digits[2..];

        if (digits.Length is not (10 or 11))
            return null;
        if (digits[0] == '0' || digits[1] == '0')
            return null; // DDDs go from 11 to 99
        if (digits.Length == 11 && digits[2] != '9')
            return null; // mobile numbers start with 9

        return digits;
    }

    /// <summary>"11987654321" becomes "(11) 98765-4321".</summary>
    public static string Format(string digits) => digits.Length switch
    {
        11 => $"({digits[..2]}) {digits[2..7]}-{digits[7..]}",
        10 => $"({digits[..2]}) {digits[2..6]}-{digits[6..]}",
        _ => digits,
    };
}
