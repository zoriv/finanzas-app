using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Finanzas.Api.BackgroundServices;
using Finanzas.Api.Endpoints;
using Finanzas.Api.Infrastructure;
using Finanzas.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Datos ----------
var connectionString = config.GetConnectionString("Finanzas")
    ?? throw new InvalidOperationException(
        "Falta la cadena de conexión 'ConnectionStrings:Finanzas'. En producción defínela con la variable de entorno ConnectionStrings__Finanzas.");
var serverVersion = ServerVersion.Parse(config["Database:ServerVersion"] ?? "10.4.32-mariadb");

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddDbContext<FinanzasDbContext>(o =>
    o.UseMySql(connectionString, serverVersion, my => my.EnableRetryOnFailure(maxRetryCount: 5)));
builder.Services.AddFinanzasServices();

// Adjuntos (tickets y facturas) en disco. En Docker, Attachments__Folder debe apuntar a un volumen.
var attachmentsFolder = config["Attachments:Folder"] is { Length: > 0 } af ? af : "App_Data/adjuntos";
builder.Services.AddSingleton(new Finanzas.Infrastructure.Services.AttachmentStorage(
    Path.IsPathRooted(attachmentsFolder) ? attachmentsFolder : Path.Combine(builder.Environment.ContentRootPath, attachmentsFolder)));
if (config.GetValue("Attachments:CleanupEnabled", true))
    builder.Services.AddHostedService<AttachmentCleanupWorker>();

// Generación periódica de movimientos recurrentes (desactivable, p. ej. en tests).
if (config.GetValue("Recurring:WorkerEnabled", true))
    builder.Services.AddHostedService<RecurringTransactionWorker>();

// Documento OpenAPI de la API (/openapi/v1.json). Por defecto solo en desarrollo, para no exponer la superficie de la API.
var openApiEnabled = config.GetValue("OpenApi:Enabled", builder.Environment.IsDevelopment());
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Info.Title = "Zoriv API";
    doc.Info.Description = "API de Zoriv, finanzas personales. Todas las rutas /api/* (salvo /api/auth/*) requieren sesión iniciada.";
    return Task.CompletedTask;
}));

// ---------- Identidad y sesión ----------
builder.Services.AddAuthorization();
builder.Services
    .AddIdentityApiEndpoints<IdentityUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<FinanzasDbContext>();

// Correos de Identity (confirmar email, restablecer contraseña). Sin SMTP configurado se guardan como .eml en una
// carpeta (desarrollo). Ver Email/EmailOptions.cs y docs/DESPLIEGUE.md.
builder.Services.Configure<Finanzas.Api.Email.EmailOptions>(config.GetSection(Finanzas.Api.Email.EmailOptions.Section));
var emailOptions = config.GetSection(Finanzas.Api.Email.EmailOptions.Section).Get<Finanzas.Api.Email.EmailOptions>() ?? new();
if (emailOptions.UsesSmtp) builder.Services.AddSingleton<Finanzas.Api.Email.IEmailTransport, Finanzas.Api.Email.SmtpEmailTransport>();
else builder.Services.AddSingleton<Finanzas.Api.Email.IEmailTransport, Finanzas.Api.Email.PickupFolderEmailTransport>();
builder.Services.AddTransient<IEmailSender<IdentityUser>, Finanzas.Api.Email.IdentityEmailSender>();
var emailWarning = !emailOptions.UsesSmtp && !builder.Environment.IsDevelopment()
    ? "Email:SmtpHost no está configurado: los correos (confirmar email, recuperar contraseña) se guardan en una carpeta y no llegan a nadie."
    : null;

builder.Services.ConfigureApplicationCookie(o =>
{
    // Nombre interno anterior al cambio de marca a Zoriv: cambiarlo cerraría la sesión de todos los usuarios.
    o.Cookie.Name = "finanzas.auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict; // protege frente a CSRF
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromDays(14);
    o.SlidingExpiration = true;
});

// Claves de cifrado de cookies persistentes (si no, las sesiones se pierden al reiniciar el contenedor).
var dpBuilder = builder.Services.AddDataProtection().SetApplicationName("Finanzas");
if (config["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
    dpBuilder.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

// ---------- Protección frente a abuso ----------
var authPermits = config.GetValue("RateLimiting:AuthPerMinute", 10);
var apiPermits = config.GetValue("RateLimiting:ApiPerMinute", 300);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPermits, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("api", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = apiPermits, Window = TimeSpan.FromMinutes(1) }));
});

// Detrás de un proxy inverso (Nginx, Caddy, balanceador) que termina HTTPS.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    if (config.GetValue("ReverseProxy:TrustAllProxies", false))
    {
        // Solo si la app NO es accesible directamente desde internet (p. ej. dentro de una red Docker).
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    }
});

// ---------- Varios ----------
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSpanishProblemDetails(); // errores con títulos en español
builder.Services.AddHealthChecks().AddDbContextCheck<FinanzasDbContext>("mysql", tags: ["ready"]);

var app = builder.Build();
if (emailWarning is not null) app.Logger.LogWarning("{Aviso}", emailWarning);

// ---------- Migraciones ----------
if (config.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<FinanzasDbContext>().Database.MigrateAsync();
}

// ---------- Pipeline HTTP ----------
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
    app.UseHsts();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSecurityHeaders();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    // La interfaz no lleva versión en los nombres de archivo (no hay empaquetador): con "no-cache" el navegador
    // pregunta siempre al servidor (un 304 si no ha cambiado), así nunca ejecuta JS o CSS viejos tras desplegar.
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache",
});
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

var api = app.MapGroup("/api").RequireAuthorization().RequireRateLimiting("api");
var auth = app.MapGroup("/api/auth").RequireRateLimiting("auth").WithTags("Autenticación");
auth.MapIdentityApi<IdentityUser>();
auth.MapUserEndpoints(api);

api.MapDashboard()
   .MapAccounts()
   .MapCategories()
   .MapTransactions()
   .MapBudgets()
   .MapGoals()
   .MapRecurring()
   .MapRules()
   .MapImport()
   .MapReports()
   .MapPrivacy()
   .MapActivity()
   .MapAttachments();

if (openApiEnabled)
    app.MapOpenApi(); // GET /openapi/v1.json

app.Run();

public partial class Program;
