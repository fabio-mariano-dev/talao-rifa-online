using System.ComponentModel.DataAnnotations;

namespace Talao.Web.Infrastructure;

public sealed class AdminOptions
{
    public const string Section = "Admin";
    public const int MinPasswordLength = 10;

    [Required(ErrorMessage = "Configure 'Admin:Username'.")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "Configure 'Admin:Password' (variável de ambiente Admin__Password ou user-secrets).")]
    [MinLength(MinPasswordLength, ErrorMessage = "'Admin:Password' deve ter pelo menos 10 caracteres.")]
    public string Password { get; set; } = "";
}
