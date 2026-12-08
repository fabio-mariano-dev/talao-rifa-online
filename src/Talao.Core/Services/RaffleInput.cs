using System.ComponentModel.DataAnnotations;
using Talao.Core.Domain;

namespace Talao.Core.Services;

/// <summary>Data entered by the organizer to create or edit a raffle.</summary>
public sealed class RaffleInput
{
    [Required(ErrorMessage = "Informe o título.")]
    [StringLength(Raffle.MaxTitleLength, MinimumLength = 3, ErrorMessage = "O título deve ter entre {2} e {1} caracteres.")]
    public string Title { get; set; } = "";

    [StringLength(Raffle.MaxDescriptionLength, ErrorMessage = "A descrição pode ter no máximo {1} caracteres.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Informe o prêmio.")]
    [StringLength(Raffle.MaxPrizeLength, ErrorMessage = "O prêmio pode ter no máximo {1} caracteres.")]
    public string PrizeName { get; set; } = "";

    public DateOnly? DrawDate { get; set; }

    [Range(typeof(decimal), "0.50", "10000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "O valor por número deve estar entre R$ 0,50 e R$ 10.000,00.")]
    public decimal TicketPrice { get; set; } = 10m;

    [Range(Raffle.MinTickets, Raffle.MaxTickets, ErrorMessage = "A quantidade de números deve estar entre {1} e {2}.")]
    public int TicketCount { get; set; } = 100;

    public PixKeyType PixKeyType { get; set; } = PixKeyType.Phone;

    [Required(ErrorMessage = "Informe a chave Pix.")]
    public string PixKey { get; set; } = "";

    [Required(ErrorMessage = "Informe o nome de quem recebe o Pix.")]
    [StringLength(PixSettings.MaxRecipientLength, ErrorMessage = "O nome pode ter no máximo {1} caracteres.")]
    public string PixRecipientName { get; set; } = "";

    [Required(ErrorMessage = "Informe a cidade de quem recebe o Pix.")]
    [StringLength(PixSettings.MaxCityLength, ErrorMessage = "A cidade pode ter no máximo {1} caracteres.")]
    public string PixCity { get; set; } = "";

    public static RaffleInput From(Raffle raffle) => new()
    {
        Title = raffle.Title,
        Description = raffle.Description,
        PrizeName = raffle.PrizeName,
        DrawDate = raffle.DrawDate,
        TicketPrice = raffle.TicketPrice,
        TicketCount = raffle.TicketCount,
        PixKeyType = raffle.Pix.KeyType,
        PixKey = Pix.PixKey.Display(raffle.Pix.KeyType, raffle.Pix.Key),
        PixRecipientName = raffle.Pix.RecipientName,
        PixCity = raffle.Pix.City,
    };
}
