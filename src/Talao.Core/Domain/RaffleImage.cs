namespace Talao.Core.Domain;

public sealed class RaffleImage
{
    public const int MaxBytes = 2 * 1024 * 1024;

    public int RaffleId { get; set; }
    public required byte[] Content { get; set; }
    public required string ContentType { get; set; }
    public DateTime UpdatedAt { get; set; }
}
