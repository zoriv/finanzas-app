// Avisos breves en la parte inferior de la pantalla y manejo uniforme de errores.
import { $ } from "./dom.js";

let temporizador;

/**
 * Muestra un aviso durante unos segundos. Usa el elemento #toast, que tiene role="status"
 * para que los lectores de pantalla lo anuncien.
 * @param {string} mensaje
 * @param {boolean} [esError] Si es true, el aviso se muestra en rojo.
 */
export function avisar(mensaje, esError = false) {
  const toast = $("#toast");
  // Es un popover: volver a mostrarlo lo pone el último de la capa superior, encima de un diálogo abierto.
  if (toast.showPopover) {
    if (toast.matches(":popover-open")) toast.hidePopover();
    toast.showPopover();
  }
  toast.textContent = mensaje;
  toast.classList.toggle("bg-rose-600", esError);
  toast.classList.toggle("bg-slate-900", !esError);
  toast.classList.add("opacity-100");
  clearTimeout(temporizador);
  temporizador = setTimeout(() => toast.classList.remove("opacity-100"), esError ? 5000 : 2800);
}

/**
 * Envuelve un manejador asíncrono para que cualquier error se muestre como aviso en lugar de perderse
 * en la consola. Se usa en todos los eventos de la interfaz.
 * @template {(...args:any[]) => Promise<any>} F
 * @param {F} fn
 * @returns {F}
 */
export const protegido = (fn) => async (...args) => {
  try {
    return await fn(...args);
  } catch (error) {
    avisar(error.message ?? String(error), true);
  }
};
