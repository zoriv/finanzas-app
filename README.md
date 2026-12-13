<p align="center"><img src="src/Finanzas.Api/wwwroot/img/zoriv-logo.svg" alt="Zoriv" width="320"></p>

# Zoriv

[![CI](https://github.com/zoriv/finanzas-app/actions/workflows/ci.yml/badge.svg)](https://github.com/zoriv/finanzas-app/actions/workflows/ci.yml)

Aplicación web de finanzas personales multiusuario hecha en **C# / .NET 10**, con **MySQL/MariaDB** (gestionable con **phpMyAdmin**) e interfaz en **Tailwind CSS**.

**Planning:** [docs/ROADMAP.md](docs/ROADMAP.md) · **Arquitectura:** [docs/ARQUITECTURA.md](docs/ARQUITECTURA.md) · **Despliegue:** [docs/DESPLIEGUE.md](docs/DESPLIEGUE.md) 

> **Marca:** la app se llama **Zoriv**. Los nombres internos (proyectos `Finanzas.*`, base de datos `finanzas`,
> cookie `finanzas.auth`) se mantienen para no romper instalaciones ni sesiones existentes. Logotipo en
> `wwwroot/img/` (SVG en color, blanco e icono) y original en `docs/marca/`. Los PNG se regeneran con
> `tools/generar-iconos.ps1`.

## Funcionalidades

- **App instalable (PWA)**: se instala en el móvil o el escritorio con el icono de Zoriv y abre la interfaz sin conexión (los datos financieros nunca se guardan en caché).
- **Modo oscuro**: claro, oscuro o según el sistema, con el botón ◐ de la cabecera.
- **Verificación en dos pasos**: en Ajustes, con cualquier app de autenticación (TOTP) y 10 códigos de recuperación.
- **Registro de actividad**: en Ajustes, todo lo creado, cambiado o borrado, con el detalle de cada cambio.
- **Recuperar la contraseña por email** y confirmación del email (SMTP; en desarrollo los correos se guardan como `.eml`).
- **Tickets y facturas**: adjunta fotos o PDF a cada movimiento con el botón del clip.
- **Copias de seguridad**: diarias con Docker o con `tools/copia-seguridad.ps1` en Windows. Ver [docs/DESPLIEGUE.md](docs/DESPLIEGUE.md#copias-de-seguridad).

- **Cuentas de usuario**: registro, inicio de sesión con cookie segura y bloqueo tras 5 intentos fallidos. Cada usuario solo ve sus datos.
- **Resumen**: patrimonio neto y su evolución, ingresos frente a gastos, gasto de los últimos 7 días, gasto por categoría, presupuestos, próximos cargos recurrentes y últimos movimientos.
- **Movimientos**: ingresos, gastos y transferencias, con edición, búsqueda, filtros, gráfico de gasto acumulado del mes frente al presupuesto (con proyección a fin de mes) y exportación a CSV (protegida contra inyección de fórmulas).
- **Importar extractos bancarios (CSV)**: detecta separador, columnas y formatos de fecha e importe; vista previa editable, categorías sugeridas y detección de duplicados. Ver [docs/IMPORTAR_CSV.md](docs/IMPORTAR_CSV.md).
- **Movimientos recurrentes**: nómina, alquiler, suscripciones… semanales, quincenales, mensuales, trimestrales o anuales. Se generan solos en segundo plano.
- **Reglas de categorización**: «si la descripción contiene *mercadona* → Supermercado». Se aplican al crear e importar, y a petición sobre los movimientos sin categoría.
- **Informe anual**: totales, comparación con el año anterior, mejor y peor mes, mayores gastos y mapa de calor categoría × mes, descargable en CSV.
- **Ajustes y RGPD**: cambio de contraseña, exportación de todos los datos en JSON y borrado de la cuenta.
- **Cuentas**: corriente, ahorro, efectivo, tarjeta de crédito e inversión, con saldo calculado al momento y fecha de último uso.
- **Presupuestos** mensuales por categoría, con aviso al 80 %, alerta al superarlos y resumen de «todas las categorías».
- **Metas de ahorro**, con cálculo de cuánto ahorrar al mes para llegar a tiempo.
- **Categorías** con color. Al registrarse se crean 9 por defecto y, si se quiere, 6 meses de datos de ejemplo.

## Estructura

```
├─ src/
│  ├─ Finanzas.Domain/           Lógica pura sin dependencias: Entities, Enums, Models, Services, Import, Reports
│  ├─ Finanzas.Infrastructure/   EF Core + MySQL: Persistence (contexto y configuraciones), Services, Seeding
│  │  └─ Migrations/
│  └─ Finanzas.Api/              Minimal APIs + interfaz web
│     ├─ Contracts/              DTO de entrada y salida, un archivo por área
│     ├─ Endpoints/              Un archivo por área (cuentas, movimientos, recurrentes, reglas, importación…)
│     ├─ BackgroundServices/     Generación periódica de movimientos recurrentes
│     ├─ Infrastructure/         Usuario actual, cabeceras de seguridad, errores en español
│     ├─ Styles/app.css          Entrada de Tailwind → wwwroot/css/app.css
│     └─ wwwroot/js/             Módulos ES: nucleo/, componentes/, vistas/ (una por pestaña)
├─ tests/Finanzas.Tests/         Dominio/ (unitarios) y Api/ (integración con MySQL real)
├─ database/finanzas.sql         Script SQL idempotente generado desde las migraciones
├─ docs/                        Planning, arquitectura, despliegue e importación CSV
├─ Dockerfile                    Imagen multi-etapa, usuario sin root
├─ docker-compose.yml            App + MariaDB + phpMyAdmin (opcional)
└─ .github/                      CI (GitHub Actions) y Dependabot
```

## Desarrollo local (Windows + XAMPP)

Requisitos: **.NET SDK 10+**, **Node.js 20+** y **XAMPP** (MariaDB y phpMyAdmin).

1. Arranca **Apache** y **MySQL** en el panel de XAMPP. phpMyAdmin queda en <http://localhost/phpmyadmin>.
2. Ejecuta la app:

   ```powershell
   dotnet run --project src/Finanzas.Api --urls http://localhost:5080
   ```

3. Abre <http://localhost:5080> y crea una cuenta.

En desarrollo la app aplica las migraciones al arrancar y crea la base de datos `finanzas`. El CSS de Tailwind se compila solo al compilar el proyecto (la primera vez ejecuta `npm ci`). Para editar estilos con recarga, usa `npm run watch:css`.

La conexión de desarrollo está en `src/Finanzas.Api/appsettings.Development.json` (`root` sin contraseña, el valor por defecto de XAMPP). **Solo vale para tu PC**: ese archivo no se usa en producción.

## Tests

```powershell
dotnet test
```

44 tests: lógica financiera, validaciones, autenticación, aislamiento entre usuarios, health checks, cabeceras de seguridad y exportación CSV. Los de integración crean una base de datos temporal `finanzas_test_xxxx` con las migraciones y la borran al terminar. Para usar otro servidor, define `FINANZAS_TEST_MYSQL`.

## Despliegue en producción

Antes de nada, repasa la **checklist** de [docs/ROADMAP.md](docs/ROADMAP.md#checklist-de-salida-a-producción).

### Con Docker Compose (recomendado)

```bash
cp .env.example .env        # edita las contraseñas
docker compose up -d --build
```

- La app queda en `127.0.0.1:8080`. Pon delante un proxy inverso con HTTPS, por ejemplo Caddy: `finanzas.tudominio.com { reverse_proxy 127.0.0.1:8080 }`.
- La base de datos usa un usuario propio (`finanzas`), no `root`.
- Las migraciones se aplican al arrancar (`Database__MigrateOnStartup=true`).
- phpMyAdmin solo arranca si lo pides (`docker compose --profile admin up -d`) y escucha en `127.0.0.1:8081`. Accede por túnel SSH, nunca abierto a internet.

### Sin Docker

```powershell
dotnet publish src/Finanzas.Api -c Release -o ./publish
```

Variables de entorno necesarias:

| Variable | Ejemplo | Descripción |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Activa HSTS, cookies solo HTTPS y logs JSON |
| `ConnectionStrings__Finanzas` | `Server=...;Database=finanzas;User=finanzas;Password=...` | Conexión a MySQL/MariaDB |
| `Database__ServerVersion` | `8.0.36-mysql` o `11.4.0-mariadb` | Versión del servidor de base de datos |
| `Database__MigrateOnStartup` | `false` | Si es `false`, aplica antes el script SQL |
| `DataProtection__KeysPath` | `/var/finanzas/keys` | Carpeta persistente para las claves de sesión |
| `ReverseProxy__TrustAllProxies` | `true` | Solo si la app no es accesible directamente desde internet |
| `RateLimiting__AuthPerMinute` | `10` | Intentos de login/registro por IP y minuto |

Para aplicar las migraciones a mano, genera el script con `dotnet ef migrations script --idempotent` o importa `database/finanzas.sql` desde phpMyAdmin.

## Seguridad

- Identity con contraseñas fuertes, bloqueo por intentos y cookies `HttpOnly` + `SameSite=Strict` (+ `Secure` en producción).
- Aislamiento por usuario con filtros globales de EF Core: cualquier consulta queda limitada al usuario de la sesión, y el propietario se asigna y protege al guardar.
- Cabeceras: Content-Security-Policy sin recursos externos, HSTS, X-Frame-Options, X-Content-Type-Options, Referrer-Policy y Permissions-Policy.
- Rate limiting en autenticación (por IP) y en la API (por usuario).
- Sin credenciales en el repositorio; los secretos van por variables de entorno.
- Imagen Docker sin root; Dependabot vigila las dependencias.

## API

Todas las rutas `/api/*` (salvo `/api/auth/*`) requieren sesión iniciada.

| Método | Ruta | Descripción |
|---|---|---|
| POST | `/api/auth/register` | Crear cuenta `{ email, password }` |
| POST | `/api/auth/login?useCookies=true` | Iniciar sesión |
| POST | `/api/auth/logout` | Cerrar sesión |
| GET | `/api/me` | Usuario actual |
| POST | `/api/onboarding` | Categorías por defecto y datos de ejemplo opcionales `{ demoData }` |
| GET | `/api/dashboard?year=&month=` | Datos del panel |
| GET/POST | `/api/accounts` · PUT/DELETE `/api/accounts/{id}` | Cuentas |
| GET/POST | `/api/categories` · DELETE `/api/categories/{id}` | Categorías |
| GET/POST | `/api/transactions` · PUT/DELETE `/api/transactions/{id}` | Movimientos (filtros `from`, `to`, `accountId`, `categoryId`, `q`) |
| GET | `/api/transactions/export.csv` | Exportar CSV |
| GET/POST | `/api/budgets` · POST `/api/budgets/copy-previous` · DELETE `/api/budgets/{id}` | Presupuestos |
| GET/POST | `/api/goals` · POST `/api/goals/{id}/contribute` · DELETE `/api/goals/{id}` | Metas |
| GET | `/health/live`, `/health/ready` | Health checks (sin sesión) |
