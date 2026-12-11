using Finanzas.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Finanzas.Infrastructure;

/// <summary>Registro de los servicios de infraestructura en el contenedor de dependencias.</summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registra los servicios de aplicación. Todos son <c>Scoped</c> (uno por petición), igual que el
    /// <see cref="FinanzasDbContext"/> que usan, para que compartan la misma unidad de trabajo.
    /// </summary>
    /// <remarks>El DbContext no se registra aquí, porque su proveedor y cadena de conexión dependen del host.</remarks>
    public static IServiceCollection AddFinanzasServices(this IServiceCollection services)
    {
        services.AddScoped<RecurringTransactionService>();
        services.AddScoped<CategorizationService>();
        services.AddScoped<TransactionImportService>();
        services.AddScoped<UserDataExporter>();
        return services;
    }
}
