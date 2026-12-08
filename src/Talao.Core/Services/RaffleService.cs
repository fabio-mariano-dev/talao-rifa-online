using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Talao.Core.Common;
using Talao.Core.Data;
using Talao.Core.Domain;
using Talao.Core.Pix;

namespace Talao.Core.Services;

/// <summary>Creating, editing and running raffles (organizer side) plus the public read models.</summary>
public sealed class RaffleService(IDbContextFactory<TalaoDbContext> dbFactory, RaffleEvents events, TimeProvider clock)
{
    private static readonly string[] AllowedImageTypes = ["image/jpeg", "image/png", "image/webp"];

    // ---------- Queries ----------

    public async Task<List<RaffleListItem>> ListAsync(bool includeDrafts, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var raffles = await db.Raffles.AsNoTracking()
            .Where(r => includeDrafts || r.Status != RaffleStatus.Draft)
            .ToListAsync(ct);

        var ids = raffles.Select(r => r.Id).ToList();
        var reservations = await db.Reservations.AsNoTracking()
            .Where(r => ids.Contains(r.RaffleId) && r.Status != ReservationStatus.Cancelled)
            .Select(r => new { r.RaffleId, r.Status, r.UnitPrice, Count = r.Tickets.Count })
            .ToListAsync(ct);

        return raffles
            .Select(raffle =>
            {
                var own = reservations.Where(r => r.RaffleId == raffle.Id).ToList();
                var paid = own.Where(r => r.Status == ReservationStatus.Paid).ToList();
                var pending = own.Where(r => r.Status == ReservationStatus.Pending).ToList();
                var summary = new RaffleSummary(
                    raffle.TicketCount,
                    Reserved: pending.Sum(r => r.Count),
                    Paid: paid.Sum(r => r.Count),
                    AmountPaid: paid.Sum(r => r.Count * r.UnitPrice),
                    AmountPending: pending.Sum(r => r.Count * r.UnitPrice));
                return new RaffleListItem(raffle, summary);
            })
            .OrderBy(i => i.Raffle.Status switch { RaffleStatus.Open => 0, RaffleStatus.Draft => 1, RaffleStatus.Closed => 2, _ => 3 })
            .ThenByDescending(i => i.Raffle.CreatedAt)
            .ToList();
    }

    public async Task<Raffle?> FindAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Raffles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    /// <summary>Board for the public page; drafts are not returned.</summary>
    public async Task<RaffleBoard?> GetPublicBoardAsync(string slug, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var raffle = await db.Raffles.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Slug == slug && r.Status != RaffleStatus.Draft, ct);
        return raffle is null ? null : await BuildBoardAsync(db, raffle, ct);
    }

    public async Task<RaffleBoard?> GetBoardAsync(int raffleId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var raffle = await db.Raffles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == raffleId, ct);
        return raffle is null ? null : await BuildBoardAsync(db, raffle, ct);
    }

    private static async Task<RaffleBoard> BuildBoardAsync(TalaoDbContext db, Raffle raffle, CancellationToken ct)
    {
        var taken = await db.Tickets.AsNoTracking()
            .Where(t => t.RaffleId == raffle.Id && t.ReservationId != null)
            .Select(t => new { t.Number, t.Reservation!.Status, t.Reservation.UnitPrice })
            .ToListAsync(ct);

        var states = new TicketState[raffle.TicketCount];
        int reserved = 0, paid = 0;
        decimal amountPaid = 0, amountPending = 0;

        foreach (var t in taken.Where(t => raffle.IsValidNumber(t.Number)))
        {
            if (t.Status == ReservationStatus.Paid)
            {
                states[t.Number - 1] = TicketState.Paid;
                paid++;
                amountPaid += t.UnitPrice;
            }
            else
            {
                states[t.Number - 1] = TicketState.Reserved;
                reserved++;
                amountPending += t.UnitPrice;
            }
        }

        return new RaffleBoard(raffle, states, new RaffleSummary(raffle.TicketCount, reserved, paid, amountPaid, amountPending));
    }

    // ---------- Commands ----------

    public async Task<Result<Raffle>> CreateAsync(RaffleInput input, CancellationToken ct = default)
    {
        var validation = Validate(input, out var pixKey);
        if (!validation.Succeeded)
            return Result<Raffle>.Fail(validation.Error!);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var raffle = new Raffle
        {
            Slug = await UniqueSlugAsync(db, input.Title, exceptId: null, ct),
            Title = Text.Clean(input.Title),
            PrizeName = Text.Clean(input.PrizeName),
            Pix = new PixSettings { Key = pixKey, RecipientName = "", City = "" },
            CreatedAt = now,
        };
        Apply(raffle, input, pixKey, now);

        for (var n = 1; n <= raffle.TicketCount; n++)
            raffle.Tickets.Add(new Ticket { Number = n });

        db.Raffles.Add(raffle);
        await db.SaveChangesAsync(ct);
        return raffle;
    }

    public async Task<Result> UpdateAsync(int raffleId, RaffleInput input, CancellationToken ct = default)
    {
        var validation = Validate(input, out var pixKey);
        if (!validation.Succeeded)
            return validation;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var raffle = await db.Raffles.FirstOrDefaultAsync(r => r.Id == raffleId, ct);
        if (raffle is null)
            return Result.Fail("Rifa não encontrada.");
        if (raffle.Status == RaffleStatus.Drawn)
            return Result.Fail("Esta rifa já foi sorteada e não pode mais ser alterada.");

        if (input.TicketCount < raffle.TicketCount)
        {
            var takenAbove = await db.Tickets
                .Where(t => t.RaffleId == raffleId && t.Number > input.TicketCount && t.ReservationId != null)
                .OrderBy(t => t.Number)
                .Select(t => t.Number)
                .FirstOrDefaultAsync(ct);
            if (takenAbove != 0)
                return Result.Fail($"Não é possível reduzir para {input.TicketCount} números: o número {takenAbove} já foi reservado.");

            await db.Tickets.Where(t => t.RaffleId == raffleId && t.Number > input.TicketCount).ExecuteDeleteAsync(ct);
        }
        else
        {
            for (var n = raffle.TicketCount + 1; n <= input.TicketCount; n++)
                db.Tickets.Add(new Ticket { RaffleId = raffleId, Number = n });
        }

        Apply(raffle, input, pixKey, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        events.Publish(raffleId);
        return Result.Ok();
    }

    public async Task<Result> ChangeStatusAsync(int raffleId, RaffleStatus target, CancellationToken ct = default)
    {
        if (target == RaffleStatus.Drawn)
            return Result.Fail("Use o registro do sorteio para encerrar a rifa com um ganhador.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var raffle = await db.Raffles.FirstOrDefaultAsync(r => r.Id == raffleId, ct);
        if (raffle is null)
            return Result.Fail("Rifa não encontrada.");

        var allowed = (raffle.Status, target) switch
        {
            (RaffleStatus.Draft, RaffleStatus.Open) => true,
            (RaffleStatus.Open, RaffleStatus.Closed) => true,
            (RaffleStatus.Closed, RaffleStatus.Open) => true,
            (RaffleStatus.Drawn, RaffleStatus.Closed) => true, // undo a result recorded by mistake
            _ => false,
        };
        if (!allowed)
            return Result.Fail("Essa mudança de situação não é permitida.");

        if (raffle.Status == RaffleStatus.Drawn)
        {
            raffle.WinningNumber = null;
            raffle.DrawnAt = null;
        }
        raffle.Status = target;
        raffle.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);

        events.Publish(raffleId);
        return Result.Ok();
    }

    /// <summary>
    /// Records the winning number (the draw itself usually happens outside the system, e.g. by the
    /// Loteria Federal result) and closes the raffle.
    /// </summary>
    public async Task<Result<DrawOutcome>> RecordDrawAsync(int raffleId, int winningNumber, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var raffle = await db.Raffles.FirstOrDefaultAsync(r => r.Id == raffleId, ct);
        if (raffle is null)
            return Result<DrawOutcome>.Fail("Rifa não encontrada.");
        if (raffle.Status is not (RaffleStatus.Open or RaffleStatus.Closed))
            return Result<DrawOutcome>.Fail("Só é possível registrar o sorteio de uma rifa aberta ou encerrada.");
        if (!raffle.IsValidNumber(winningNumber))
            return Result<DrawOutcome>.Fail($"Informe um número entre 1 e {raffle.TicketCount}.");

        var now = clock.GetUtcNow().UtcDateTime;
        raffle.WinningNumber = winningNumber;
        raffle.DrawnAt = now;
        raffle.Status = RaffleStatus.Drawn;
        raffle.UpdatedAt = now;
        await db.SaveChangesAsync(ct);

        var holder = await db.Reservations.AsNoTracking()
            .Where(r => r.RaffleId == raffleId && r.Tickets.Any(t => t.Number == winningNumber))
            .Select(ReservationService.ToView)
            .FirstOrDefaultAsync(ct);

        events.Publish(raffleId);
        return new DrawOutcome(winningNumber, holder);
    }

    public async Task<Result> DeleteAsync(int raffleId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var hasReservations = await db.Reservations.AnyAsync(r => r.RaffleId == raffleId && r.Status != ReservationStatus.Cancelled, ct);
        if (hasReservations)
            return Result.Fail("Rifas com reservas não podem ser excluídas. Encerre a rifa em vez disso.");

        var deleted = await db.Raffles.Where(r => r.Id == raffleId).ExecuteDeleteAsync(ct);
        return deleted == 0 ? Result.Fail("Rifa não encontrada.") : Result.Ok();
    }

    // ---------- Prize image ----------

    public async Task<Result> SetImageAsync(int raffleId, byte[] content, string contentType, CancellationToken ct = default)
    {
        if (content.Length == 0 || content.Length > RaffleImage.MaxBytes)
            return Result.Fail("A imagem deve ter até 2 MB.");
        if (!AllowedImageTypes.Contains(contentType) || !ImageSignature.Matches(content, contentType))
            return Result.Fail("Envie uma imagem JPG, PNG ou WebP.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var raffle = await db.Raffles.FirstOrDefaultAsync(r => r.Id == raffleId, ct);
        if (raffle is null)
            return Result.Fail("Rifa não encontrada.");

        var now = clock.GetUtcNow().UtcDateTime;
        var image = await db.RaffleImages.FirstOrDefaultAsync(i => i.RaffleId == raffleId, ct);
        if (image is null)
            db.RaffleImages.Add(new RaffleImage { RaffleId = raffleId, Content = content, ContentType = contentType, UpdatedAt = now });
        else
        {
            image.Content = content;
            image.ContentType = contentType;
            image.UpdatedAt = now;
        }
        raffle.HasImage = true;
        raffle.UpdatedAt = now;
        await db.SaveChangesAsync(ct);

        events.Publish(raffleId);
        return Result.Ok();
    }

    public async Task RemoveImageAsync(int raffleId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.RaffleImages.Where(i => i.RaffleId == raffleId).ExecuteDeleteAsync(ct);
        await db.Raffles.Where(r => r.Id == raffleId).ExecuteUpdateAsync(s => s.SetProperty(r => r.HasImage, false), ct);
        events.Publish(raffleId);
    }

    public async Task<RaffleImage?> GetPublicImageAsync(string slug, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Raffles.AsNoTracking()
            .Where(r => r.Slug == slug)
            .Join(db.RaffleImages, r => r.Id, i => i.RaffleId, (r, i) => i)
            .FirstOrDefaultAsync(ct);
    }

    // ---------- Helpers ----------

    private static Result Validate(RaffleInput input, out string pixKey)
    {
        pixKey = "";
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(input, new ValidationContext(input), errors, validateAllProperties: true))
            return Result.Fail(errors[0].ErrorMessage ?? "Dados inválidos.");

        if (decimal.Round(input.TicketPrice, 2) != input.TicketPrice)
            return Result.Fail("O valor por número deve ter no máximo duas casas decimais.");

        var key = PixKey.Normalize(input.PixKeyType, input.PixKey);
        if (!key.Succeeded)
            return Result.Fail(key.Error!);

        pixKey = key.Value!;
        return Result.Ok();
    }

    private static void Apply(Raffle raffle, RaffleInput input, string pixKey, DateTime now)
    {
        raffle.Title = Text.Clean(input.Title);
        raffle.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        raffle.PrizeName = Text.Clean(input.PrizeName);
        raffle.DrawDate = input.DrawDate;
        raffle.TicketPrice = input.TicketPrice;
        raffle.TicketCount = input.TicketCount;
        raffle.Pix.KeyType = input.PixKeyType;
        raffle.Pix.Key = pixKey;
        raffle.Pix.RecipientName = Text.Clean(input.PixRecipientName);
        raffle.Pix.City = Text.Clean(input.PixCity);
        raffle.UpdatedAt = now;
    }

    private static async Task<string> UniqueSlugAsync(TalaoDbContext db, string title, int? exceptId, CancellationToken ct)
    {
        var baseSlug = Text.Slugify(title);
        var slug = baseSlug;
        for (var i = 2; await db.Raffles.AnyAsync(r => r.Slug == slug && r.Id != exceptId, ct); i++)
            slug = $"{baseSlug}-{i}";
        return slug;
    }
}
