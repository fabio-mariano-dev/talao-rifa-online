using Talao.Core.Common;

namespace Talao.Tests.Core;

public class TextTests
{
    [Theory]
    [InlineData("Rifa de Natal — 2026!", "rifa-de-natal-2026")]
    [InlineData("  Ação   Beneficente  ", "acao-beneficente")]
    [InlineData("!!!", "rifa")]
    public void Slugify_produces_url_safe_text(string input, string expected)
    {
        Assert.Equal(expected, Text.Slugify(input));
    }

    [Fact]
    public void Clean_collapses_whitespace()
    {
        Assert.Equal("Maria da Silva", Text.Clean("  Maria \t da   Silva "));
    }

    [Theory]
    [InlineData("(11) 98765-4321", "11987654321")]
    [InlineData("+55 11 98765-4321", "11987654321")]
    [InlineData("1134567890", "1134567890")]
    public void Phone_normalize_accepts_brazilian_numbers(string input, string expected)
    {
        Assert.Equal(expected, BrazilianPhone.Normalize(input));
    }

    [Theory]
    [InlineData("98765-4321")]
    [InlineData("(01) 98765-4321")]
    [InlineData("(11) 88765-4321")] // 11 digits must be a mobile number starting with 9
    [InlineData("")]
    [InlineData(null)]
    public void Phone_normalize_rejects_invalid_numbers(string? input)
    {
        Assert.Null(BrazilianPhone.Normalize(input));
    }

    [Fact]
    public void Image_signature_detects_spoofed_content_type()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];

        Assert.True(ImageSignature.Matches(png, "image/png"));
        Assert.False(ImageSignature.Matches(png, "image/jpeg"));
    }
}
