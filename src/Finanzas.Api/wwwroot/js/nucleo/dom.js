// Utilidades de DOM compartidas por todas las vistas.

/** Primer elemento que cumple el selector CSS (dentro de `raiz`, por defecto el documento). */
export const $ = (selector, raiz = document) => raiz.querySelector(selector);

/** Todos los elementos que cumplen el selector, como array (para poder usar map/forEach/filter). */
export const $$ = (selector, raiz = document) => [...raiz.querySelectorAll(selector)];

/**
 * Escapa texto para insertarlo en HTML. Es obligatorio usarlo con cualquier dato del usuario o de la API
 * que se meta en una plantilla con innerHTML: evita la inyección de código (XSS).
 */
export const esc = (valor) =>
  String(valor ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);

/**
 * Lee un formulario como objeto plano. Los campos vacíos pasan a `null`, que es lo que espera la API
 * para los valores opcionales (en lugar de cadenas vacías).
 */
export function datosFormulario(form) {
  const datos = Object.fromEntries(new FormData(form));
  for (const clave of Object.keys(datos)) if (datos[clave] === "") datos[clave] = null;
  return datos;
}

/**
 * Genera las etiquetas <option> de un <select>.
 * @param {Array<{id:number}>} elementos  Elementos con propiedad `id`.
 * @param {(e:any) => string} etiqueta    Texto visible de cada opción.
 * @param {string} [vacia]                Si se indica, añade al principio una opción vacía con este texto.
 */
export function opciones(elementos, etiqueta, vacia) {
  return (vacia !== undefined ? `<option value="">${esc(vacia)}</option>` : "") +
    elementos.map((e) => `<option value="${e.id}">${esc(etiqueta(e))}</option>`).join("");
}

/** Sustituye las opciones de un <select> conservando el valor elegido, si sigue existiendo. */
export function rellenarSelect(select, html) {
  const anterior = select.value;
  select.innerHTML = html;
  if ([...select.options].some((o) => o.value === anterior)) select.value = anterior;
}

/** Bloque de "no hay datos" con estilo uniforme. */
export const vacio = (mensaje) => `<div class="py-8 text-center text-sm text-slate-400">${esc(mensaje)}</div>`;

/** Fecha de hoy en formato yyyy-mm-dd (hora local), para inputs de tipo date. */
export function hoyIso() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}
