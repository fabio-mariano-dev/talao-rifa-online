using Microsoft.EntityFrameworkCore;
using Talao.Core.Data;
using Talao.Core.Domain;
using Talao.Core.Services;

namespace Talao.Web.Infrastructure;

/// <summary>
/// Fills an empty database with a fictional raffle so the application can be explored right after
/// cloning. Enabled only through configuration ("DemoData:Enabled"), which is on in Development.
/// </summary>
public static class DemoDataSeeder
{
    private static readonly (string Name, string Phone)[] People =
    [
        ("Ana Beatriz Moreira", "11991234501"), ("Carlos Eduardo Lima", "11991234502"), ("Fernanda Rocha", "21991234503"),
        ("Gustavo Henrique Alves", "31991234504"), ("Juliana Pereira", "11991234505"), ("Marcos Vinícius Teixeira", "41991234506"),
        ("Patrícia Gomes", "11991234507"), ("Rafael Nogueira", "51991234508"), ("Renata Cardoso", "11991234509"),
        ("Thiago Barbosa", "61991234510"), ("Vanessa Ribeiro", "11991234511"), ("Leonardo Martins", "71991234512"),
    ];

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var dbFactory = services.GetRequiredService<IDbContextFactory<TalaoDbContext>>();
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            if (await db.Raffles.AnyAsync(ct))
                return;
        }

        var raffles = services.GetRequiredService<RaffleService>();
        var reservations = services.GetRequiredService<ReservationService>();

        var created = await raffles.CreateAsync(new RaffleInput
        {
            Title = "Rifa Solidária da Biblioteca Comunitária",
            Description = "Toda a arrecadação vai para a compra de livros e a reforma da sala de leitura do bairro. O sorteio será feito ao vivo, com base na extração da Loteria Federal.",
            PrizeName = "Bicicleta aro 29 com 21 marchas",
            DrawDate = DateOnly.FromDateTime(DateTime.Today.AddDays(24)),
            TicketCount = 300,
            TicketPrice = 10m,
            PixKeyType = PixKeyType.Email,
            PixKey = "pix@biblioteca-exemplo.org",
            PixRecipientName = "Associação Biblioteca Exemplo",
            PixCity = "São Paulo",
        }, ct);
        if (!created.Succeeded)
            return;

        var raffleId = created.Value!.Id;
        await raffles.ChangeStatusAsync(raffleId, RaffleStatus.Open, ct);

        var random = new Random(2026);
        var free = Enumerable.Range(1, 300).OrderBy(_ => random.Next()).ToQueue();
        for (var i = 0; i < People.Length; i++)
        {
            var count = random.Next(2, 14);
            var numbers = Enumerable.Range(0, count).Select(_ => free.Dequeue()).ToList();
            var result = await reservations.ReserveAsync(raffleId, new ReserveRequest(People[i].Name, People[i].Phone, numbers), ct);
            if (result.Succeeded && i % 3 != 0)
                await reservations.ConfirmPaymentAsync(result.Reservation!.Id, ct);
        }

        await raffles.CreateAsync(new RaffleInput
        {
            Title = "Cesta de Natal do Grupo de Corrida",
            PrizeName = "Cesta de Natal completa",
            TicketCount = 100,
            TicketPrice = 5m,
            PixKeyType = PixKeyType.Phone,
            PixKey = "(11) 99123-4500",
            PixRecipientName = "Grupo de Corrida Exemplo",
            PixCity = "Campinas",
        }, ct);
    }

    private static Queue<int> ToQueue(this IEnumerable<int> source) => new(source);
}
