namespace Finanzas.Api;

/// <summary>Opciones del alta inicial, que se llama justo después de registrarse.</summary>
/// <param name="DemoData">Si es true, crea 6 meses de datos de ejemplo para explorar la aplicación.</param>
public record OnboardingInput(bool DemoData);

/// <summary>Confirmación para borrar la cuenta: se exige la contraseña actual.</summary>
public record DeleteAccountRequest(string Password);
