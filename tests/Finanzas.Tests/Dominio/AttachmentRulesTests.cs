using Finanzas.Domain;
using Finanzas.Infrastructure.Services;

namespace Finanzas.Tests;

/// <summary>Detección de formato y saneado de nombres de los adjuntos.</summary>
public class AttachmentRulesTests
{
    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0 }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 }, "image/png")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 2, 3, 4, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0, 0, 0, 0 }, "application/pdf")]
    public void Detects_allowed_formats_by_their_magic_bytes(byte[] header, string expected) =>
        Assert.Equal(expected, AttachmentRules.Detect(header)?.ContentType);

    [Theory]
    [InlineData("<html>")]                 // HTML
    [InlineData("MZ\x90\0")]               // ejecutable de Windows
    [InlineData("RIFF\0\0\0\0WAVE")]       // RIFF que no es WebP (audio)
    [InlineData("GIF89a")]                 // GIF: no admitido
    [InlineData("")]
    public void Rejects_everything_else(string header) =>
        Assert.Null(AttachmentRules.Detect(header.Select(c => (byte)c).ToArray()));

    [Theory]
    [InlineData("ticket.jpg", "ticket.jpg")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"C:\Users\ana\factura luz.pdf", "factura luz.pdf")]
    [InlineData("a<b>c:d|e?f*g\"h.png", "abcdefgh.png")]
    [InlineData("nombre\r\ncon\tcontrol.png", "nombreconcontrol.png")]
    [InlineData("...", "adjunto")]
    [InlineData(null, "adjunto")]
    public void Sanitizes_file_names(string? input, string expected) =>
        Assert.Equal(expected, AttachmentRules.SanitizeFileName(input));

    [Fact]
    public void Long_names_are_cut_to_120_characters_keeping_the_extension()
    {
        var name = AttachmentRules.SanitizeFileName(new string('x', 300) + ".pdf");
        Assert.Equal(120, name.Length);
        Assert.EndsWith(".pdf", name);
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef.png", true)]
    [InlineData("0123456789abcdef0123456789abcdef.exe", false)]
    [InlineData("../123456789abcdef0123456789abcdef.png", false)]
    [InlineData("ticket.png", false)]
    public void Storage_only_accepts_names_it_generated(string name, bool valid) =>
        Assert.Equal(valid, AttachmentStorage.IsValidName(name));
}
