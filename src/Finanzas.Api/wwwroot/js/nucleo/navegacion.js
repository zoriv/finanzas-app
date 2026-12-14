// Navegación entre vistas (pestañas) y recarga de datos.
// Cada vista se registra con una función `cargar`; este módulo no importa las vistas,
// así se evitan dependencias circulares (las vistas sí importan `refrescar`).
import { api } from "./api.js";
import { $, $$ } from "./dom.js";
import { estado } from "./estado.js";
import { nombreMes } from "./formato.js";
import { protegido } from "./notificaciones.js";

/** @type {Record<string, () => Promise<void>>} */
const cargadores = {};

/** Registra la función que pinta una vista. `nombre` coincide con data-view y con el id `view-{nombre}`. */
export function registrarVista(nombre, cargar) {
  cargadores[nombre] = cargar;
}

/** Cambia de pestaña, actualiza el estado visual y carga sus datos. */
export function mostrar(vista) {
  if (!cargadores[vista]) vista = "dashboard";
  estado.vista = vista;
  $$("#tabs button").forEach((b) => {
    const activa = b.dataset.view === vista;
    b.classList.toggle("active", activa);
    b.setAttribute("aria-selected", String(activa));
  });
  // La barra inferior del móvil marca la misma vista (si la vista no está en la barra, ninguna queda marcada).
  $$("#bottomNav [data-goto]").forEach((b) => b.classList.toggle("active", b.dataset.goto === vista));
  $$(".view").forEach((v) => v.classList.toggle("active", v.id === `view-${vista}`));
  // Se recuerda en la URL (#movimientos…) para que recargar la página no devuelva siempre al resumen.
  history.replaceState(null, "", `#${vista}`);
  window.scrollTo({ top: 0, behavior: "smooth" });
  return refrescar();
}

/**
 * Recarga cuentas y categorías (las usan casi todas las vistas) y vuelve a pintar la vista actual.
 * Llamar después de cualquier cambio que afecte a saldos, cuentas o categorías.
 */
export const refrescar = protegido(async () => {
  $("#monthLabel").textContent = nombreMes(estado.anio, estado.mes);
  [estado.cuentas, estado.categorias] = await Promise.all([api("/accounts"), api("/categories")]);
  await cargadores[estado.vista]();
});

/** Avanza o retrocede el mes seleccionado (`delta` = +1 o −1) y recarga. */
export function moverMes(delta) {
  const d = new Date(estado.anio, estado.mes - 1 + delta, 1);
  estado.anio = d.getFullYear();
  estado.mes = d.getMonth() + 1;
  return refrescar();
}

/** Conecta pestañas, enlaces internos (data-goto) y el selector de mes. Se llama una vez al arrancar. */
export function iniciarNavegacion() {
  $$("#tabs button").forEach((b) => b.addEventListener("click", () => mostrar(b.dataset.view)));
  document.addEventListener("click", (e) => {
    const enlace = e.target.closest("[data-goto]");
    if (enlace) mostrar(enlace.dataset.goto);
  });
  $("#prevMonth").addEventListener("click", () => moverMes(-1));
  $("#nextMonth").addEventListener("click", () => moverMes(1));
}

/** Vista inicial: la del fragmento de la URL si existe, o el resumen. */
export const vistaInicial = () => location.hash.slice(1) || "dashboard";
