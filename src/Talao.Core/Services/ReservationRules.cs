using Talao.Core.Common;

namespace Talao.Core.Services;

public static class ReservationRules
{
    public const int MinNameLength = 3;
    public const int MaxNameLength = Domain.Reservation.MaxNameLength;
    public const int MaxNumbersPerReservation = 100;

    public static Result<string> ValidateName(string? input)
    {
        var name = Text.Clean(input);
        if (name.Length < MinNameLength)
            return Result<string>.Fail("Informe seu nome completo.");
        if (name.Length > MaxNameLength)
            return Result<string>.Fail($"O nome pode ter no máximo {MaxNameLength} caracteres.");
        if (!name.Any(char.IsLetter))
            return Result<string>.Fail("Informe um nome válido.");
        return name;
    }

    public static Result<string> ValidatePhone(string? input) =>
        BrazilianPhone.Normalize(input) is { } phone
            ? phone
            : Result<string>.Fail("Informe um celular válido com DDD.");
}
