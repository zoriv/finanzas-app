using System.Text;

namespace Finanzas.Domain;

/// <summary>Qué archivos se pueden adjuntar a un movimiento y cómo se nombran.</summary>
/// <remarks>
/// El formato se detecta por los primeros bytes del archivo ("número mágico"), no por la extensión ni por el tipo que
/// envía el navegador, que el usuario controla. Así un HTML o un ejecutable renombrado a .jpg se rechaza.
/// </remarks>
public static class AttachmentRules
{
    /// <summary>Tamaño máximo de un adjunto: 5 MB (de sobra para una foto de móvil o un PDF de factura).</summary>
    public const long MaxBytes = 5 * 1024 * 1024;

    /// <summary>Máximo de adjuntos por movimiento.</summary>
    public const int MaxPerTransaction = 10;

    /// <summary>Formatos admitidos: tipo MIME y extensión con la que se guarda.</summary>
    public static readonly IReadOnlyList<(string ContentType, string Extension)> Allowed =
    [
        ("image/jpeg", ".jpg"), ("image/png", ".png"), ("image/webp", ".webp"), ("application/pdf", ".pdf"),
    ];

    /// <summary>Bytes que hay que leer del principio del archivo para <see cref="Detect"/>.</summary>
    public const int HeaderLength = 12;

    /// <summary>Detecta el formato por la cabecera del archivo. Devuelve null si no es uno de los admitidos.</summary>
    public static (string ContentType, string Extension)? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith((byte[])[0xFF, 0xD8, 0xFF])) return Allowed[0];
        if (header.StartsWith((byte[])[0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A])) return Allowed[1];
        if (header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8)) return Allowed[2];
        if (header.StartsWith("%PDF-"u8)) return Allowed[3];
        return null;
    }

    /// <summary>
    /// Nombre para mostrar: sin ruta, sin caracteres de control ni separadores, recortado a 120 caracteres
    /// conservando la extensión. Nunca vacío.
    /// </summary>
    public static string SanitizeFileName(string? name)
    {
        // Path.GetFileName no quita "\" en Linux: se cortan a mano ambos separadores.
        var bare = (name ?? "").Split('/', '\\')[^1];
        var sb = new StringBuilder(bare.Length);
        foreach (var c in bare.Normalize(NormalizationForm.FormC))
            if (!char.IsControl(c) && c is not ('"' or '<' or '>' or '|' or ':' or '*' or '?')) sb.Append(c);
        var clean = sb.ToString().Trim().Trim('.');
        if (clean.Length == 0) return "adjunto";
        if (clean.Length <= 120) return clean;
        var ext = Path.GetExtension(clean);
        return ext.Length is > 0 and <= 10 ? clean[..(120 - ext.Length)] + ext : clean[..120];
    }
}
