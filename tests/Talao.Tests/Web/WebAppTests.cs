using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Talao.Tests.Web;

/// <summary>
/// Runs the real application in memory (with its demo data and a throwaway SQLite file) and checks
/// the HTTP surface: public pages, admin protection, sign-in and file endpoints.
/// </summary>
public sealed partial class WebAppTests : IClassFixture<WebAppTests.AppFactory>
{
    private const string DemoSlug = "rifa-solidaria-da-biblioteca-comunitaria";
    private readonly AppFactory _factory;

    public WebAppTests(AppFactory factory) => _factory = factory;

    [Fact]
    public async Task Home_lists_published_raffles_only()
    {
        var html = await GetHtmlAsync("/");

        Assert.Contains("Rifa Solidária da Biblioteca Comunitária", html);
        Assert.DoesNotContain("Cesta de Natal", html); // the demo draft
    }

    [Fact]
    public async Task Raffle_page_renders_the_number_board()
    {
        var html = await GetHtmlAsync($"/rifa/{DemoSlug}");

        Assert.Contains("Número 300", html);
        Assert.Contains("R$ 10,00", html);
    }

    [Theory]
    [InlineData("/rifa/nao-existe")]
    [InlineData("/rifa/cesta-de-natal-do-grupo-de-corrida")]
    [InlineData("/reserva/ZZZZZZ")]
    public async Task Unknown_or_unpublished_pages_return_404(string url)
    {
        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await Client().GetAsync("/");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
    }

    [Theory]
    [InlineData("/admin")]
    [InlineData("/admin/rifas/1")]
    [InlineData("/admin/rifas/1/reservas.csv")]
    public async Task Admin_area_requires_sign_in(string url)
    {
        var response = await Client().GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/admin/entrar", response.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        var client = Client();

        var response = await SignInAsync(client, "admin", "senha-incorreta");

        Assert.Equal("/admin/entrar?erro=credenciais", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Sign_in_unlocks_admin_pages_and_csv_export()
    {
        var client = Client();

        var response = await SignInAsync(client, "admin", AppFactory.AdminPassword);
        Assert.Equal("/admin", response.Headers.Location!.OriginalString);

        var admin = await client.GetAsync("/admin");
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);

        var csv = await client.GetAsync("/admin/rifas/1/reservas.csv");
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
        var content = await csv.Content.ReadAsStringAsync();
        Assert.StartsWith("Código;Participante;Celular", content.TrimStart('﻿'));
    }

    [Fact]
    public async Task Sign_in_without_antiforgery_token_is_refused()
    {
        var response = await Client().PostAsync("/admin/sessao", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["username"] = "admin",
            ["password"] = AppFactory.AdminPassword,
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Prize_image_returns_404_when_missing()
    {
        var response = await Client().GetAsync($"/rifa/{DemoSlug}/imagem");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>Blazor encodes non-ASCII characters as entities; decode so assertions read naturally.</summary>
    private async Task<string> GetHtmlAsync(string url) => WebUtility.HtmlDecode(await Client().GetStringAsync(url));

    private HttpClient Client() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string username, string password)
    {
        var page = await client.GetStringAsync("/admin/entrar");
        var match = AntiforgeryField().Match(page);
        Assert.True(match.Success, "Antiforgery token not found on the login page.");
        var token = WebUtility.HtmlDecode(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value);

        return await client.PostAsync("/admin/sessao", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["username"] = username,
            ["password"] = password,
            ["returnUrl"] = "",
        }));
    }

    [GeneratedRegex("<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|<input[^>]*value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"")]
    private static partial Regex AntiforgeryField();

    public sealed class AppFactory : WebApplicationFactory<Program>
    {
        public const string AdminPassword = "senha-de-teste-123";

        private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"talao-web-{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Talao", $"Data Source={_databasePath};Pooling=False");
            builder.UseSetting("Admin:Password", AdminPassword);
            builder.UseSetting("DemoData:Enabled", "true");
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            foreach (var file in new[] { _databasePath, _databasePath + "-wal", _databasePath + "-shm" })
            {
                try { File.Delete(file); } catch (IOException) { /* best effort */ }
            }
        }
    }
}
