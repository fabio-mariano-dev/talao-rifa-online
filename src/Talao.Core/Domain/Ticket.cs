namespace Talao.Core.Domain;

/// <summary>
/// One row per number of a raffle. A ticket is free while <see cref="ReservationId"/> is null;
/// whether it is reserved or paid comes from its reservation.
/// </summary>
public sealed class Ticket
{
    public int RaffleId { get; set; }
    public int Number { get; set; }
    public int? ReservationId { get; set; }

    public Reservation? Reservation { get; set; }
}

public enum TicketState : byte
{
    Available = 0,
    Reserved = 1,
    Paid = 2,
}
