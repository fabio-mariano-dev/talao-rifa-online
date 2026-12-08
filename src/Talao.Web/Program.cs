using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Talao.Core.Data;
using Talao.Core.Services;
using Talao.Web.Components;
using Talao.Web.Endpoints;
using Talao.Web.Infrastructure;

CultureInfo.DefaultThreadCurrentCulture = Fmt.PtBr;
CultureInfo.DefaultThreadCurrentUICulture = Fmt.PtBr;

var builder = WebApplication.CreateBuilder(args);

// ---------- Data ----------
var connectionString = ResolveDatabasePath(
    builder.Configuration.GetConnectionString("Talao") ?? throw new InvalidOperationException("Configure 'ConnectionStrings:Talao'."),
    builder.Environment.ContentRootPath);
builder.Services.AddDbContextFactory<TalaoDbContext>(o => o.UseSqlite(connectionString));

// ---------- Domain ----------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<RaffleEvents>();
builder.Services.AddSingleton<RaffleService>();
builder.Services.AddSingleton<ReservationService>();

// ---------- Admin authentication ----------
builder.Services.AddOptions<AdminOptions>()
    .Bind(builder.Configuration.GetSection(AdminOptions.Section))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = AdminSessionEndpoints.LoginPage;
        o.Cookie.Name = "talao_admin";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromDays(7);
        o.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddRateLimiter(o =>
{
    o.AddPolicy(AdminSessionEndpoints.LoginRateLimitPolicy, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
    o.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.Redirect($"{AdminSessionEndpoints.LoginPage}?erro=limite");
        return ValueTask.CompletedTask;
    };
});

// ---------- UI ----------
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

await PrepareDatabaseAsync(app);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/erro", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStatusCodePagesWithReExecute("/nao-encontrado", createScopeForStatusCodePages: true);

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseRequestLocalization("pt-BR");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapAdminSession();
app.MapRaffleFiles();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

// Relative SQLite paths are resolved from the application folder (not the shell's current
// directory), and the folder is created on first run.
static string ResolveDatabasePath(string connectionString, string contentRoot)
{
    var builder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString);
    if (string.IsNullOrEmpty(builder.DataSource) || builder.DataSource == ":memory:" || builder.Mode == Microsoft.Data.Sqlite.SqliteOpenMode.Memory)
        return connectionString;

    builder.DataSource = Path.GetFullPath(builder.DataSource, contentRoot);
    Directory.CreateDirectory(Path.GetDirectoryName(builder.DataSource)!);
    return builder.ToString();
}

static async Task PrepareDatabaseAsync(WebApplication app)
{
    var dbFactory = app.Services.GetRequiredService<IDbContextFactory<TalaoDbContext>>();
    await using (var db = await dbFactory.CreateDbContextAsync())
    {
        await db.Database.MigrateAsync();
        // WAL lets visitors keep reading the board while a reservation is being written.
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
    }

    if (app.Configuration.GetValue<bool>("DemoData:Enabled"))
        await DemoDataSeeder.SeedAsync(app.Services);
}

/// <summary>Entry point marker, used by the integration tests.</summary>
public partial class Program;
