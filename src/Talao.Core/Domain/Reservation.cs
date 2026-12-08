namespace Talao.Core.Domain;

public enum ReservationStatus
{
    /// <summary>Numbers held, waiting for the organizer to confirm the payment.</summary>
    Pending = 0,
    Paid = 1,

    /// <summary>Numbers were released. Kept for history.</summary>
    Cancelled = 2,
}

/// <summary>A set of numbers reserved together by one participant, paid with a single Pix transfer.</summary>
public sealed class Reservation
{
    public const int CodeLength = 6;
    public const int MaxNameLength = 80;

    public int Id { get; set; }
    public int RaffleId { get; set; }

    /// <summary>Short public code shown to the participant and used as the Pix transaction id.</summary>
    public required string Code { get; set; }

    public required string BuyerName { get; set; }

    /// <summary>Brazilian phone number, digits only (DDD + number).</summary>
    public required string BuyerPhone { get; set; }

    /// <summary>Price per number at the moment of the reservation, so later price changes don't affect it.</summary>
    public decimal UnitPrice { get; set; }

    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? CancelledAt { get; set; }

    public Raffle? Raffle { get; set; }
    public ICollection<Ticket> Tickets { get; } = [];
}
