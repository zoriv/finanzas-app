# Política de seguridad

## Versiones con soporte

Solo la última versión publicada en la rama `main` recibe correcciones de seguridad.

## Cómo informar de una vulnerabilidad

**No abras un issue público.** Usa el aviso privado de GitHub:
pestaña **Security → Report a vulnerability** del repositorio.

Incluye, si puedes:
- qué parte se ve afectada (endpoint, pantalla, dependencia);
- pasos para reproducirlo;
- impacto estimado (lectura de datos de otro usuario, ejecución de código, denegación de servicio…).

Responderemos en un máximo de 7 días y publicaremos la corrección junto con un aviso cuando esté desplegada.

## Medidas de seguridad de la aplicación

| Riesgo | Medida |
|---|---|
| Acceso a datos de otro usuario | Filtros globales de EF Core por `UserId` en todas las entidades; el propietario lo asigna el servidor, nunca el cliente. Cubierto por tests de aislamiento. |
| Robo de sesión | Cookie `HttpOnly`, `SameSite=Strict` y `Secure` fuera de desarrollo. |
| Fuerza bruta | Bloqueo tras 5 intentos fallidos durante 15 min y límite de 10 peticiones/min por IP en `/api/auth`. |
| XSS | CSP sin scripts externos ni `inline`; todo dato del usuario se escapa antes de insertarlo en el HTML. |
| Clickjacking | `frame-ancestors 'none'` y `X-Frame-Options: DENY`. |
| Inyección de fórmulas en CSV | Los valores que empiezan por `= + - @` se prefijan con `'` en todas las exportaciones. |
| Inyección SQL | Solo consultas parametrizadas de EF Core; `LIKE` con comodines escapados. |
| Borrado accidental o malicioso de la cuenta | Exige la contraseña actual. |
| Datos personales en logs | Los logs registran identificadores, nunca emails ni importes. |
| Dependencias vulnerables | Dependabot semanal; `MySqlConnector` fijado a una versión sin avisos conocidos. |
