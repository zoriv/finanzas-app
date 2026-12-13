using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace Finanzas.Api.Email;

/// <summary>Correo listo para enviar: destinatario, asunto y cuerpo en HTML y en texto plano.</summary>
public sealed record EmailMessage(string To, string Subject, string Html, string Text);

/// <summary>Envía un <see cref="EmailMessage"/>. Hay una implementación por modo de <see cref="EmailOptions"/>.</summary>
public interface IEmailTransport
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

/// <summary>Base común: convierte el mensaje en un <see cref="MailMessage"/> con versión HTML y de texto.</summary>
public abstract class MailMessageTransport(IOptions<EmailOptions> options) : IEmailTransport
{
    protected EmailOptions Options => options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        using var mail = new MailMessage { From = new MailAddress(Options.From), Subject = message.Subject, Body = message.Text };
        mail.To.Add(message.To);
        // Los clientes que no muestran HTML usan el texto plano; el resto, la versión HTML.
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Html, System.Text.Encoding.UTF8, "text/html"));
        mail.SubjectEncoding = mail.BodyEncoding = System.Text.Encoding.UTF8;

        using var client = CreateClient();
        await client.SendMailAsync(mail, ct);
    }

    protected abstract SmtpClient CreateClient();
}

/// <summary>Envío real por SMTP.</summary>
public sealed class SmtpEmailTransport(IOptions<EmailOptions> options) : MailMessageTransport(options)
{
    protected override SmtpClient CreateClient() => new(Options.SmtpHost, Options.SmtpPort)
    {
        EnableSsl = Options.SmtpEnableSsl,
        DeliveryMethod = SmtpDeliveryMethod.Network,
        Credentials = string.IsNullOrEmpty(Options.SmtpUser) ? null : new NetworkCredential(Options.SmtpUser, Options.SmtpPassword),
        Timeout = 15_000,
    };
}

/// <summary>
/// Desarrollo: guarda cada correo como <c>.eml</c> en una carpeta en lugar de enviarlo. Se abre con doble clic en
/// Outlook, Thunderbird o el visor de correo del sistema.
/// </summary>
public sealed class PickupFolderEmailTransport(IOptions<EmailOptions> options, IWebHostEnvironment env, ILogger<PickupFolderEmailTransport> log)
    : MailMessageTransport(options)
{
    /// <summary>Ruta absoluta de la carpeta.</summary>
    public string Folder => Path.GetFullPath(Path.Combine(env.ContentRootPath, Options.PickupFolder));

    protected override SmtpClient CreateClient()
    {
        Directory.CreateDirectory(Folder);
        log.LogInformation("Correo guardado en {Carpeta} (modo Carpeta: no se envía de verdad).", Folder);
        return new SmtpClient { DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory, PickupDirectoryLocation = Folder };
    }
}
