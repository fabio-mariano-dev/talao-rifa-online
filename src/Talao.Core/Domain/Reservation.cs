namespace Talao.Core.Domain;

public enum ReservationStatus
{
    Pending = 0,
    Paid = 1,
    Cancelled = 2,
}

public sealed class Reservation
{
    public const int CodeLength = 6;
    public const int MaxNameLength = 80;

    public int Id { get; set; }
    public int RaffleId { get; set; }

    public required string Code { get; set; }

    public required string BuyerName { get; set; }

    public required string BuyerPhone { get; set; }

    public decimal UnitPrice { get; set; }

    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? CancelledAt { get; set; }

    public Raffle? Raffle { get; set; }
    public ICollection<Ticket> Tickets { get; } = [];
}
