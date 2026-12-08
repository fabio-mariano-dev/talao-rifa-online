namespace Talao.Core.Domain;

public enum PixKeyType
{
    Cpf = 0,
    Cnpj = 1,
    Phone = 2,
    Email = 3,
    Random = 4,
}

public sealed class PixSettings
{
    public const int MaxRecipientLength = 60;
    public const int MaxCityLength = 40;

    public PixKeyType KeyType { get; set; }
    public required string Key { get; set; }
    public required string RecipientName { get; set; }
    public required string City { get; set; }
}
