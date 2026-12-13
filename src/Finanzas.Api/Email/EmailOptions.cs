namespace Finanzas.Api.Email;

/// <summary>Configuración del envío de correos (sección <c>Email</c> de appsettings o variables <c>Email__*</c>).</summary>
/// <remarks>
/// <para>Hay dos formas de enviar:</para>
/// <list type="bullet">
///   <item><b>Smtp</b>: por un servidor SMTP real (el de tu proveedor de correo, SendGrid, Mailgun, Amazon SES…).</item>
///   <item><b>Carpeta</b>: guarda cada correo como un archivo <c>.eml</c> en <see cref="PickupFolder"/>, que se abre con
///   Outlook o Thunderbird. Es lo que se usa en desarrollo para probar sin enviar nada de verdad.</item>
/// </list>
/// </remarks>
public sealed class EmailOptions
{
    public const string Section = "Email";

    /// <summary>"Smtp" o "Carpeta". Si no se indica: Smtp cuando hay <see cref="SmtpHost"/>; si no, Carpeta.</summary>
    public string? Mode { get; set; }

    /// <summary>Remitente, p. ej. <c>"Zoriv &lt;no-responder@zoriv.app&gt;"</c>.</summary>
    public string From { get; set; } = "Zoriv <no-responder@localhost>";

    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUser { get; set; }

    /// <summary>Contraseña SMTP. Nunca en appsettings.json: usa la variable de entorno <c>Email__SmtpPassword</c>.</summary>
    public string? SmtpPassword { get; set; }

    /// <summary>STARTTLS/TLS. Solo debería desactivarse contra un servidor local de pruebas.</summary>
    public bool SmtpEnableSsl { get; set; } = true;

    /// <summary>Carpeta del modo Carpeta. Relativa a la raíz de la aplicación si no es absoluta.</summary>
    public string PickupFolder { get; set; } = "App_Data/correos";

    /// <summary>
    /// Dirección pública de la aplicación (p. ej. <c>https://zoriv.app</c>), para los enlaces de los correos.
    /// Obligatoria en producción: tomarla de la cabecera Host de la petición permitiría a un atacante hacer que el
    /// enlace de restablecer contraseña apunte a su propio dominio ("password reset poisoning").
    /// </summary>
    public string? PublicUrl { get; set; }

    /// <summary>Modo efectivo según la configuración.</summary>
    public bool UsesSmtp => string.Equals(Mode, "Smtp", StringComparison.OrdinalIgnoreCase)
        || (Mode is null && !string.IsNullOrWhiteSpace(SmtpHost));
}
