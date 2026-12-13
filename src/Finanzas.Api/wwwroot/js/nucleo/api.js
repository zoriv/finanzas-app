// Cliente de la API REST. Todas las vistas hablan con el servidor a través de este módulo.
// La sesión va en una cookie HttpOnly que el navegador envía solo: aquí no se gestiona ningún token.

let manejadorNoAutorizado = () => {};

/**
 * Registra qué hacer cuando la API responde 401 (sesión caducada o cerrada en otra pestaña).
 * Lo configura el módulo de acceso para volver a mostrar la pantalla de login.
 */
export function alNoAutorizado(manejador) {
  manejadorNoAutorizado = manejador;
}

/** Error de la API con el código HTTP, para que quien llama pueda distinguir casos si lo necesita. */
export class ErrorApi extends Error {
  constructor(mensaje, estado) {
    super(mensaje);
    this.estado = estado;
  }
}

/**
 * Llama a `/api{ruta}` y devuelve el JSON de la respuesta (o null si es 204 No Content).
 * @param {string} ruta     Ruta relativa a /api, p. ej. "/accounts".
 * @param {object} [opciones] Opciones de fetch; `body` puede ser un objeto (se serializa a JSON) o un FormData
 *   (archivos: se envía tal cual y el navegador pone el Content-Type multipart).
 * @throws {ErrorApi} Con un mensaje en español listo para mostrar al usuario.
 */
export async function api(ruta, opciones = {}) {
  let respuesta;
  try {
    const formulario = opciones.body instanceof FormData;
    respuesta = await fetch(`/api${ruta}`, {
      ...opciones,
      headers: formulario ? opciones.headers : { "Content-Type": "application/json", ...(opciones.headers ?? {}) },
      body: formulario ? opciones.body : opciones.body !== undefined ? JSON.stringify(opciones.body) : undefined,
    });
  } catch {
    // fetch solo lanza excepción si no llega a haber respuesta (sin red, servidor caído). Su mensaje está en inglés.
    throw new ErrorApi("No hay conexión con el servidor. Comprueba tu conexión a internet.", 0);
  }

  if (respuesta.status === 401) {
    manejadorNoAutorizado();
    throw new ErrorApi("Tu sesión ha caducado. Vuelve a iniciar sesión.", 401);
  }
  if (respuesta.status === 429) throw new ErrorApi("Demasiadas peticiones. Espera un momento.", 429);
  if (!respuesta.ok) throw new ErrorApi(await mensajeDeError(respuesta), respuesta.status);

  return respuesta.status === 204 ? null : respuesta.json();
}

/**
 * Extrae un mensaje legible de una respuesta de error. La API devuelve ProblemDetails (RFC 9457):
 * los errores de validación vienen en `errors` y el resto en `title` o `detail`.
 */
export async function mensajeDeError(respuesta) {
  try {
    const problema = await respuesta.json();
    const validacion = Object.values(problema.errors ?? {}).flat().join(" ");
    return validacion || problema.detail || problema.title || `Error ${respuesta.status}`;
  } catch {
    return `Error ${respuesta.status}`;
  }
}
