using Talao.Core.Domain;

namespace Talao.Web.Infrastructure;

public static class StatusText
{
    public static string Of(ReservationStatus status) => status switch
    {
        ReservationStatus.Pending => "Aguardando pagamento",
        ReservationStatus.Paid => "Pago",
        ReservationStatus.Cancelled => "Cancelada",
        _ => status.ToString(),
    };

    public static string Of(RaffleStatus status) => status switch
    {
        RaffleStatus.Draft => "Rascunho",
        RaffleStatus.Open => "Aberta",
        RaffleStatus.Closed => "Encerrada",
        RaffleStatus.Drawn => "Sorteada",
        _ => status.ToString(),
    };
}
