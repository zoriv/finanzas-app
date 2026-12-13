using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Finanzas.Domain;
using Finanzas.Infrastructure;
using Finanzas.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using static Finanzas.Tests.ApiHelpers;

namespace Finanzas.Tests;

/// <summary>Tickets y facturas adjuntos a los movimientos.</summary>
public class AttachmentTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>Cabecera PNG real seguida de relleno: suficiente para la detección por contenido.</summary>
    private static byte[] Png(int size = 200)
    {
        var bytes = new byte[size];
        new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        return bytes;
    }

    private static readonly byte[] Pdf = "%PDF-1.7\n%âãÏÓ\n1 0 obj\n<<>>\nendobj\n"u8.ToArray();

    private static Task<HttpResponseMessage> Upload(HttpClient c, int txId, byte[] content, string fileName, string declaredType = "image/png")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(declaredType);
        return c.PostAsync($"/api/transactions/{txId}/attachments", new MultipartFormDataContent { { file, "file", fileName } });
    }

    private static async Task<int> NewTransaction(HttpClient c)
    {
        var acc = await CreateAccount(c, "Principal");
        var r = await c.PostAsJsonAsync("/api/transactions", new { accountId = acc, type = "Gasto", amount = 23.40m, date = Today, description = "Supermercado" }, Json);
        return await ReadCreatedId(r);
    }

    private int FilesOnDisk() => Directory.Exists(factory.AttachmentsFolder) ? Directory.GetFiles(factory.AttachmentsFolder).Length : 0;

    [Fact]
    public async Task Upload_list_download_and_delete_an_image()
    {
        var c = await factory.CreateUserClientAsync();
        var tx = await NewTransaction(c);
        var content = Png();
        var before = FilesOnDisk();

        var created = await Upload(c, tx, content, "ticket mercadona.png");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var view = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = view.GetProperty("id").GetInt32();
        Assert.Equal("ticket mercadona.png", view.GetProperty("fileName").GetString());
        Assert.Equal("image/png", view.GetProperty("contentType").GetString());
        Assert.Equal(content.Length, view.GetProperty("size").GetInt64());

        var list = await c.GetFromJsonAsync<JsonElement[]>($"/api/transactions/{tx}/attachments");
        Assert.Single(list!);
        // El listado de movimientos cuenta los adjuntos para pintar el clip.
        Assert.Equal(1, (await Transactions(c)).Single(t => t.GetProperty("id").GetInt32() == tx).GetProperty("attachmentCount").GetInt32());

        var file = await c.GetAsync($"/api/attachments/{id}");
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("image/png", file.Content.Headers.ContentType!.MediaType);
        Assert.Equal(content, await file.Content.ReadAsByteArrayAsync());
        Assert.StartsWith("sandbox", file.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Null(file.Content.Headers.ContentDisposition); // las imágenes se ven en el navegador

        var download = await c.GetAsync($"/api/attachments/{id}?download=true");
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition!.DispositionType);

        Assert.Equal(before + 1, FilesOnDisk());
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/attachments/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/attachments/{id}")).StatusCode);
        Assert.Equal(before, FilesOnDisk());
    }

    [Fact]
    public async Task Pdfs_are_always_downloaded_never_rendered_inline()
    {
        var c = await factory.CreateUserClientAsync();
        var tx = await NewTransaction(c);
        var created = await (await Upload(c, tx, Pdf, "factura.pdf", "application/pdf")).Content.ReadFromJsonAsync<JsonElement>();
        var file = await c.GetAsync($"/api/attachments/{created.GetProperty("id").GetInt32()}");
        Assert.Equal("application/pdf", file.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", file.Content.Headers.ContentDisposition!.DispositionType);
    }

    [Fact]
    public async Task The_format_is_checked_by_content_not_by_name_or_declared_type()
    {
        var c = await factory.CreateUserClientAsync();
        var tx = await NewTransaction(c);
        var html = "<html><script>alert(1)</script></html>"u8.ToArray();

        var r = await Upload(c, tx, html, "foto.jpg", "image/jpeg");
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("Formato no admitido", await r.Content.ReadAsStringAsync());

        // Y al revés: un PNG de verdad con nombre y tipo engañosos se guarda como PNG.
        var ok = await (await Upload(c, tx, Png(), "documento.pdf", "application/pdf")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("image/png", ok.GetProperty("contentType").GetString());
    }

    [Fact]
    public async Task Files_over_5_MB_and_empty_uploads_are_rejected()
    {
        var c = await factory.CreateUserClientAsync();
        var tx = await NewTransaction(c);
        var big = await Upload(c, tx, Png((int)AttachmentRules.MaxBytes + 1), "enorme.png");
        Assert.Equal(HttpStatusCode.BadRequest, big.StatusCode);
        Assert.Contains("5 MB", await big.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(c, tx, [], "vacio.png")).StatusCode);
        Assert.Empty((await c.GetFromJsonAsync<JsonElement[]>($"/api/transactions/{tx}/attachments"))!);
    }

    [Fact]
    public async Task Other_users_cannot_see_download_delete_or_add_attachments()
    {
        var owner = await factory.CreateUserClientAsync();
        var tx = await NewTransaction(owner);
        var id = (await (await Upload(owner, tx, Png(), "ticket.png")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var intruder = await factory.CreateUserClientAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/transactions/{tx}/attachments")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/attachments/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.DeleteAsync($"/api/attachments/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(intruder, tx, Png(), "ajeno.png")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/attachments/{id}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/attachments/{id}")).StatusCode);
    }

    [Fact]
    public async Task Deleting_the_movement_deletes_its_files_and_everything_is_audited_and_exported()
    {
        var c = await factory.CreateUserClientAsync();
        var tx = await NewTransaction(c);
        var before = FilesOnDisk();
        await Upload(c, tx, Png(), "../../malicioso<>.png");
        await Upload(c, tx, Pdf, "factura.pdf", "application/pdf");
        Assert.Equal(before + 2, FilesOnDisk());

        var list = await c.GetFromJsonAsync<JsonElement[]>($"/api/transactions/{tx}/attachments");
        Assert.Equal("malicioso.png", list![0].GetProperty("fileName").GetString()); // sin ruta ni caracteres raros

        var export = await c.GetFromJsonAsync<JsonElement>("/api/privacy/export");
        Assert.Equal(2, export.GetProperty("attachments").GetArrayLength());

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/transactions/{tx}")).StatusCode);
        Assert.Equal(before, FilesOnDisk());

        var activity = await c.GetFromJsonAsync<JsonElement>("/api/activity?type=Adjunto");
        var summaries = activity.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("summary").GetString()).ToList();
        Assert.Contains(summaries, s => s!.Contains("malicioso.png"));
        Assert.Equal(4, summaries.Count); // 2 subidas y 2 borrados
    }

    [Fact]
    public async Task Orphan_cleanup_deletes_only_old_files_without_a_record()
    {
        var c = await factory.CreateUserClientAsync();
        var tx = await NewTransaction(c);
        await Upload(c, tx, Png(), "conservar.png");

        var storage = factory.Services.GetRequiredService<AttachmentStorage>();
        Directory.CreateDirectory(storage.Folder);
        var orphanOld = Path.Combine(storage.Folder, Guid.NewGuid().ToString("N") + ".png");
        var orphanNew = Path.Combine(storage.Folder, Guid.NewGuid().ToString("N") + ".png");
        var foreign = Path.Combine(storage.Folder, "no-es-un-adjunto.txt");
        foreach (var f in new[] { orphanOld, orphanNew, foreign }) await File.WriteAllBytesAsync(f, Png());
        File.SetLastWriteTimeUtc(orphanOld, DateTime.UtcNow.AddDays(-1));
        File.SetLastWriteTimeUtc(foreign, DateTime.UtcNow.AddDays(-1));
        var kept = FilesOnDisk() - 3;

        using var scope = factory.Services.CreateScope();
        var deleted = await storage.DeleteOrphansAsync(scope.ServiceProvider.GetRequiredService<FinanzasDbContext>());

        Assert.Equal(1, deleted);
        Assert.False(File.Exists(orphanOld));
        Assert.True(File.Exists(orphanNew));  // demasiado reciente: podría estar guardándose
        Assert.True(File.Exists(foreign));    // no lo creó la aplicación: no se toca
        Assert.Equal(kept + 2, FilesOnDisk());
        File.Delete(orphanNew);
        File.Delete(foreign);
    }
}
