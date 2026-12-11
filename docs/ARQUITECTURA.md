# Arquitectura

La aplicación sigue una arquitectura en capas sencilla: la lógica de negocio no depende de la base de datos ni de la web,
y por eso se puede probar con tests unitarios rápidos.

```
┌───────────────────────────── Navegador ─────────────────────────────┐
│ index.html + Tailwind + módulos ES (wwwroot/js)                     │
│   main.js → nucleo/ (api, estado, navegación) → vistas/ (1 por tab) │
└───────────────┬─────────────────────────────────────────────────────┘
                │ JSON sobre HTTPS · cookie de sesión HttpOnly
┌───────────────▼──────────── Finanzas.Api ───────────────────────────┐
│ Program.cs        composición: seguridad, Identity, límites, rutas  │
│ Endpoints/        Minimal APIs, un archivo por área                 │
│ Contracts/        DTO de entrada/salida                             │
│ BackgroundServices/RecurringTransactionWorker (cada hora)           │
└───────────────┬─────────────────────────────────────────────────────┘
┌───────────────▼──────── Finanzas.Infrastructure ────────────────────┐
│ Persistence/      FinanzasDbContext + filtros por usuario           │
│   Configurations/ mapeo EF por entidad (tablas, índices, FK)        │
│ Services/         recurrentes, categorización, importación, RGPD    │
│ Seeding/          categorías por defecto y datos de ejemplo         │
│ Migrations/       esquema versionado                                │
└───────────────┬─────────────────────────────────────────────────────┘
┌───────────────▼─────────── Finanzas.Domain (sin dependencias) ──────┐
│ Entities/ Enums/ Models/                                            │
│ Services/  FinanceCalculator, RecurrenceSchedule, CategoryRuleMatcher│
│            DailySpending, TextNormalizer, TransactionValidator      │
│ Import/    BankCsvParser, CsvLineSplitter, AmountParser, Duplicates │
│ Reports/   AnnualReportBuilder                                      │
└─────────────────────────────────────────────────────────────────────┘
                │
          MySQL / MariaDB  (phpMyAdmin para administrarla)
```

## Decisiones principales

| Decisión | Motivo |
|---|---|
| **Minimal APIs** en lugar de controladores | Menos código por endpoint; cada área cabe en un archivo legible. |
| **Filtros globales por usuario** en el `DbContext` | Imposible olvidar el `WHERE UserId = …` en una consulta nueva. El propietario se asigna en `SaveChanges`. |
| **Lógica en el dominio, sin EF** | `FinanceCalculator`, `RecurrenceSchedule`, el parser de CSV y el informe anual se prueban con datos en memoria. |
| **Cálculo de saldos en memoria** | Para uso personal (miles de movimientos) es más simple y rápido que agregados en SQL. Ver ROADMAP 4.3 si hubiera que escalar. |
| **Token de concurrencia en `NextDate`** | Varias instancias pueden ejecutar la tarea de recurrentes a la vez sin duplicar movimientos. |
| **Importación en dos pasos** | La vista previa no guarda nada; la confirmación vuelve a comprobar duplicados. |
| **Sin framework de frontend** | Módulos ES nativos, sin empaquetador: cero dependencias en el navegador y una CSP estricta. |
| **Errores como ProblemDetails en español** | Un único formato de error que la interfaz muestra tal cual. |

## Flujo de un movimiento recurrente

1. El usuario crea una serie (`POST /api/recurring`). `NextDate` = fecha de inicio.
2. `RecurringTransactionWorker` llama cada hora a `RecurringTransactionService.GenerateDueAsync(hoy, allUsers: true)`.
3. Para cada serie activa con `NextDate <= hoy`, `RecurrenceSchedule.DueDates` calcula las fechas pendientes
   (máx. 400 por ejecución) respetando el día ancla (31 → 28/29/30 en meses cortos → 31).
4. Se crean los movimientos con `RecurringTransactionId` y se avanza `NextDate`. Si supera `EndDate`, la serie se desactiva.
5. Si otra instancia ya procesó la serie, salta `DbUpdateConcurrencyException` y se descarta lo de esa serie.

## Flujo de una importación CSV

1. El navegador lee el archivo (UTF-8, o Windows-1252 si hay caracteres extraños) y envía el texto.
2. `BankCsvParser` detecta el separador y las columnas, y convierte fechas e importes.
3. `TransactionImportService.PreviewAsync` sugiere categoría con las reglas y marca duplicados con `DuplicateDetector`.
4. El usuario revisa y confirma; `ConfirmAsync` vuelve a comprobar duplicados y guarda.

## Tests

- `tests/Finanzas.Tests/Dominio`: unitarios, sin base de datos.
- `tests/Finanzas.Tests/Api`: integración con `WebApplicationFactory` contra una base de datos MySQL temporal
  creada con las migraciones (una por clase de test) y borrada al terminar.
