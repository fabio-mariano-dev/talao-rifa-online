using Talao.Core.Pix;

namespace Talao.Tests.Core;

public class PixPayloadTests
{
    [Fact]
    public void Crc16_matches_the_ccitt_false_check_value()
    {
        Assert.Equal(0x29B1, PixPayload.Crc16("123456789"));
    }

    [Fact]
    public void Build_reproduces_the_example_from_the_central_bank_manual()
    {
        var payload = PixPayload.Build("123e4567-e12b-12d1-a456-426655440000", "Fulano de Tal", "BRASILIA", amount: null, txId: null);

        Assert.Equal(
            "00020126580014br.gov.bcb.pix0136123e4567-e12b-12d1-a456-4266554400005204000053039865802BR5913Fulano de Tal6008BRASILIA62070503***63041D3D",
            payload);
    }

    [Fact]
    public void Build_includes_amount_with_dot_separator_and_transaction_id()
    {
        var payload = PixPayload.Build("+5511987654321", "Maria", "Recife", 25.5m, "AB12CD");

        Assert.Contains("540525.50", payload);
        Assert.Contains("62100506AB12CD", payload);
        Assert.Equal(PixPayload.Crc16(payload[..^4]).ToString("X4"), payload[^4..]);
    }

    [Fact]
    public void Build_removes_accents_and_truncates_name_and_city()
    {
        var payload = PixPayload.Build("a@b.com", "José da Conceição Albuquerque Filho", "São José dos Campos", null, null);

        Assert.Contains("5925Jose da Conceicao Albuque", payload);
        Assert.Contains("6015Sao Jose dos Ca", payload);
    }

    [Fact]
    public void Build_rejects_non_positive_amounts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PixPayload.Build("a@b.com", "Maria", "Recife", 0m, null));
    }

    [Fact]
    public void QrCode_renders_svg()
    {
        var svg = PixQrCode.ToSvg(PixPayload.Build("a@b.com", "Maria", "Recife", 10m, "X1"));

        Assert.StartsWith("<svg", svg.TrimStart());
    }
}
