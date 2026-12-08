using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Talao.Core.Data;
using Talao.Core.Domain;
using Talao.Core.Services;

namespace Talao.Tests.Support;

/// <summary>
/// A real SQLite database in a temporary file, migrated like production. A file (rather than
/// in-memory) is used so concurrent connections behave as they do in the running application.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"talao-test-{Guid.NewGuid():N}.db");

    public TestDatabase()
    {
        Factory = new ContextFactory(new DbContextOptionsBuilder<TalaoDbContext>()
            .UseSqlite($"Data Source={_path};Pooling=False")
            .Options);
        using var db = Factory.CreateDbContext();
        db.Database.Migrate();

        Events = new RaffleEvents(NullLogger<RaffleEvents>.Instance);
        Raffles = new RaffleService(Factory, Events, Clock);
        Reservations = new ReservationService(Factory, Events, Clock, NullLogger<ReservationService>.Instance);
    }

    public IDbContextFactory<TalaoDbContext> Factory { get; }
    public ManualClock Clock { get; } = new();
    public RaffleEvents Events { get; }
    public RaffleService Raffles { get; }
    public ReservationService Reservations { get; }

    public static RaffleInput ValidInput(int tickets = 50, decimal price = 10m) => new()
    {
        Title = "Rifa de Teste",
        PrizeName = "Bicicleta",
        TicketCount = tickets,
        TicketPrice = price,
        PixKeyType = PixKeyType.Email,
        PixKey = "organizador@example.com",
        PixRecipientName = "Organizador Teste",
        PixCity = "São Paulo",
    };

    public async Task<Raffle> CreateOpenRaffleAsync(int tickets = 50, decimal price = 10m)
    {
        var created = await Raffles.CreateAsync(ValidInput(tickets, price));
        Assert.True(created.Succeeded, created.Error);
        var opened = await Raffles.ChangeStatusAsync(created.Value!.Id, RaffleStatus.Open);
        Assert.True(opened.Succeeded, opened.Error);
        return (await Raffles.FindAsync(created.Value.Id))!;
    }

    public async Task<ReservationView> ReserveAsync(int raffleId, params int[] numbers)
    {
        var result = await Reservations.ReserveAsync(raffleId, new ReserveRequest("Maria Souza", "(11) 98765-4321", numbers));
        Assert.True(result.Succeeded, result.Error);
        return result.Reservation!;
    }

    public void Dispose()
    {
        foreach (var file in new[] { _path, _path + "-wal", _path + "-shm" })
        {
            try { File.Delete(file); } catch (IOException) { /* best effort */ }
        }
    }

    private sealed class ContextFactory(DbContextOptions<TalaoDbContext> options) : IDbContextFactory<TalaoDbContext>
    {
        public TalaoDbContext CreateDbContext() => new(options);
    }
}

public sealed class ManualClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 11, 20, 15, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}
