using System.Globalization;

namespace Talao.Web.Infrastructure;

/// <summary>Display formatting in Brazilian Portuguese and São Paulo time.</summary>
public static class Fmt
{
    public static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly TimeZoneInfo LocalZone = FindZone();

    public static string Money(decimal value) => value.ToString("C", PtBr);

    /// <summary>Pads numbers to the width of the largest one, so "7" reads "007" in a 300-number raffle.</summary>
    public static string Ticket(int number, int ticketCount) =>
        number.ToString(CultureInfo.InvariantCulture).PadLeft(ticketCount.ToString(CultureInfo.InvariantCulture).Length, '0');

    public static string Percent(double ratio) => ratio.ToString("0%", PtBr);

    public static string LongDate(DateOnly date) => date.ToString("d 'de' MMMM", PtBr);

    public static string LongDateWithYear(DateOnly date) => date.ToString("d 'de' MMMM 'de' yyyy", PtBr);

    public static string DateTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(utc, LocalZone).ToString("dd/MM/yyyy HH:mm", PtBr);

    public static string ShortDateTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(utc, LocalZone).ToString("dd/MM HH:mm", PtBr);

    public static string Count(int count, string singular, string plural) =>
        $"{count.ToString("N0", PtBr)} {(count == 1 ? singular : plural)}";

    private static TimeZoneInfo FindZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }
}
