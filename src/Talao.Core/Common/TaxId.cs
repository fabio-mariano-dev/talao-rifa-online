namespace Talao.Core.Common;

/// <summary>Check-digit validation for CPF and CNPJ numbers.</summary>
public static class TaxId
{
    public static bool IsValidCpf(string? value)
    {
        var d = Text.DigitsOnly(value);
        if (d.Length != 11 || AllSameDigit(d))
            return false;

        return CheckDigit(d, 9, startWeight: 10) == d[9] - '0'
            && CheckDigit(d, 10, startWeight: 11) == d[10] - '0';
    }

    public static bool IsValidCnpj(string? value)
    {
        var d = Text.DigitsOnly(value);
        if (d.Length != 14 || AllSameDigit(d))
            return false;

        int[] w1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        int[] w2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        return CnpjDigit(d, w1) == d[12] - '0' && CnpjDigit(d, w2) == d[13] - '0';
    }

    private static int CheckDigit(string digits, int length, int startWeight)
    {
        var sum = 0;
        for (var i = 0; i < length; i++)
            sum += (digits[i] - '0') * (startWeight - i);
        var rest = sum * 10 % 11;
        return rest == 10 ? 0 : rest;
    }

    private static int CnpjDigit(string digits, int[] weights)
    {
        var sum = 0;
        for (var i = 0; i < weights.Length; i++)
            sum += (digits[i] - '0') * weights[i];
        var rest = sum % 11;
        return rest < 2 ? 0 : 11 - rest;
    }

    private static bool AllSameDigit(string d) => d.All(c => c == d[0]);
}
