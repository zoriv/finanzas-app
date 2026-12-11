using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Finanzas.Tests;

/// <summary>Verificación en dos pasos y archivos de la aplicación instalable (marca Zoriv, PWA).</summary>
public class TwoFactorAndAppTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<JsonElement> TwoFactor(HttpClient c, object body)
    {
        var res = await c.PostAsJsonAsync("/api/auth/manage/2fa", body);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return await res.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Two_factor_can_be_enabled_and_is_then_required_to_log_in()
    {
        var (c, email, password) = await factory.CreateUserAsync();

        var setup = await TwoFactor(c, new { resetSharedKey = true });
        Assert.False(setup.GetProperty("isTwoFactorEnabled").GetBoolean());
        var key = setup.GetProperty("sharedKey").GetString()!;

        // Un código incorrecto no lo activa.
        var bad = await c.PostAsJsonAsync("/api/auth/manage/2fa", new { enable = true, twoFactorCode = "000000" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var enabled = await TwoFactor(c, new { enable = true, twoFactorCode = Totp.Code(key) });
        Assert.True(enabled.GetProperty("isTwoFactorEnabled").GetBoolean());
        var recovery = enabled.GetProperty("recoveryCodes").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Assert.Equal(10, recovery.Length);

        // Solo con la contraseña ya no basta: Identity responde 401 con el detalle que usa la interfaz.
        var anon = factory.CreateClient();
        var withoutCode = await anon.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password });
        Assert.Equal(HttpStatusCode.Unauthorized, withoutCode.StatusCode);
        Assert.Equal("RequiresTwoFactor", (await withoutCode.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());

        var withCode = await anon.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password, twoFactorCode = Totp.Code(key) });
        Assert.Equal(HttpStatusCode.OK, withCode.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/api/accounts")).StatusCode);

        // Un código de recuperación también sirve (una sola vez).
        var other = factory.CreateClient();
        var withRecovery = await other.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password, twoFactorRecoveryCode = recovery[0] });
        Assert.Equal(HttpStatusCode.OK, withRecovery.StatusCode);
        Assert.Equal(9, (await TwoFactor(c, new { })).GetProperty("recoveryCodesLeft").GetInt32());

        // Desactivarla vuelve a permitir entrar solo con la contraseña.
        await TwoFactor(c, new { enable = false });
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password })).StatusCode);
    }

    [Theory]
    [InlineData("/manifest.webmanifest", "application/manifest+json")]
    [InlineData("/sw.js", "text/javascript")]
    [InlineData("/img/zoriv-logo-blanco.svg", "image/svg+xml")]
    [InlineData("/img/zoriv-icono.svg", "image/svg+xml")]
    [InlineData("/img/zoriv-192.png", "image/png")]
    [InlineData("/img/zoriv-maskable-512.png", "image/png")]
    [InlineData("/js/tema-inicial.js", "text/javascript")]
    public async Task App_files_are_served_with_the_right_type(string path, string mediaType)
    {
        var res = await factory.CreateClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(mediaType, res.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Page_uses_the_zoriv_brand_and_manifest_is_valid()
    {
        var html = await factory.CreateClient().GetStringAsync("/");
        Assert.Contains("<title>Zoriv", html);
        Assert.Contains("manifest.webmanifest", html);

        var manifest = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/manifest.webmanifest");
        Assert.Equal("Zoriv", manifest.GetProperty("short_name").GetString());
        Assert.Contains(manifest.GetProperty("icons").EnumerateArray(), i => i.TryGetProperty("purpose", out var p) && p.GetString() == "maskable");
    }
}
