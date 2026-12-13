using System.Collections.Concurrent;
using System.Net.Http.Json;
using Finanzas.Api.Email;
using Finanzas.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Finanzas.Tests;

/// <summary>
/// Levanta la API en memoria contra una base de datos MySQL/MariaDB temporal creada con las migraciones,
/// que se borra al terminar. Cada clase de tests que la usa obtiene su propia base de datos.
/// </summary>
/// <remarks>
/// Necesita un servidor accesible. Por defecto usa el MariaDB local de XAMPP (root sin contraseña); se cambia con
/// la variable de entorno <c>FINANZAS_TEST_MYSQL</c> (cadena de conexión sin <c>Database</c>).
/// </remarks>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _db = "finanzas_test_" + Guid.NewGuid().ToString("N")[..8];

    /// <summary>Carpeta temporal de adjuntos de esta clase de tests; se borra al terminar.</summary>
    public string AttachmentsFolder { get; } = Path.Combine(Path.GetTempPath(), "zoriv-adjuntos-" + Guid.NewGuid().ToString("N")[..8]);

    /// <summary>Correos "enviados" durante los tests, en lugar de mandarlos o guardarlos en disco.</summary>
    public EmailOutbox Outbox { get; } = new();

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        var server = Environment.GetEnvironmentVariable("FINANZAS_TEST_MYSQL") ?? "Server=localhost;Port=3306;User=root;Password=;";
        builder.UseSetting("ConnectionStrings:Finanzas", $"{server.TrimEnd(';')};Database={_db};");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("RateLimiting:AuthPerMinute", "1000");
        // La tarea en segundo plano se desactiva: los tests generan los recurrentes de forma explícita y determinista.
        builder.UseSetting("Recurring:WorkerEnabled", "false");
        builder.UseSetting("OpenApi:Enabled", "true");
        builder.UseSetting("Attachments:Folder", AttachmentsFolder);
        builder.UseSetting("Attachments:CleanupEnabled", "false");
        builder.UseSetting("Email:PublicUrl", "https://zoriv.test");
        builder.ConfigureTestServices(s => s.Replace(ServiceDescriptor.Singleton<IEmailTransport>(Outbox)));
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<FinanzasDbContext>().Database.EnsureDeletedAsync();
        await base.DisposeAsync();
        if (Directory.Exists(AttachmentsFolder)) Directory.Delete(AttachmentsFolder, recursive: true);
    }

    /// <summary>Registra un usuario nuevo, inicia sesión y hace el alta inicial. Devuelve el cliente con la cookie.</summary>
    /// <param name="demoData">Si es true, el usuario empieza con 6 meses de datos de ejemplo.</param>
    public async Task<HttpClient> CreateUserClientAsync(bool demoData = false) =>
        (await CreateUserAsync(demoData)).Client;

    /// <summary>Igual que <see cref="CreateUserClientAsync"/>, pero devuelve también la contraseña (para ajustes y RGPD).</summary>
    public async Task<(HttpClient Client, string Email, string Password)> CreateUserAsync(bool demoData = false)
    {
        var client = CreateClient(); // el cliente de pruebas guarda las cookies entre peticiones
        var email = $"test-{Guid.NewGuid():N}@finanzas.test";
        var password = "Test-" + Guid.NewGuid().ToString("N")[..12] + "!9aA";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/onboarding", new { demoData })).EnsureSuccessStatusCode();
        return (client, email, password);
    }
}

/// <summary>Buzón en memoria que sustituye al envío de correo en los tests.</summary>
public sealed class EmailOutbox : IEmailTransport
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    /// <summary>Último correo enviado a <paramref name="to"/>, o null.</summary>
    public EmailMessage? LastTo(string to) => _sent.LastOrDefault(m => m.To == to);
}
