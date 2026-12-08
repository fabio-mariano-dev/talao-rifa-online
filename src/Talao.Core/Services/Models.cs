using Talao.Core.Domain;

namespace Talao.Core.Services;

public sealed record RaffleSummary(int Total, int Reserved, int Paid, decimal AmountPaid, decimal AmountPending)
{
    public int Available => Total - Reserved - Paid;
    public int Sold => Reserved + Paid;
    public double SoldRatio => Total == 0 ? 0 : (double)Sold / Total;
    public double PaidRatio => Total == 0 ? 0 : (double)Paid / Total;
}

public sealed record RaffleListItem(Raffle Raffle, RaffleSummary Summary);

/// <summary>Everything the public raffle page needs. <c>States[n - 1]</c> is the state of number n.</summary>
public sealed record RaffleBoard(Raffle Raffle, TicketState[] States, RaffleSummary Summary)
{
    public TicketState StateOf(int number) => States[number - 1];
}

public sealed record ReservationView(
    int Id,
    int RaffleId,
    string Code,
    string BuyerName,
    string BuyerPhone,
    ReservationStatus Status,
    decimal UnitPrice,
    IReadOnlyList<int> Numbers,
    DateTime CreatedAt,
    DateTime? PaidAt,
    DateTime? CancelledAt)
{
    public decimal Total => Numbers.Count * UnitPrice;
}

/// <summary>A reservation together with the raffle it belongs to, as shown to the participant.</summary>
public sealed record ReservationDetails(ReservationView Reservation, Raffle Raffle);

public sealed record ReserveRequest(string? BuyerName, string? BuyerPhone, IReadOnlyCollection<int> Numbers);

public sealed record ReserveResult(string? Error, ReservationView? Reservation, IReadOnlyList<int> Unavailable)
{
    public bool Succeeded => Error is null;
}

public sealed record DrawOutcome(int WinningNumber, ReservationView? Holder);
