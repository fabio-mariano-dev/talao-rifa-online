using System.Linq.Expressions;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Talao.Core.Common;
using Talao.Core.Data;
using Talao.Core.Domain;

namespace Talao.Core.Services;

/// <summary>Reserving numbers (participant side) and handling payments (organizer side).</summary>
public sealed class ReservationService(
    IDbContextFactory<TalaoDbContext> dbFactory,
    RaffleEvents events,
    TimeProvider clock,
    ILogger<ReservationService> logger)
{
    // No 0/O or 1/I/L, so codes can be read over the phone without confusion.
    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    internal static readonly Expression<Func<Reservation, ReservationView>> ToView = r => new ReservationView(
        r.Id,
        r.RaffleId,
        r.Code,
        r.BuyerName,
        r.BuyerPhone,
        r.Status,
        r.UnitPrice,
        r.Tickets.OrderBy(t => t.Number).Select(t => t.Number).ToList(),
        r.CreatedAt,
        r.PaidAt,
        r.CancelledAt);

    /// <summary>
    /// Reserves the numbers for a participant, all or nothing. Numbers are claimed with a single
    /// conditional UPDATE inside a write transaction, so two people can never end up with the same number:
    /// if any of them was taken in the meantime, nothing is reserved and the taken ones are reported.
    /// </summary>
    public async Task<ReserveResult> ReserveAsync(int raffleId, ReserveRequest request, CancellationToken ct = default)
    {
        var name = ReservationRules.ValidateName(request.BuyerName);
        if (!name.Succeeded)
            return Failure(name.Error!);

        var phone = ReservationRules.ValidatePhone(request.BuyerPhone);
        if (!phone.Succeeded)
            return Failure(phone.Error!);

        var numbers = request.Numbers.Distinct().Order().ToList();
        if (numbers.Count == 0)
            return Failure("Escolha pelo menos um número.");
        if (numbers.Count > ReservationRules.MaxNumbersPerReservation)
            return Failure($"Você pode reservar até {ReservationRules.MaxNumbersPerReservation} números por vez.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var raffle = await db.Raffles.AsNoTracking()
            .Where(r => r.Id == raffleId)
            .Select(r => new { r.Status, r.TicketCount, r.TicketPrice })
            .FirstOrDefaultAsync(ct);
        if (raffle is null)
            return Failure("Rifa não encontrada.");
        if (raffle.Status != RaffleStatus.Open)
            return Failure("Esta rifa não está recebendo reservas.");
        if (numbers.Any(n => n < 1 || n > raffle.TicketCount))
            return Failure($"Escolha números entre 1 e {raffle.TicketCount}.");

        var reservation = new Reservation
        {
            RaffleId = raffleId,
            Code = await NewCodeAsync(db, ct),
            BuyerName = name.Value!,
            BuyerPhone = phone.Value!,
            UnitPrice = raffle.TicketPrice,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync(ct);

        var claimed = await db.Tickets
            .Where(t => t.RaffleId == raffleId && numbers.Contains(t.Number) && t.ReservationId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReservationId, reservation.Id), ct);

        if (claimed != numbers.Count)
        {
            await tx.RollbackAsync(ct);
            var unavailable = await db.Tickets.AsNoTracking()
                .Where(t => t.RaffleId == raffleId && numbers.Contains(t.Number) && t.ReservationId != null)
                .Select(t => t.Number)
                .OrderBy(n => n)
                .ToListAsync(ct);
            var message = unavailable.Count == 1
                ? "Um dos números escolhidos acabou de ser reservado por outra pessoa."
                : "Alguns dos números escolhidos acabaram de ser reservados por outra pessoa.";
            return new ReserveResult(message, null, unavailable);
        }

        await tx.CommitAsync(ct);
        logger.LogInformation("Reserva {Code} criada na rifa {RaffleId} com {Count} números", reservation.Code, raffleId, numbers.Count);
        events.Publish(raffleId);

        var view = new ReservationView(reservation.Id, raffleId, reservation.Code, reservation.BuyerName, reservation.BuyerPhone,
            reservation.Status, reservation.UnitPrice, numbers, reservation.CreatedAt, null, null);
        return new ReserveResult(null, view, []);
    }

    public Task<Result> ConfirmPaymentAsync(int reservationId, CancellationToken ct = default) =>
        TransitionAsync(reservationId, ReservationStatus.Pending, ct, (r, now) =>
        {
            r.Status = ReservationStatus.Paid;
            r.PaidAt = now;
        });

    public Task<Result> UndoPaymentAsync(int reservationId, CancellationToken ct = default) =>
        TransitionAsync(reservationId, ReservationStatus.Paid, ct, (r, _) =>
        {
            r.Status = ReservationStatus.Pending;
            r.PaidAt = null;
        });

    /// <summary>Cancels a pending reservation and frees its numbers. Paid reservations must have the payment undone first.</summary>
    public async Task<Result> CancelAsync(int reservationId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var reservation = await db.Reservations.Include(r => r.Raffle).FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        var check = CheckEditable(reservation, ReservationStatus.Pending);
        if (!check.Succeeded)
            return check;

        await db.Tickets.Where(t => t.ReservationId == reservationId).ExecuteUpdateAsync(s => s.SetProperty(t => t.ReservationId, (int?)null), ct);
        reservation!.Status = ReservationStatus.Cancelled;
        reservation.CancelledAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        events.Publish(reservation.RaffleId);
        return Result.Ok();
    }

    /// <summary>Frees a single number of a pending reservation. Releasing the last one cancels the reservation.</summary>
    public async Task<Result> ReleaseNumberAsync(int reservationId, int number, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var reservation = await db.Reservations.Include(r => r.Raffle).FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        var check = CheckEditable(reservation, ReservationStatus.Pending);
        if (!check.Succeeded)
            return check;

        var released = await db.Tickets
            .Where(t => t.ReservationId == reservationId && t.Number == number)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReservationId, (int?)null), ct);
        if (released == 0)
            return Result.Fail("Este número não pertence à reserva.");

        if (!await db.Tickets.AnyAsync(t => t.ReservationId == reservationId, ct))
        {
            reservation!.Status = ReservationStatus.Cancelled;
            reservation.CancelledAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);

        events.Publish(reservation!.RaffleId);
        return Result.Ok();
    }

    public async Task<Result> UpdateBuyerAsync(int reservationId, string? buyerName, string? buyerPhone, CancellationToken ct = default)
    {
        var name = ReservationRules.ValidateName(buyerName);
        if (!name.Succeeded)
            return name;
        var phone = ReservationRules.ValidatePhone(buyerPhone);
        if (!phone.Succeeded)
            return phone;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var reservation = await db.Reservations.FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is null)
            return Result.Fail("Reserva não encontrada.");

        reservation.BuyerName = name.Value!;
        reservation.BuyerPhone = phone.Value!;
        await db.SaveChangesAsync(ct);

        events.Publish(reservation.RaffleId);
        return Result.Ok();
    }

    // ---------- Queries ----------

    public async Task<List<ReservationView>> ListAsync(int raffleId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = await db.Reservations.AsNoTracking()
            .Where(r => r.RaffleId == raffleId)
            .Select(ToView)
            .ToListAsync(ct);
        return list.OrderByDescending(r => r.CreatedAt).ToList();
    }

    public async Task<ReservationDetails?> FindByCodeAsync(string? code, CancellationToken ct = default)
    {
        var normalized = Text.Clean(code).ToUpperInvariant();
        if (normalized.Length != Reservation.CodeLength)
            return null;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var view = await db.Reservations.AsNoTracking()
            .Where(r => r.Code == normalized && r.Raffle!.Status != RaffleStatus.Draft)
            .Select(ToView)
            .FirstOrDefaultAsync(ct);
        if (view is null)
            return null;

        var raffle = await db.Raffles.AsNoTracking().FirstAsync(r => r.Id == view.RaffleId, ct);
        return new ReservationDetails(view, raffle);
    }

    /// <summary>The active reservation holding a number, if any.</summary>
    public async Task<ReservationView?> FindHolderAsync(int raffleId, int number, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Reservations.AsNoTracking()
            .Where(r => r.RaffleId == raffleId && r.Tickets.Any(t => t.Number == number))
            .Select(ToView)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>Reservations made with a phone number, newest first, for the "my numbers" page.</summary>
    public async Task<List<ReservationDetails>> FindByPhoneAsync(string? phone, CancellationToken ct = default)
    {
        var normalized = BrazilianPhone.Normalize(phone);
        if (normalized is null)
            return [];

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var views = await db.Reservations.AsNoTracking()
            .Where(r => r.BuyerPhone == normalized && r.Status != ReservationStatus.Cancelled && r.Raffle!.Status != RaffleStatus.Draft)
            .Select(ToView)
            .ToListAsync(ct);

        var raffleIds = views.Select(v => v.RaffleId).Distinct().ToList();
        var raffles = await db.Raffles.AsNoTracking().Where(r => raffleIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        return views
            .OrderByDescending(v => v.CreatedAt)
            .Select(v => new ReservationDetails(v, raffles[v.RaffleId]))
            .ToList();
    }

    // ---------- Helpers ----------

    private async Task<Result> TransitionAsync(int reservationId, ReservationStatus expected, CancellationToken ct, Action<Reservation, DateTime> apply)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var reservation = await db.Reservations.Include(r => r.Raffle).FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        var check = CheckEditable(reservation, expected);
        if (!check.Succeeded)
            return check;

        apply(reservation!, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);

        events.Publish(reservation!.RaffleId);
        return Result.Ok();
    }

    private static Result CheckEditable(Reservation? reservation, ReservationStatus expected)
    {
        if (reservation is null)
            return Result.Fail("Reserva não encontrada.");
        if (reservation.Raffle!.Status == RaffleStatus.Drawn)
            return Result.Fail("A rifa já foi sorteada; as reservas não podem mais ser alteradas.");
        if (reservation.Status != expected)
        {
            return Result.Fail(reservation.Status switch
            {
                ReservationStatus.Paid => "Esta reserva já está paga. Desfaça o pagamento antes.",
                ReservationStatus.Cancelled => "Esta reserva foi cancelada.",
                _ => "Esta reserva ainda não foi paga.",
            });
        }
        return Result.Ok();
    }

    private static async Task<string> NewCodeAsync(TalaoDbContext db, CancellationToken ct)
    {
        while (true)
        {
            var code = RandomNumberGenerator.GetString(CodeAlphabet, Reservation.CodeLength);
            if (!await db.Reservations.AnyAsync(r => r.Code == code, ct))
                return code;
        }
    }

    private static ReserveResult Failure(string error) => new(error, null, []);
}
