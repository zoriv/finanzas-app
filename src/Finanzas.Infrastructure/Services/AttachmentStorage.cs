using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finanzas.Infrastructure.Services;

/// <summary>
/// Guarda y lee los archivos adjuntos en una carpeta del disco. En Docker esa carpeta debe ser un volumen.
/// </summary>
/// <remarks>
/// Los archivos se nombran con un GUID (<see cref="TransactionAttachment.StoredName"/>) y todos los accesos pasan por
/// <see cref="PathOf"/>, que rechaza cualquier nombre que no tenga esa forma: no hay manera de leer ni borrar fuera
/// de la carpeta aunque un nombre llegara manipulado.
/// </remarks>
public sealed class AttachmentStorage(string folder)
{
    /// <summary>Carpeta absoluta donde se guardan los adjuntos.</summary>
    public string Folder { get; } = Path.GetFullPath(folder);

    /// <summary>Un archivo subido hace menos que esto no se considera huérfano: puede estar a medio guardar en la BD.</summary>
    public static readonly TimeSpan OrphanGracePeriod = TimeSpan.FromHours(1);

    /// <summary>Guarda el contenido con un nombre nuevo y devuelve ese nombre.</summary>
    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Folder);
        var name = Guid.NewGuid().ToString("N") + extension;
        // FileMode.CreateNew: si por un azar imposible el nombre existiera, falla en lugar de sobrescribir.
        await using var file = new FileStream(PathOf(name), FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(file, ct);
        return name;
    }

    /// <summary>Abre un adjunto para leerlo, o null si el archivo ya no existe.</summary>
    public Stream? OpenRead(string storedName)
    {
        var path = PathOf(storedName);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null;
    }

    /// <summary>Borra un adjunto. No falla si ya no existe.</summary>
    public void Delete(string storedName)
    {
        var path = PathOf(storedName);
        if (File.Exists(path)) File.Delete(path);
    }

    /// <summary>
    /// Borra los archivos que ya no tienen registro en la base de datos: los que quedan al borrar una cuenta o un
    /// usuario, porque la base de datos borra los registros en cascada sin pasar por la aplicación.
    /// </summary>
    /// <returns>Número de archivos borrados.</returns>
    public async Task<int> DeleteOrphansAsync(FinanzasDbContext db, CancellationToken ct = default)
    {
        if (!Directory.Exists(Folder)) return 0;
        var known = (await db.TransactionAttachments.IgnoreQueryFilters().Select(a => a.StoredName).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var limit = DateTime.UtcNow - OrphanGracePeriod;
        var deleted = 0;
        foreach (var path in Directory.EnumerateFiles(Folder))
        {
            var name = Path.GetFileName(path);
            if (known.Contains(name) || !IsValidName(name) || File.GetLastWriteTimeUtc(path) > limit) continue;
            File.Delete(path);
            deleted++;
        }
        return deleted;
    }

    /// <summary>¿Tiene el nombre la forma GUID + extensión admitida que genera <see cref="SaveAsync"/>?</summary>
    public static bool IsValidName(string name) =>
        name.Length is > 32 and <= 40
        && Guid.TryParseExact(name[..32], "N", out _)
        && AttachmentRules.Allowed.Any(a => a.Extension == name[32..]);

    private string PathOf(string storedName) => IsValidName(storedName)
        ? Path.Combine(Folder, storedName)
        : throw new ArgumentException("Nombre de adjunto no válido.", nameof(storedName));
}
