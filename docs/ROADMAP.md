# Planning hacia producción — Finanzas

Estado de partida (v0.1): aplicación de un solo usuario, sin login, base de datos creada con `EnsureCreated`, credenciales de XAMPP en `appsettings.json` y Tailwind cargado desde CDN. Funciona en local, pero **no es apta para producción**.

Leyenda: ✅ hecho · 🔜 siguiente · ⬜ pendiente

---

## Fase 1 — Imprescindible para producción (v1.0) ✅

| # | Tarea | Por qué |
|---|---|---|
| 1.1 | ✅ **Usuarios y login** (ASP.NET Core Identity, cookies seguras) | Sin login, cualquiera que llegue a la URL ve y borra los datos. |
| 1.2 | ✅ **Datos aislados por usuario** (filtros globales en EF Core + `UserId` en cada tabla) | Cada persona ve solo sus cuentas y movimientos. |
| 1.3 | ✅ **Migraciones de EF Core** en lugar de `EnsureCreated` | Permiten cambiar el esquema sin perder datos. |
| 1.4 | ✅ **Configuración por entorno**: sin credenciales en el repositorio; producción por variables de entorno | Las contraseñas no deben estar en git. |
| 1.5 | ✅ **Cabeceras de seguridad** (CSP, HSTS, X-Frame-Options…), HTTPS y forwarded headers | Protege frente a XSS, clickjacking y downgrade a HTTP. |
| 1.6 | ✅ **Rate limiting** en login/registro y en la API | Frena ataques de fuerza bruta y abuso. |
| 1.7 | ✅ **Health checks** (`/health/live`, `/health/ready` con comprobación de MySQL) | El orquestador o balanceador sabe si la app está sana. |
| 1.8 | ✅ **Logs estructurados en JSON** en producción | Se pueden buscar y analizar en cualquier plataforma de logs. |
| 1.9 | ✅ **Tailwind compilado** (CLI) en lugar de CDN | El CDN de navegador no es para producción: es lento y rompe la CSP. |
| 1.10 | ✅ **Docker**: imagen multi-etapa sin root + `docker-compose` con MariaDB y phpMyAdmin | Despliegue reproducible en cualquier servidor. |
| 1.11 | ✅ **CI en GitHub Actions**: compilación, tests contra MariaDB y build de la imagen Docker | Nada llega a `main` sin pasar los tests. |
| 1.12 | ✅ **Dependabot** para NuGet, npm, Docker y Actions | Avisos automáticos de dependencias con vulnerabilidades. |
| 1.13 | ✅ **Onboarding**: categorías por defecto y datos de ejemplo opcionales al registrarse | Una cuenta nueva no empieza vacía. |

## Fase 2 — Calidad y operación (v1.1) 🔜

| # | Tarea | Notas |
|---|---|---|
| 2.1 | ✅ Confirmación de email y recuperación de contraseña | v1.5. SMTP configurable (`Email:*`); en desarrollo los correos se guardan como `.eml` en `App_Data/correos`. |
| 2.2 | ✅ Autenticación en dos pasos (TOTP) | En Ajustes, con códigos de recuperación (v1.3). |
| 2.3 | ✅ Copias de seguridad automáticas de MySQL | Servicio `backup` de Docker Compose y `tools/copia-seguridad.ps1` (v1.4). Falta sacarlas del servidor. |
| 2.4 | ⬜ Monitorización y alertas | OpenTelemetry → Grafana / Application Insights; alertas de errores 5xx y latencia. |
| 2.5 | ✅ Paginación real en movimientos (cursor) | `GET /api/transactions/page` y botón «Cargar más» (v1.4). |
| 2.6 | ⬜ Tests end-to-end de la interfaz con Playwright | Cubrir login, alta de movimiento y presupuestos. |
| 2.7 | ⬜ Validación con FluentValidation y mensajes por campo | Mejora los errores en los formularios. |
| 2.8 | ✅ Documentación OpenAPI (`/openapi/v1.json`) + Scalar | Para integraciones y para el equipo. |

## Fase 3 — Funcionalidad (v1.2) 🚧

| # | Tarea |
|---|---|
| 3.1 | ✅ Importar extractos bancarios en CSV (OFX / Norma 43 pendientes) con detección de duplicados |
| 3.2 | ✅ Movimientos recurrentes (alquiler, nómina, suscripciones) generados automáticamente |
| 3.3 | ✅ Reglas de categorización automática por descripción |
| 3.4 | ⬜ Varias monedas con tipos de cambio diarios |
| 3.5 | ✅ Adjuntar tickets y facturas a los movimientos (v1.5: en disco o volumen Docker; S3 / Azure Blob, más adelante) |
| 3.6 | ✅ Informe anual con exportación CSV (PDF pendiente) |
| 3.7 | ✅ Modo oscuro e interfaz instalable (PWA) |

## Fase 4 — Escala y cumplimiento (v2.0)

| # | Tarea |
|---|---|
| 4.1 | ✅ RGPD: exportar todos mis datos y borrar mi cuenta |
| 4.2 | ⬜ Cuentas compartidas (pareja o familia) con permisos |
| 4.3 | ⬜ Caché de agregados del panel y réplicas de lectura de MySQL |
| 4.4 | ✅ Auditoría de cambios (quién modificó qué y cuándo): registro de actividad en Ajustes |
| 4.5 | ⬜ Pruebas de carga (k6) y de penetración antes de abrir al público |

---

## Checklist de salida a producción

Antes del primer despliegue real:

- [ ] Servidor o plataforma elegidos (VPS con Docker, Azure App Service, AWS ECS, Railway…)
- [ ] Dominio y certificado HTTPS (Let's Encrypt o el de la plataforma)
- [ ] MySQL/MariaDB gestionado o en contenedor con volumen persistente y copias de seguridad
- [ ] Usuario de base de datos propio con permisos mínimos (**nunca `root`**)
- [ ] Variables de entorno definidas (ver `.env.example`): `ConnectionStrings__Finanzas`, `ASPNETCORE_ENVIRONMENT=Production`
- [ ] Migraciones aplicadas con el script idempotente (`dotnet ef migrations script --idempotent`) o con `Database__MigrateOnStartup=true`
- [ ] phpMyAdmin **no expuesto a internet** (solo por VPN o túnel SSH, o desactivado)
- [ ] Protección de datos de ASP.NET persistida (volumen `/home/app/.aspnet/DataProtection-Keys`) para que las sesiones sobrevivan a reinicios
- [ ] Alertas y monitorización configuradas (fase 2.4)
- [ ] Prueba de restauración de una copia de seguridad

## Arquitectura

```
Navegador ──HTTPS──► Proxy inverso (Nginx / Caddy / plataforma)
                          │
                          ▼
                 Finanzas.Api (contenedor .NET 10, usuario sin root)
                   ├─ /            interfaz estática (Tailwind compilado)
                   ├─ /api/auth/*  Identity (cookies HttpOnly, SameSite=Strict)
                   ├─ /api/*       Minimal APIs (requiere sesión)
                   └─ /health/*    health checks
                          │
                          ▼
                 MySQL / MariaDB  ◄── phpMyAdmin (solo red interna)
```
