namespace Talao.Core.Domain;

public enum RaffleStatus
{
    /// <summary>Being set up; not visible to the public.</summary>
    Draft = 0,

    /// <summary>Public and accepting reservations.</summary>
    Open = 1,

    /// <summary>Public, but no longer accepting reservations.</summary>
    Closed = 2,

    /// <summary>The winning number has been recorded.</summary>
    Drawn = 3,
}

public sealed class Raffle
{
    public const int MaxTitleLength = 80;
    public const int MaxDescriptionLength = 600;
    public const int MaxPrizeLength = 80;
    public const int MinTickets = 10;
    public const int MaxTickets = 10_000;

    public int Id { get; set; }
    public required string Slug { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public required string PrizeName { get; set; }
    public DateOnly? DrawDate { get; set; }

    public decimal TicketPrice { get; set; }
    public int TicketCount { get; set; }

    public required PixSettings Pix { get; set; }

    public RaffleStatus Status { get; set; } = RaffleStatus.Draft;
    public int? WinningNumber { get; set; }
    public DateTime? DrawnAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public bool HasImage { get; set; }

    public ICollection<Ticket> Tickets { get; } = [];
    public ICollection<Reservation> Reservations { get; } = [];

    public bool IsPublic => Status != RaffleStatus.Draft;
    public bool AcceptsReservations => Status == RaffleStatus.Open;
    public bool IsValidNumber(int number) => number >= 1 && number <= TicketCount;
}
