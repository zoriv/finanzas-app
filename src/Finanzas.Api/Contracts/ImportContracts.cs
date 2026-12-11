using Finanzas.Domain.Import;
using Finanzas.Infrastructure.Services;

namespace Finanzas.Api;

/// <summary>Petición de vista previa de una importación.</summary>
/// <param name="AccountId">Cuenta en la que se importarán los movimientos.</param>
/// <param name="Content">Texto completo del CSV (máx. 2 MB).</param>
/// <param name="Options">Opciones de lectura; lo que falte se detecta automáticamente.</param>
public record ImportPreviewRequest(int AccountId, string Content, CsvImportOptions? Options);

/// <summary>Petición de importación definitiva con las filas elegidas en la vista previa.</summary>
public record ImportConfirmRequest(int AccountId, IReadOnlyList<ImportConfirmRow> Rows);
