using System.Text;
using Talao.Core.Common;
using Talao.Core.Services;
using Talao.Web.Infrastructure;

namespace Talao.Web.Endpoints;

public static class RaffleFileEndpoints
{
    public static void MapRaffleFiles(this IEndpointRouteBuilder app)
    {
        app.MapGet("/rifa/{slug}/imagem", GetImageAsync);
        app.MapGet("/admin/rifas/{id:int}/reservas.csv", ExportReservationsAsync).RequireAuthorization();
    }

    private static async Task<IResult> GetImageAsync(string slug, RaffleService raffles, HttpContext http, CancellationToken ct)
    {
        var image = await raffles.GetPublicImageAsync(slug, ct);
        if (image is null)
            return Results.NotFound();

        http.Response.Headers.CacheControl = "public, max-age=300";
        return Results.File(image.Content, image.ContentType, lastModified: image.UpdatedAt);
    }

    private static async Task<IResult> ExportReservationsAsync(int id, RaffleService raffles, ReservationService reservations, CancellationToken ct)
    {
        var raffle = await raffles.FindAsync(id, ct);
        if (raffle is null)
            return Results.NotFound();

        var list = await reservations.ListAsync(id, ct);
        var csv = new StringBuilder();
        csv.AppendLine("Código;Participante;Celular;Números;Quantidade;Valor;Situação;Reservado em;Pago em");
        foreach (var r in list.OrderBy(r => r.CreatedAt))
        {
            csv.AppendJoin(';',
                Cell(r.Code),
                Cell(r.BuyerName),
                Cell(BrazilianPhone.Format(r.BuyerPhone)),
                Cell(string.Join(' ', r.Numbers.Select(n => Fmt.Ticket(n, raffle.TicketCount)))),
                r.Numbers.Count,
                Cell(r.Total.ToString("N2", Fmt.PtBr)),
                Cell(StatusText.Of(r.Status)),
                Cell(Fmt.DateTime(r.CreatedAt)),
                Cell(r.PaidAt is { } paid ? Fmt.DateTime(paid) : ""));
            csv.AppendLine();
        }

        // BOM + semicolons: opens correctly in Excel configured for Portuguese.
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return Results.File(bytes, "text/csv; charset=utf-8", $"reservas-{raffle.Slug}.csv");
    }

    /// <summary>Quotes a value and neutralizes formula injection (cells starting with = + - @).</summary>
    private static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
