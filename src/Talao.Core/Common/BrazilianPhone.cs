namespace Talao.Core.Common;

public static class BrazilianPhone
{
    public static string? Normalize(string? input)
    {
        var digits = Text.DigitsOnly(input);
        if (digits.Length is 12 or 13 && digits.StartsWith("55"))
            digits = digits[2..];

        if (digits.Length is not (10 or 11))
            return null;
        if (digits[0] == '0' || digits[1] == '0')
            return null;
        if (digits.Length == 11 && digits[2] != '9')
            return null;

        return digits;
    }

    public static string Format(string digits) => digits.Length switch
    {
        11 => $"({digits[..2]}) {digits[2..7]}-{digits[7..]}",
        10 => $"({digits[..2]}) {digits[2..6]}-{digits[6..]}",
        _ => digits,
    };
}
