using Talao.Core.Domain;
using Talao.Core.Pix;

namespace Talao.Tests.Core;

public class PixKeyTests
{
    [Theory]
    [InlineData(PixKeyType.Cpf, "529.982.247-25", "52998224725")]
    [InlineData(PixKeyType.Cnpj, "11.222.333/0001-81", "11222333000181")]
    [InlineData(PixKeyType.Phone, "(11) 98765-4321", "+5511987654321")]
    [InlineData(PixKeyType.Phone, "+55 21 3456-7890", "+552134567890")]
    [InlineData(PixKeyType.Email, " Contato@Exemplo.com ", "contato@exemplo.com")]
    [InlineData(PixKeyType.Random, "123E4567-E89B-12D3-A456-426614174000", "123e4567-e89b-12d3-a456-426614174000")]
    public void Normalize_accepts_valid_keys(PixKeyType type, string input, string expected)
    {
        var result = PixKey.Normalize(type, input);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(expected, result.Value);
    }

    [Theory]
    [InlineData(PixKeyType.Cpf, "529.982.247-24")]
    [InlineData(PixKeyType.Cpf, "111.111.111-11")]
    [InlineData(PixKeyType.Cnpj, "11.222.333/0001-80")]
    [InlineData(PixKeyType.Phone, "98765-4321")]
    [InlineData(PixKeyType.Email, "sem-arroba.com")]
    [InlineData(PixKeyType.Random, "não-é-uuid")]
    [InlineData(PixKeyType.Email, "   ")]
    public void Normalize_rejects_invalid_keys(PixKeyType type, string input)
    {
        Assert.False(PixKey.Normalize(type, input).Succeeded);
    }

    [Theory]
    [InlineData(PixKeyType.Cpf, "52998224725", "529.982.247-25")]
    [InlineData(PixKeyType.Cnpj, "11222333000181", "11.222.333/0001-81")]
    [InlineData(PixKeyType.Phone, "+5511987654321", "(11) 98765-4321")]
    public void Display_formats_keys_for_people(PixKeyType type, string key, string expected)
    {
        Assert.Equal(expected, PixKey.Display(type, key));
    }
}
