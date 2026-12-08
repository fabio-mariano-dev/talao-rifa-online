namespace Talao.Core.Domain;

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
