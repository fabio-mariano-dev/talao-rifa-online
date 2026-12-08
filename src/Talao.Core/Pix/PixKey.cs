using System.Net.Mail;
using Talao.Core.Common;
using Talao.Core.Domain;

namespace Talao.Core.Pix;

public static class PixKey
{
    private const int MaxKeyLength = 77;

    /// <summary>
    /// Validates a key for the given type and returns it in the canonical form used by the
    /// Pix directory (CPF/CNPJ digits only, phone as +55..., lower-case e-mail and random key).
    /// </summary>
    public static Result<string> Normalize(PixKeyType type, string? input)
    {
        var value = Text.Clean(input);
        if (value.Length == 0)
            return Result<string>.Fail("Informe a chave Pix.");

        switch (type)
        {
            case PixKeyType.Cpf:
                return TaxId.IsValidCpf(value)
                    ? Text.DigitsOnly(value)
                    : Result<string>.Fail("CPF inválido.");

            case PixKeyType.Cnpj:
                return TaxId.IsValidCnpj(value)
                    ? Text.DigitsOnly(value)
                    : Result<string>.Fail("CNPJ inválido.");

            case PixKeyType.Phone:
                var phone = BrazilianPhone.Normalize(value);
                return phone is null
                    ? Result<string>.Fail("Celular inválido. Use DDD + número.")
                    : "+55" + phone;

            case PixKeyType.Email:
                var email = value.ToLowerInvariant();
                return email.Length <= MaxKeyLength && MailAddress.TryCreate(email, out var parsed) && parsed.Address == email
                    ? email
                    : Result<string>.Fail("E-mail inválido.");

            case PixKeyType.Random:
                return Guid.TryParseExact(value, "D", out var guid)
                    ? guid.ToString("D")
                    : Result<string>.Fail("Chave aleatória inválida. Ela tem o formato 123e4567-e89b-12d3-a456-426614174000.");

            default:
                return Result<string>.Fail("Tipo de chave desconhecido.");
        }
    }

    /// <summary>Human-friendly version of a canonical key, for display.</summary>
    public static string Display(PixKeyType type, string key) => type switch
    {
        PixKeyType.Cpf when key.Length == 11 => $"{key[..3]}.{key[3..6]}.{key[6..9]}-{key[9..]}",
        PixKeyType.Cnpj when key.Length == 14 => $"{key[..2]}.{key[2..5]}.{key[5..8]}/{key[8..12]}-{key[12..]}",
        PixKeyType.Phone when key.StartsWith("+55") => BrazilianPhone.Format(key[3..]),
        _ => key,
    };

    public static string Label(PixKeyType type) => type switch
    {
        PixKeyType.Cpf => "CPF",
        PixKeyType.Cnpj => "CNPJ",
        PixKeyType.Phone => "Celular",
        PixKeyType.Email => "E-mail",
        PixKeyType.Random => "Chave aleatória",
        _ => type.ToString(),
    };
}
