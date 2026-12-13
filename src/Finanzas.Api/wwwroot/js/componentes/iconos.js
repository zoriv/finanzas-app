// Iconos de línea de la interfaz, en SVG y dibujados con el color del texto (currentColor).
// Sustituyen a los emojis y símbolos Unicode, que cambian de aspecto según el sistema y no encajan con el diseño.
// Todos usan una cuadrícula de 24×24 y trazo de 2 px, al estilo de los juegos de iconos habituales (Feather, Lucide).

/** Trazos de cada icono (contenido interior del <svg>). */
const TRAZOS = {
  banco: '<path d="M3 21h18M5 21V11M19 21V11M9.5 21V11M14.5 21V11"/><path d="M12 3 3 8.5V11h18V8.5z"/>',
  hucha: '<path d="M19 9.5c1.2.6 2 1.7 2 3V14h-2l-1.2 3H16v2.5h-3V17h-3v2.5H7v-3A6.5 6.5 0 0 1 10.5 6H14a6 6 0 0 1 5 3.5z"/><path d="M10 6V4.5"/><circle cx="15.5" cy="10.5" r=".6" fill="currentColor"/>',
  billete: '<rect x="2" y="6" width="20" height="12" rx="2"/><circle cx="12" cy="12" r="2.5"/><path d="M6 12h.01M18 12h.01"/>',
  tarjeta: '<rect x="2" y="5" width="20" height="14" rx="2"/><path d="M2 10h20M6 15h4"/>',
  inversion: '<path d="m3 17 6-6 4 4 8-8"/><path d="M15 7h6v6"/>',
  descargar: '<path d="M12 4v11M7 10l5 5 5-5M5 20h14"/>',
  sistema: '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/>',
  sol: '<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/>',
  luna: '<path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/>',
  cerrar: '<path d="M6 6l12 12M18 6 6 18"/>',
  editar: '<path d="M4 20h4L19 9l-4-4L4 16z"/><path d="m13 7 4 4"/>',
  ingreso: '<path d="M12 5v14M6 13l6 6 6-6"/>',
  gasto: '<path d="M12 19V5M6 11l6-6 6 6"/>',
  transferencia: '<path d="M4 7h16M16 3l4 4-4 4M20 17H4M8 13l-4 4 4 4"/>',
  repetir: '<path d="m17 2 4 4-4 4"/><path d="M3 11V9a3 3 0 0 1 3-3h15"/><path d="m7 22-4-4 4-4"/><path d="M21 13v2a3 3 0 0 1-3 3H3"/>',
  archivar: '<rect x="3" y="4" width="18" height="4" rx="1"/><path d="M5 8v11a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1V8M10 12h4"/>',
  restaurar: '<path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5"/>',
  pausa: '<path d="M9 5v14M15 5v14"/>',
  reanudar: '<path d="M7 4l13 8-13 8z"/>',
  crear: '<path d="M12 5v14M5 12h14"/>',
  papelera: '<path d="M4 7h16M10 11v6M14 11v6"/><path d="M6 7l1 13h10l1-13M9 7V4h6v3"/>',
  reloj: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
  adjunto: '<path d="m21 11.5-8.6 8.6a5 5 0 0 1-7.1-7.1l8.6-8.6a3.3 3.3 0 0 1 4.7 4.7l-8.6 8.6a1.7 1.7 0 0 1-2.4-2.4l8-8"/>',
  documento: '<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5M9 13h6M9 17h6"/>',
  estrella: '<path d="m12 3 2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17l-5.4 2.9 1-6.1-4.4-4.3 6.1-.9z"/>',
};

/**
 * Devuelve el SVG del icono como texto HTML, listo para insertar en una plantilla.
 * Es decorativo (aria-hidden): el botón que lo contiene debe llevar su propio title o aria-label.
 * @param {keyof TRAZOS} nombre
 * @param {string} [clase] Clases de tamaño o color, p. ej. "size-5". Por defecto, 1 em (el tamaño del texto).
 */
export function icono(nombre, clase = "size-[1em]") {
  return `<svg class="${clase} shrink-0" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${TRAZOS[nombre] ?? ""}</svg>`;
}

/** Icono para cada tipo de cuenta. */
export const ICONO_CUENTA = { Corriente: "banco", Ahorro: "hucha", Efectivo: "billete", TarjetaCredito: "tarjeta", Inversion: "inversion" };
