using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Finanzas.Api.Email;

/// <summary>
/// Correos de ASP.NET Core Identity (confirmar email y restablecer contraseña), en español y con la marca Zoriv.
/// </summary>
/// <remarks>
/// Identity llama a esta clase desde sus endpoints <c>/api/auth/register</c>, <c>/resendConfirmationEmail</c>,
/// <c>/forgotPassword</c> y <c>/manage/info</c> (cambio de email). Los enlaces no van a las páginas de Identity (que
/// responden en inglés), sino a la interfaz: <c>/#confirmar</c> y <c>/#restablecer</c>, que llaman a la API y muestran
/// el resultado en español.
/// </remarks>
public sealed class IdentityEmailSender(
    IEmailTransport transport, IOptions<EmailOptions> options, IHttpContextAccessor http, IHostEnvironment env,
    ILogger<IdentityEmailSender> log)
    : IEmailSender<IdentityUser>
{
    public Task SendConfirmationLinkAsync(IdentityUser user, string email, string confirmationLink) => SendAsync(baseUrl =>
    {
        // Identity genera un enlace a su propio endpoint; se conservan sus parámetros y se lleva a la interfaz.
        // Identity entrega el enlace ya codificado para HTML ("&amp;" entre parámetros): se decodifica antes de leerlo.
        var query = QueryHelpers.ParseQuery(new Uri(WebUtility.HtmlDecode(confirmationLink)).Query);
        if (!query.TryGetValue("userId", out var userId) || !query.TryGetValue("code", out var code))
            throw new InvalidOperationException("El enlace de confirmación de Identity no tiene el formato esperado.");
        var parameters = new Dictionary<string, string?> { ["userId"] = userId.ToString(), ["code"] = code.ToString() };
        if (query.TryGetValue("changedEmail", out var changed)) parameters["changedEmail"] = changed.ToString();
        // Los parámetros van detrás del fragmento (#confirmar?…), donde los lee la interfaz; AddQueryString los
        // pondría delante. Al ir en el fragmento, además, el navegador no los envía al servidor ni quedan en sus logs.
        return EmailTemplates.Confirmation(email, $"{baseUrl}/#confirmar{QueryString.Create(parameters)}");
    });

    public Task SendPasswordResetCodeAsync(IdentityUser user, string email, string resetCode) => SendAsync(baseUrl =>
        EmailTemplates.PasswordReset(email, $"{baseUrl}/#restablecer?code={Uri.EscapeDataString(resetCode)}"));

    /// <summary>Flujo antiguo de Identity (Razor Pages); los endpoints de API usan el de código. Se cubre por si acaso.</summary>
    public Task SendPasswordResetLinkAsync(IdentityUser user, string email, string resetLink) =>
        SendAsync(_ => EmailTemplates.PasswordReset(email, resetLink));

    /// <summary>
    /// Envía el correo sin dejar que un fallo de correo rompa la operación que lo pidió: si el SMTP no responde
    /// durante el registro, la cuenta ya está creada y el usuario puede pedir el correo de nuevo desde Ajustes.
    /// </summary>
    private async Task SendAsync(Func<string, EmailMessage> build)
    {
        var baseUrl = BaseUrl();
        if (baseUrl is null)
        {
            log.LogWarning("No se envía el correo: falta Email:PublicUrl (obligatoria en producción para los enlaces).");
            return;
        }
        try { await transport.SendAsync(build(baseUrl)); }
        catch (Exception ex) when (ex is System.Net.Mail.SmtpException or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            log.LogError(ex, "No se ha podido enviar un correo.");
        }
    }

    /// <summary>
    /// Dirección base para los enlaces. En producción solo se acepta la configurada (ver <see cref="EmailOptions.PublicUrl"/>):
    /// tomarla de la petición permitiría falsificar el enlace. En desarrollo, si falta, se usa la de la petición.
    /// </summary>
    private string? BaseUrl()
    {
        if (options.Value.PublicUrl is { Length: > 0 } configured) return configured.TrimEnd('/');
        if (!env.IsDevelopment() || http.HttpContext?.Request is not { } request) return null;
        return $"{request.Scheme}://{request.Host}{request.PathBase}";
    }
}

/// <summary>Textos de los correos. Todo lo variable se escapa para HTML.</summary>
public static class EmailTemplates
{
    public static EmailMessage Confirmation(string to, string link) => Build(to,
        "Confirma tu email en Zoriv",
        "Confirma tu email",
        "Pulsa el botón para confirmar que este email es tuyo. Así podrás recuperar la contraseña si la olvidas.",
        "Confirmar email", link,
        "Si no has creado una cuenta en Zoriv, ignora este mensaje.");

    public static EmailMessage PasswordReset(string to, string link) => Build(to,
        "Restablece tu contraseña de Zoriv",
        "Restablece tu contraseña",
        "Has pedido cambiar la contraseña de tu cuenta. Pulsa el botón y elige una nueva. El enlace caduca en 24 horas.",
        "Elegir nueva contraseña", link,
        "Si no lo has pedido tú, ignora este mensaje: tu contraseña no cambia.");

    private static EmailMessage Build(string to, string subject, string title, string body, string button, string link, string footer)
    {
        var l = WebUtility.HtmlEncode(link);
        var html = $"""
            <!DOCTYPE html>
            <html lang="es"><body style="margin:0;background:#eef3ff;font-family:Roboto,'Segoe UI',Arial,sans-serif;color:#1e293b">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr><td align="center" style="padding:32px 16px">
                <table role="presentation" width="100%" style="max-width:520px;background:#fff;border-radius:4px;box-shadow:0 1px 3px rgba(0,0,0,.15)">
                  <tr><td style="background:#0a24a8;padding:20px 28px;color:#fff;font-size:22px;font-weight:700;letter-spacing:2px">ZORIV</td></tr>
                  <tr><td style="padding:28px">
                    <h1 style="margin:0 0 12px;font-size:20px">{WebUtility.HtmlEncode(title)}</h1>
                    <p style="margin:0 0 24px;line-height:1.5">{WebUtility.HtmlEncode(body)}</p>
                    <a href="{l}" style="display:inline-block;background:#1349d8;color:#fff;text-decoration:none;padding:12px 20px;border-radius:2px;font-weight:600;text-transform:uppercase;font-size:14px">{WebUtility.HtmlEncode(button)}</a>
                    <p style="margin:24px 0 0;font-size:12px;color:#64748b;line-height:1.5">Si el botón no funciona, copia este enlace en el navegador:<br><span style="word-break:break-all">{l}</span></p>
                    <p style="margin:16px 0 0;font-size:12px;color:#64748b">{WebUtility.HtmlEncode(footer)}</p>
                  </td></tr>
                </table>
              </td></tr></table>
            </body></html>
            """;
        var text = $"{title}\n\n{body}\n\n{button}: {link}\n\n{footer}\n";
        return new EmailMessage(to, subject, html, text);
    }
}
