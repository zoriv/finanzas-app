namespace Finanzas.Domain;

/// <summary>Archivo adjunto a un movimiento: la foto de un ticket, una factura en PDF…</summary>
/// <remarks>
/// En la base de datos solo se guardan los metadatos; el archivo va al disco (o a un volumen de Docker) con un nombre
/// aleatorio (<see cref="StoredName"/>), nunca con el que puso el usuario, para que no se pueda adivinar ni usar
/// para escribir fuera de la carpeta. Las reglas de tamaño y formato están en <see cref="AttachmentRules"/>.
/// </remarks>
public class TransactionAttachment : IUserOwned
{
    public int Id { get; set; }

    /// <inheritdoc />
    public string UserId { get; set; } = "";

    public int TransactionId { get; set; }
    public Transaction? Transaction { get; set; }

    /// <summary>Nombre original, ya saneado, que se muestra y se propone al descargar. Máximo 120 caracteres.</summary>
    public string FileName { get; set; } = "";

    /// <summary>Tipo MIME detectado por el contenido (no el que declara el navegador).</summary>
    public string ContentType { get; set; } = "";

    /// <summary>Tamaño en bytes.</summary>
    public long Size { get; set; }

    /// <summary>Nombre del archivo en el almacenamiento: un GUID con la extensión del tipo detectado.</summary>
    public string StoredName { get; set; } = "";

    /// <summary>Momento de la subida, en UTC.</summary>
    public DateTime UploadedAt { get; set; }
}
