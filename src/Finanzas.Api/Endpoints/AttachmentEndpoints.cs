using Finanzas.Domain;
using Finanzas.Infrastructure;
using Finanzas.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>
/// Tickets y facturas adjuntos a los movimientos: <c>/api/transactions/{id}/attachments</c> y <c>/api/attachments/{id}</c>.
/// </summary>
/// <remarks>
/// Seguridad: el formato se comprueba por el contenido (<see cref="AttachmentRules.Detect"/>), el tamaño tiene límite,
/// el archivo se guarda con un nombre aleatorio y se sirve con <c>Content-Security-Policy: sandbox</c>, de modo que
/// aunque alguien consiguiera colar algo ejecutable, el navegador no lo ejecutaría con la sesión del usuario.
/// </remarks>
public static class AttachmentEndpoints
{
    public static RouteGroupBuilder MapAttachments(this RouteGroupBuilder api)
    {
        var tx = api.MapGroup("/transactions/{transactionId:int}/attachments").WithTags("Adjuntos");

        tx.MapGet("/", async (int transactionId, FinanzasDbContext db) =>
        {
            if (!await db.Transactions.AnyAsync(t => t.Id == transactionId)) return Results.NotFound();
            return Results.Ok(await db.TransactionAttachments.AsNoTracking()
                .Where(a => a.TransactionId == transactionId).OrderBy(a => a.Id)
                .Select(a => new AttachmentView(a.Id, a.FileName, a.ContentType, a.Size, a.UploadedAt)).ToListAsync());
        });

        // Formulario multipart con un campo "file". Se lee a mano (sin enlazar IFormFile) para controlar los límites;
        // la cookie de sesión es SameSite=Strict, así que otra web no puede subir archivos en nombre del usuario.
        tx.MapPost("/", async (int transactionId, HttpRequest request, FinanzasDbContext db, AttachmentStorage storage) =>
        {
            if (!await db.Transactions.AnyAsync(t => t.Id == transactionId)) return Results.NotFound();
            if (!request.HasFormContentType) return Invalid("Envía el archivo como formulario (multipart/form-data).");

            var form = await request.ReadFormAsync();
            if (form.Files.GetFile("file") is not { } file || file.Length == 0) return Invalid("Falta el archivo.");
            if (file.Length > AttachmentRules.MaxBytes) return Invalid("El archivo supera el máximo de 5 MB.");
            if (await db.TransactionAttachments.CountAsync(a => a.TransactionId == transactionId) >= AttachmentRules.MaxPerTransaction)
                return Invalid($"Un movimiento admite como máximo {AttachmentRules.MaxPerTransaction} adjuntos.");

            await using var content = file.OpenReadStream();
            var header = new byte[AttachmentRules.HeaderLength];
            var read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
            if (AttachmentRules.Detect(header.AsSpan(0, read)) is not { } format)
                return Invalid("Formato no admitido. Sube una foto (JPG, PNG o WebP) o un PDF.");
            content.Position = 0;

            var stored = await storage.SaveAsync(content, format.Extension);
            var attachment = new TransactionAttachment
            {
                TransactionId = transactionId, FileName = AttachmentRules.SanitizeFileName(file.FileName),
                ContentType = format.ContentType, Size = file.Length, StoredName = stored, UploadedAt = DateTime.UtcNow,
            };
            db.TransactionAttachments.Add(attachment);
            try { await db.SaveChangesAsync(); }
            catch { storage.Delete(stored); throw; } // sin registro, el archivo sobra
            return Results.Created($"/api/attachments/{attachment.Id}",
                new AttachmentView(attachment.Id, attachment.FileName, attachment.ContentType, attachment.Size, attachment.UploadedAt));
        })
        // 5 MB de archivo más el envoltorio del formulario. Kestrel corta antes de leer nada si se supera.
        .WithMetadata(new RequestSizeLimitAttribute(AttachmentRules.MaxBytes + 64 * 1024));

        var g = api.MapGroup("/attachments").WithTags("Adjuntos");

        /// Muestra la imagen en el navegador o descarga el archivo (<c>?download=true</c>). Los PDF se descargan siempre:
        /// con la cabecera "sandbox" el visor de PDF de Chrome no funciona, y quitarla dejaría ejecutar el PDF en nuestro dominio.
        g.MapGet("/{id:int}", async (int id, bool? download, FinanzasDbContext db, AttachmentStorage storage, HttpResponse response) =>
        {
            var a = await db.TransactionAttachments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (a is null || storage.OpenRead(a.StoredName) is not { } stream) return Results.NotFound();
            response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'; img-src 'self'; style-src 'unsafe-inline'";
            response.Headers.CacheControl = "private, max-age=3600";
            var asDownload = download == true || a.ContentType == "application/pdf";
            return Results.File(stream, a.ContentType, asDownload ? a.FileName : null, enableRangeProcessing: true);
        });

        g.MapDelete("/{id:int}", async (int id, FinanzasDbContext db, AttachmentStorage storage) =>
        {
            var a = await db.TransactionAttachments.FirstOrDefaultAsync(x => x.Id == id);
            if (a is null) return Results.NotFound();
            db.TransactionAttachments.Remove(a);
            await db.SaveChangesAsync();
            storage.Delete(a.StoredName);
            return Results.NoContent();
        });

        return api;
    }
}
