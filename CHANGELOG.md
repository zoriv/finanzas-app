# Registro de cambios

Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y versionado [SemVer](https://semver.org/lang/es/).

## [1.6.0] — 2026-12-13

### Cambiado
- **Nuevo estilo «Azul corporativo»**, al estilo de una app de banca: azul `#0b3d91`, fondo gris claro, cabecera azul
  con el borde inferior curvo, tarjetas blancas con esquinas suaves y títulos en negrita.
- El resumen del mes del panel se muestra como una tarjeta bancaria azul oscuro, y el acceso como una tarjeta azul
  junto al formulario.

### Añadido
- Accesos rápidos en el panel (Movimientos, Cuentas, Presupuestos, Metas, Informes y Ajustes) con iconos de línea
  dentro de un círculo.
- Botón flotante «+» para ir a añadir un movimiento.
- **Cuentas como tarjetas bancarias**: cada cuenta se muestra en una tarjeta de color según su tipo, con el saldo
  disponible en grande, el saldo inicial y el último uso.
- Los movimientos llevan su icono de línea dentro de un círculo con el color de la categoría.
- **Barra de navegación inferior en el móvil** (Inicio, Movimientos, Cuentas, Informes y Ajustes). En el móvil las
  pestañas de arriba se deslizan en una sola fila y los botones de cada movimiento bajan a una segunda línea.

## [1.5.0] — 2026-12-13

### Añadido
- **Recuperar la contraseña por email**: enlace «¿Has olvidado tu contraseña?» en el acceso, correo con un enlace
  `/#restablecer` y formulario para elegir la nueva. La respuesta es la misma exista o no la cuenta, para no revelar
  qué emails están registrados.
- **Confirmación del email**: correo al registrarse con enlace `/#confirmar`; estado «Confirmado / Sin confirmar» y
  botón para reenviarlo en Ajustes. Solo los emails confirmados pueden recuperar la contraseña.
- Correos en español con la marca Zoriv (HTML y texto). Envío por **SMTP** (`Email:*`) o, en desarrollo, como
  archivos `.eml` en `App_Data/correos`. Los enlaces usan `Email:PublicUrl` (obligatoria en producción) y nunca la
  cabecera Host, para evitar el envenenamiento del enlace de restablecer.
- **Tickets y facturas adjuntos a los movimientos**: botón del clip en cada movimiento (con el número de adjuntos),
  diálogo con miniaturas, subir haciendo clic o arrastrando, descargar y eliminar. JPG, PNG, WebP o PDF de hasta
  5 MB y 10 por movimiento. Endpoints `/api/transactions/{id}/attachments` y `/api/attachments/{id}`.
  - El formato se comprueba por el contenido del archivo, no por el nombre; se guarda con un nombre aleatorio y se
    sirve con `Content-Security-Policy: sandbox`; los PDF se descargan siempre.
  - Al borrar el movimiento se borran sus archivos, y una tarea cada 6 horas elimina los que quedan huérfanos al
    borrar una cuenta o un usuario. Los adjuntos aparecen en el registro de actividad y en la exportación RGPD.
  - Docker: volumen `adjuntos`. Migración `Adjuntos` (tabla `transaction_attachments`).

### Corregido
- La interfaz podía ejecutar JavaScript o CSS antiguos tras un despliegue: los archivos estáticos se sirven ahora con
  `Cache-Control: no-cache` y el service worker revalida siempre (caché `zoriv-interfaz-v2`).
- Los avisos (toast) se ven también encima de los diálogos modales.

## [1.4.0] — 2026-12-12

### Añadido
- **Paginación por cursor de movimientos** (`GET /api/transactions/page`): páginas de 50 con botón «Cargar más»,
  sin repetir ni saltar movimientos aunque se añadan otros mientras se pagina, y un resumen del filtro
  (número de movimientos, ingresos y gastos de todas las páginas).
- **Registro de actividad** (`GET /api/activity` y tarjeta en Ajustes): qué se creó, modificó o borró y cuándo,
  con los campos cambiados («Importe: 10,00 € → 12,50 €»). Marca lo que hacen los procesos automáticos (series
  recurrentes) y resume los cambios masivos (importaciones, datos de ejemplo). Se incluye en la exportación RGPD.
- **Copias de seguridad automáticas**: servicio `backup` en Docker Compose (diaria, 30 días de retención) y
  `tools/copia-seguridad.ps1` para Windows/XAMPP, con restauración.

## [1.3.0] — 2026-12-11

### Añadido
- **Nueva marca: Zoriv.** Logotipo vectorial (color, blanco e icono), favicon e iconos PNG; títulos, OpenAPI
  («Zoriv API») y nombres de las descargas (`zoriv-movimientos.csv`, `zoriv-informe-AAAA.csv`, `zoriv-mis-datos-…json`).
- **App instalable (PWA)**: `manifest.webmanifest`, service worker «primero la red» que nunca guarda `/api/*`,
  botón «Instalar app» y aviso de pérdida de conexión.
- **Modo oscuro** con tres modos (sistema, claro, oscuro) y sin destello al cargar.
- **Verificación en dos pasos** (TOTP) en Ajustes: activar con clave o enlace `otpauth://`, códigos de recuperación,
  regenerarlos y desactivar. El inicio de sesión pide el código cuando hace falta.
- Mensaje en español cuando no hay conexión con el servidor.

### Cambiado
- **Estilo plano tipo 2016** (Material Design / Bootstrap 3): esquinas casi rectas, tarjetas con sombra de elevación,
  botones planos en mayúsculas, pestañas con línea inferior y tipografía Roboto/Segoe. Se controla desde
  `Styles/app.css` (variables `--radius-*` y bloque «Estilo plano»).
- **Iconos de línea en SVG** (`js/componentes/iconos.js`) en lugar de emojis y símbolos Unicode: tipos de cuenta,
  editar, borrar, pausar, archivar, descargar, tema, tipo de movimiento y series recurrentes.

### Corregido
- CI: la comprobación de migraciones pendientes usaba `-c Release`, que en `dotnet ef` significa `--context`.

## [1.2.0] — 2026-12-11

### Añadido
- **Movimientos recurrentes** (`/api/recurring`): series semanales, quincenales, mensuales, trimestrales o anuales,
  con fecha de fin opcional, pausa y reanudación. Una tarea en segundo plano genera los movimientos vencidos cada hora;
  al crear una serie con fecha pasada se generan al momento los atrasados.
- **Reglas de categorización** (`/api/rules`): «contiene», «empieza por» o «es exactamente», con prioridad.
  Se aplican al crear movimientos sin categoría, al importar y bajo demanda (`POST /api/rules/apply`), con prueba en vivo.
- **Importación de extractos CSV** (`/api/import/preview` y `/confirm`): detección de separador, columnas,
  formatos de fecha e importe españoles e internacionales, vista previa editable y detección de duplicados.
- **Informe anual** (`/api/reports/annual` y `annual.csv`): totales, comparación con el año anterior, mejor y peor mes,
  10 mayores gastos y mapa de calor de gasto por categoría y mes.
- **Gasto diario**: gráfico de los últimos 7 días en el resumen y gasto acumulado del mes frente al presupuesto
  total, con proyección a fin de mes (`/api/spending/monthly`).
- **Fecha de último uso** de cada cuenta y tarjeta resumen «Todas las categorías» en presupuestos.
- **Próximos 30 días** de cargos y abonos recurrentes en el resumen.
- **RGPD**: exportación de todos los datos en JSON (`/api/privacy/export`) y borrado de la cuenta con contraseña.
- **Ajustes**: cambio de contraseña.
- **OpenAPI** en `/openapi/v1.json` (solo en desarrollo por defecto; `OpenApi__Enabled=true` para activarlo).
- Datos de ejemplo con 5 series recurrentes y 20 reglas.

### Cambiado
- Los mensajes de error de la API (ProblemDetails) tienen títulos en español.
- La interfaz pasa de un único `app.js` a módulos ES (`wwwroot/js/nucleo`, `componentes`, `vistas`).
- El dominio se organiza en `Entities`, `Enums`, `Models`, `Services`, `Import` y `Reports`; la infraestructura en
  `Persistence` (con una configuración de EF por entidad), `Services` y `Seeding`; los DTO en `Api/Contracts`.
- Los tests se separan en `Dominio/` (unitarios) y `Api/` (integración): de 44 a 137.

### Base de datos
- Migración `RecurrentesYReglas`: tablas `recurring_transactions` y `category_rules`, y columna
  `transactions.RecurringTransactionId` (FK con `ON DELETE SET NULL`). No modifica datos existentes.

## [1.1.0] — 2026-12-11

### Añadido
- Preparación para producción (fase 1 del planning): usuarios con ASP.NET Core Identity y aislamiento de datos por
  usuario, migraciones de EF Core, health checks, cabeceras de seguridad y CSP, limitación de peticiones, Docker,
  docker-compose, CI en GitHub Actions y Dependabot.

## [1.0.0] — 2026-12-11

### Añadido
- Primera versión: cuentas, movimientos, presupuestos, metas y categorías con MySQL/MariaDB e interfaz en Tailwind.
