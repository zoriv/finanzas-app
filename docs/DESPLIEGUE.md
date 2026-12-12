# Despliegue

Guía paso a paso para poner la aplicación en un servidor. Para el checklist completo, ver
[ROADMAP.md](ROADMAP.md#checklist-de-salida-a-producción).

## Opción A: Docker Compose en un VPS (recomendada)

```bash
git clone https://github.com/zoriv/finanzas-app.git && cd finanzas-app
cp .env.example .env        # edita las contraseñas: MYSQL_ROOT_PASSWORD, MYSQL_PASSWORD
docker compose up -d --build
docker compose logs -f app  # espera a "Now listening on: http://[::]:8080"
```

- La app escucha en `127.0.0.1:8080`: pon delante un proxy inverso con HTTPS (Caddy, Nginx o Traefik).
- phpMyAdmin solo arranca con `docker compose --profile admin up -d` y solo en `127.0.0.1:8081`:
  accede por túnel SSH (`ssh -L 8081:localhost:8081 usuario@servidor`), nunca abierto a internet.

### Ejemplo de Caddy (HTTPS automático)

```
finanzas.midominio.com {
    reverse_proxy 127.0.0.1:8080
}
```

Con un proxy delante, define `ReverseProxy__TrustAllProxies=true` solo si el proxy está en la misma red privada,
para que la app vea la IP real del cliente (lo usa la limitación de peticiones).

## Opción B: sin Docker

```bash
dotnet publish src/Finanzas.Api -c Release -o /opt/finanzas
```

Variables de entorno mínimas:

| Variable | Ejemplo | Para qué |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Activa HSTS, cookies `Secure` y logs JSON. |
| `ConnectionStrings__Finanzas` | `Server=db;Database=finanzas;User=finanzas;Password=…` | Base de datos (usuario propio, nunca `root`). |
| `Database__MigrateOnStartup` | `true` | Aplica las migraciones al arrancar. Alternativa: `database/finanzas.sql`. |
| `DataProtection__KeysPath` | `/var/lib/finanzas/keys` | Claves de cifrado de las cookies; deben persistir entre reinicios. |
| `Recurring__WorkerEnabled` | `true` | Generación automática de recurrentes (por defecto activada). |
| `Recurring__IntervalMinutes` | `60` | Cada cuánto se generan (1–1440). |
| `OpenApi__Enabled` | `false` | Publica `/openapi/v1.json`. Desactivado en producción por defecto. |

## Base de datos

- **Migraciones nuevas**: `dotnet ef migrations script --idempotent -p src/Finanzas.Infrastructure -s src/Finanzas.Api`
  genera un SQL que se puede revisar y ejecutar desde phpMyAdmin.
- **Copias de seguridad**: ver la sección siguiente.

## Copias de seguridad

**Con Docker Compose** ya están incluidas: el servicio `backup` hace un volcado comprimido al arrancar y cada 24 h en
`./backups/finanzas-AAAAMMDD-HHMMSS.sql.gz`, y borra las de más de `BACKUP_DAYS` días (30 por defecto, en `.env`).

```bash
docker compose logs backup                       # «Copia creada: …» cada día
ls -lh backups/
# Restaurar (sobrescribe la base de datos):
gunzip -c backups/finanzas-20261212-030000.sql.gz | docker compose exec -T db mariadb -u root -p"$DB_ROOT_PASSWORD" finanzas
```

**En Windows con XAMPP** (o cualquier MySQL local), `tools/copia-seguridad.ps1` hace lo mismo sin instalar nada:

```powershell
powershell -File tools/copia-seguridad.ps1                         # copia en .\backups, guarda 30 días
powershell -File tools/copia-seguridad.ps1 -Destino D:\Copias -Dias 90
powershell -File tools/copia-seguridad.ps1 -Restaurar .\backups\finanzas-20261212-030000.sql.gz   # pide confirmación
```

Para que sea diaria, prográmala en el Programador de tareas de Windows:

```powershell
$accion = New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -File C:\FinanzasApp\tools\copia-seguridad.ps1'
Register-ScheduledTask -TaskName 'Zoriv - copia de seguridad' -Action $accion -Trigger (New-ScheduledTaskTrigger -Daily -At 3am)
```

En ambos casos la contraseña de MySQL se pasa por la variable `MYSQL_PWD`, nunca en la línea de comandos.

> ⚠️ Una copia en el mismo servidor no protege de que se pierda el servidor. Sincroniza `backups/` con otro sitio
> (rclone a S3 / Backblaze / Google Drive, o un `rsync` a otro equipo) y **prueba a restaurar** de vez en cuando.

## Comprobaciones tras desplegar

```bash
curl -fsS https://finanzas.midominio.com/health/live    # Healthy (la app responde)
curl -fsS https://finanzas.midominio.com/health/ready   # Healthy (la base de datos responde)
curl -sI https://finanzas.midominio.com/ | grep -i content-security-policy
```
