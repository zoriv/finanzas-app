using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using Finanzas.Api.Email;

namespace Finanzas.Tests;

/// <summary>Correos de Identity: confirmar el email y recuperar la contraseña.</summary>
public class EmailAndPasswordResetTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>Parámetros del enlace a la interfaz (<c>https://zoriv.test/#ruta?…</c>) que lleva el correo.</summary>
    private static System.Collections.Specialized.NameValueCollection LinkQuery(EmailMessage mail, string route)
    {
        var match = Regex.Match(mail.Text, $@"https://zoriv\.test/#{route}\?(\S+)");
        Assert.True(match.Success, $"El correo no tiene un enlace a #{route}: {mail.Text}");
        return HttpUtility.ParseQueryString(match.Groups[1].Value);
    }

    /// <summary>Confirma el email del usuario con el enlace del último correo de confirmación.</summary>
    private async Task ConfirmAsync(HttpClient c, string email)
    {
        var mail = factory.Outbox.LastTo(email);
        Assert.NotNull(mail);
        var q = LinkQuery(mail, "confirmar");
        var r = await c.GetAsync($"/api/auth/confirmEmail?userId={Uri.EscapeDataString(q["userId"]!)}&code={Uri.EscapeDataString(q["code"]!)}");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    [Fact]
    public async Task Registering_sends_a_spanish_confirmation_link_to_the_interface_that_confirms_the_email()
    {
        var (c, email, _) = await factory.CreateUserAsync();

        var mail = factory.Outbox.LastTo(email);
        Assert.NotNull(mail);
        Assert.Equal("Confirma tu email en Zoriv", mail.Subject);
        // El enlace va a la interfaz (/#confirmar), no al endpoint de Identity que responde en inglés.
        Assert.DoesNotContain("/api/auth/confirmEmail", mail.Text);

        var before = await c.GetFromJsonAsync<JsonElement>("/api/auth/manage/info");
        Assert.False(before.GetProperty("isEmailConfirmed").GetBoolean());
        await ConfirmAsync(c, email);
        var after = await c.GetFromJsonAsync<JsonElement>("/api/auth/manage/info");
        Assert.True(after.GetProperty("isEmailConfirmed").GetBoolean());
    }

    [Fact]
    public async Task Password_can_be_reset_with_the_code_from_the_email()
    {
        var (c, email, oldPassword) = await factory.CreateUserAsync();
        await ConfirmAsync(c, email);

        var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.PostAsJsonAsync("/api/auth/forgotPassword", new { email })).StatusCode);
        var mail = factory.Outbox.LastTo(email);
        Assert.NotNull(mail);
        Assert.Equal("Restablece tu contraseña de Zoriv", mail.Subject);
        var code = LinkQuery(mail, "restablecer")["code"];
        Assert.False(string.IsNullOrEmpty(code));
        Assert.DoesNotContain(email, mail.Text.Split('\n').First(l => l.Contains("#restablecer"))); // el email no va en la URL

        const string newPassword = "Nueva-Clave-2026!";
        var reset = await anonymous.PostAsJsonAsync("/api/auth/resetPassword", new { email, resetCode = code, newPassword });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = newPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = oldPassword })).StatusCode);

        // El código solo sirve una vez: al cambiar la contraseña cambia el sello de seguridad.
        var again = await anonymous.PostAsJsonAsync("/api/auth/resetPassword", new { email, resetCode = code, newPassword = "Otra-Clave-2026!" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Contains("InvalidToken", await again.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Forgot_password_reveals_nothing_and_sends_nothing_for_unknown_or_unconfirmed_emails()
    {
        var (_, unconfirmed, _) = await factory.CreateUserAsync();
        var sentBefore = factory.Outbox.LastTo(unconfirmed);
        var anonymous = factory.CreateClient();

        var unknown = await anonymous.PostAsJsonAsync("/api/auth/forgotPassword", new { email = "nadie@finanzas.test" });
        var notConfirmed = await anonymous.PostAsJsonAsync("/api/auth/forgotPassword", new { email = unconfirmed });

        // Misma respuesta en ambos casos: no se puede averiguar qué emails tienen cuenta.
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.OK, notConfirmed.StatusCode);
        Assert.Null(factory.Outbox.LastTo("nadie@finanzas.test"));
        Assert.Same(sentBefore, factory.Outbox.LastTo(unconfirmed)); // solo el de confirmación del registro
    }

    [Fact]
    public async Task Confirmation_email_can_be_requested_again()
    {
        var (c, email, _) = await factory.CreateUserAsync();
        var first = factory.Outbox.LastTo(email);
        var r = await c.PostAsJsonAsync("/api/auth/resendConfirmationEmail", new { email });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.NotSame(first, factory.Outbox.LastTo(email));
        await ConfirmAsync(c, email);
    }

    [Fact]
    public void Email_templates_escape_the_link_in_html_and_keep_a_plain_text_version()
    {
        var mail = EmailTemplates.PasswordReset("a@b.test", "https://zoriv.test/#restablecer?code=a&x=\"<script>");
        Assert.Contains("code=a&amp;x=&quot;&lt;script&gt;", mail.Html);
        Assert.DoesNotContain("<script>", mail.Html);
        Assert.Contains("https://zoriv.test/#restablecer?code=a&x=\"<script>", mail.Text);
    }
}
