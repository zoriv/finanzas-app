# Finanzas

Aplicación web de finanzas personales hecha en **C# / .NET 10**, con base de datos **MySQL/MariaDB** (gestionable con **phpMyAdmin**) e interfaz en **Tailwind CSS**.

## Funcionalidades

- **Resumen**: patrimonio neto, evolución de los últimos 6 meses, ingresos frente a gastos, gasto por categoría (donut), presupuestos y últimos movimientos.
- **Movimientos**: ingresos, gastos y transferencias entre cuentas, con edición, búsqueda, filtros y exportación a CSV.
- **Cuentas**: corriente, ahorro, efectivo, tarjeta de crédito e inversión, con saldo calculado al momento; se pueden archivar.
- **Presupuestos** mensuales por categoría, con aviso al llegar al 80 % y alerta al superarlo; se pueden copiar del mes anterior.
- **Metas de ahorro**: progreso, aportaciones y retiradas, y cuánto hay que ahorrar al mes para llegar a la fecha límite.
- **Categorías** de ingreso y de gasto, con color.

## Estructura

```
Finanzas.slnx
├─ src/
│  ├─ Finanzas.Domain/          Entidades y lógica financiera pura (sin dependencias)
│  ├─ Finanzas.Infrastructure/  EF Core + MySQL (Pomelo) y datos de ejemplo
│  └─ Finanzas.Api/             API REST (Minimal APIs) + interfaz web en wwwroot/
├─ tests/Finanzas.Tests/        Tests unitarios y de integración (xUnit)
└─ database/finanzas.sql        Esquema para importar en phpMyAdmin
```

## Requisitos

- .NET SDK 10 o superior
- MySQL o MariaDB (por ejemplo, el de **XAMPP**) en `localhost:3306`

## Puesta en marcha con XAMPP

1. Abre el panel de XAMPP y arranca **Apache** y **MySQL**.
2. phpMyAdmin queda disponible en <http://localhost/phpmyadmin>.
3. Ejecuta la app:

   ```powershell
   dotnet run --project src/Finanzas.Api --urls http://localhost:5080
   ```

4. Abre <http://localhost:5080>.

En el primer arranque la app crea la base de datos `finanzas` y la rellena con 6 meses de datos de ejemplo. Para empezar con la base vacía, pon `"SeedDemoData": false` en `src/Finanzas.Api/appsettings.json`.

Si prefieres crear las tablas a mano, importa `database/finanzas.sql` desde la pestaña **Importar** de phpMyAdmin.

### Conexión

La cadena de conexión está en `src/Finanzas.Api/appsettings.json`:

```json
"ConnectionStrings": {
  "Finanzas": "Server=localhost;Port=3306;Database=finanzas;User=root;Password=;"
}
```

Esa es la configuración por defecto de XAMPP (`root` sin contraseña), válida **solo para desarrollo local**. En cualquier otro entorno, crea un usuario MySQL propio y pasa la cadena por variable de entorno:

```powershell
$env:ConnectionStrings__Finanzas = "Server=...;Database=finanzas;User=finanzas;Password=..."
```

## Tests

```powershell
dotnet test
```

Los tests de integración crean una base de datos temporal `finanzas_test_xxxx` en el MySQL local y la borran al terminar. Para usar otro servidor, define `FINANZAS_TEST_MYSQL` (por ejemplo `Server=localhost;Port=3306;User=root;Password=;`).

## API

| Método | Ruta | Descripción |
|---|---|---|
| GET | `/api/dashboard?year=&month=` | Datos del panel de resumen |
| GET/POST | `/api/accounts` | Listar / crear cuentas |
| PUT/DELETE | `/api/accounts/{id}` | Editar / eliminar cuenta |
| GET/POST | `/api/categories` | Listar / crear categorías |
| DELETE | `/api/categories/{id}` | Eliminar categoría |
| GET/POST | `/api/transactions` | Listar (filtros `from`, `to`, `accountId`, `categoryId`, `q`) / crear |
| PUT/DELETE | `/api/transactions/{id}` | Editar / eliminar movimiento |
| GET | `/api/transactions/export.csv` | Exportar a CSV (mismos filtros) |
| GET/POST | `/api/budgets` | Uso de presupuestos del mes / crear o actualizar |
| POST | `/api/budgets/copy-previous` | Copiar presupuestos del mes anterior |
| DELETE | `/api/budgets/{id}` | Eliminar presupuesto |
| GET/POST | `/api/goals` | Listar / crear metas |
| POST | `/api/goals/{id}/contribute` | Aportar (importe positivo) o retirar (negativo) |
| DELETE | `/api/goals/{id}` | Eliminar meta |

> La interfaz carga Tailwind desde su CDN, que compila las clases en el navegador. Es cómodo para desarrollo; para producción conviene generar el CSS con la CLI de Tailwind.
