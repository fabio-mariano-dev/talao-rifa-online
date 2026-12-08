using System.Globalization;
using System.Text;
using Talao.Core.Common;

namespace Talao.Core.Pix;

/// <summary>
/// Builds the "Pix Copia e Cola" text (static BR Code, EMV QRCPS-MPM format) that banking apps
/// read from a QR code. Reference: Banco Central do Brasil, "Manual de Padrões para Iniciação do Pix".
/// </summary>
public static class PixPayload
{
    private const int MaxNameLength = 25;
    private const int MaxCityLength = 15;
    private const int MaxTxIdLength = 25;

    /// <param name="key">Key already in canonical form (see <see cref="PixKey.Normalize"/>).</param>
    /// <param name="txId">Identifier shown in the recipient's statement; letters and digits only.</param>
    public static string Build(string key, string recipientName, string city, decimal? amount, string? txId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (amount is <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "O valor deve ser positivo.");

        var account = Field("00", "br.gov.bcb.pix") + Field("01", key);
        var reference = SanitizeTxId(txId);

        var sb = new StringBuilder()
            .Append(Field("00", "01"))
            .Append(Field("26", account))
            .Append(Field("52", "0000"))
            .Append(Field("53", "986"));

        if (amount is { } value)
            sb.Append(Field("54", value.ToString("0.00", CultureInfo.InvariantCulture)));

        sb.Append(Field("58", "BR"))
          .Append(Field("59", SanitizeText(recipientName, MaxNameLength)))
          .Append(Field("60", SanitizeText(city, MaxCityLength)))
          .Append(Field("62", Field("05", reference)))
          .Append("6304");

        return sb.Append(Crc16(sb.ToString()).ToString("X4")).ToString();
    }

    /// <summary>CRC-16/CCITT-FALSE (polynomial 0x1021, initial value 0xFFFF), as required by the BR Code.</summary>
    public static ushort Crc16(string data)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.UTF8.GetBytes(data))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc;
    }

    private static string Field(string id, string value)
    {
        var length = Encoding.UTF8.GetByteCount(value);
        if (length > 99)
            throw new ArgumentException($"O campo {id} excede 99 caracteres.", nameof(value));
        return id + length.ToString("00", CultureInfo.InvariantCulture) + value;
    }

    private static string SanitizeText(string value, int maxLength)
    {
        var ascii = Text.RemoveDiacritics(Text.Clean(value));
        var kept = new string(ascii.Where(c => char.IsAsciiLetterOrDigit(c) || c == ' ').ToArray()).Trim();
        if (kept.Length == 0)
            throw new ArgumentException("Texto vazio após remover caracteres especiais.", nameof(value));
        return kept.Length > maxLength ? kept[..maxLength].TrimEnd() : kept;
    }

    private static string SanitizeTxId(string? txId)
    {
        var kept = new string((txId ?? "").Where(char.IsAsciiLetterOrDigit).ToArray());
        if (kept.Length == 0)
            return "***"; // "no identifier", per the specification
        return kept.Length > MaxTxIdLength ? kept[..MaxTxIdLength] : kept;
    }
}
