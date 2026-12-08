using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Talao.Web.Infrastructure;

namespace Talao.Web.Endpoints;

public static class AdminSessionEndpoints
{
    public const string LoginRateLimitPolicy = "admin-login";
    public const string LoginPage = "/admin/entrar";

    public static void MapAdminSession(this IEndpointRouteBuilder app)
    {
        // The login form is rendered by a Razor component and posts here, so the attempt can be
        // rate limited and antiforgery-validated like any other form endpoint.
        app.MapPost("/admin/sessao", SignInAsync).RequireRateLimiting(LoginRateLimitPolicy);
        app.MapPost("/admin/sair", (Delegate)SignOutAsync).RequireAuthorization();
    }

    private static async Task<IResult> SignInAsync(
        HttpContext http,
        IOptions<AdminOptions> options,
        ILogger<AdminOptions> logger,
        [FromForm] string? username,
        [FromForm] string? password,
        [FromForm] string? returnUrl)
    {
        var admin = options.Value;
        var valid = FixedTimeEquals(username?.Trim(), admin.Username) & FixedTimeEquals(password, admin.Password);
        if (!valid)
        {
            logger.LogWarning("Tentativa de login inválida a partir de {Ip}", http.Connection.RemoteIpAddress);
            return Results.LocalRedirect($"{LoginPage}?erro=credenciais{ReturnQuery(returnUrl)}");
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, admin.Username)], CookieAuthenticationDefaults.AuthenticationScheme);
        await http.SignInAsync(new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
        return Results.LocalRedirect(IsLocal(returnUrl) ? returnUrl! : "/admin");
    }

    private static async Task<IResult> SignOutAsync(HttpContext http)
    {
        await http.SignOutAsync();
        return Results.LocalRedirect(LoginPage);
    }

    private static bool FixedTimeEquals(string? given, string expected) =>
        expected.Length > 0 && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(given ?? "")),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));

    private static bool IsLocal(string? url) =>
        !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\");

    private static string ReturnQuery(string? returnUrl) =>
        IsLocal(returnUrl) ? "&returnUrl=" + Uri.EscapeDataString(returnUrl!) : "";
}
