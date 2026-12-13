// Tema claro / oscuro. Tres modos que se recorren con el botón de tema de la cabecera:
//   "sistema" → sigue la preferencia del sistema operativo (por defecto)
//   "claro"   → siempre claro
//   "oscuro"  → siempre oscuro
// La preferencia se guarda en localStorage (solo es una preferencia visual, no un dato personal).
import { $ } from "./dom.js";
import { avisar } from "./notificaciones.js";
import { icono } from "../componentes/iconos.js";

const CLAVE = "zoriv.tema";
const ORDEN = ["sistema", "claro", "oscuro"];
const ICONOS = { sistema: "sistema", claro: "sol", oscuro: "luna" };
const NOMBRES = { sistema: "según el sistema", claro: "claro", oscuro: "oscuro" };
const sistemaOscuro = window.matchMedia("(prefers-color-scheme: dark)");

function leerModo() {
  try { return ORDEN.includes(localStorage.getItem(CLAVE)) ? localStorage.getItem(CLAVE) : "sistema"; } catch { return "sistema"; }
}

/** Pone o quita la clase "dark" en <html> y actualiza el botón y el color de la barra del navegador. */
function aplicar(modo) {
  const oscuro = modo === "oscuro" || (modo === "sistema" && sistemaOscuro.matches);
  document.documentElement.classList.toggle("dark", oscuro);
  document.querySelector('meta[name="theme-color"]')?.setAttribute("content", oscuro ? "#08102a" : "#0b3d91");
  const boton = $("#themeBtn");
  if (boton) {
    boton.innerHTML = icono(ICONOS[modo], "size-4");
    boton.title = `Tema: ${NOMBRES[modo]}`;
    boton.setAttribute("aria-label", `Cambiar tema (ahora: ${NOMBRES[modo]})`);
  }
}

/** Conecta el botón y escucha los cambios del sistema (p. ej. el modo oscuro automático al anochecer). */
export function iniciarTema() {
  aplicar(leerModo());
  sistemaOscuro.addEventListener("change", () => { if (leerModo() === "sistema") aplicar("sistema"); });
  $("#themeBtn")?.addEventListener("click", () => {
    const siguiente = ORDEN[(ORDEN.indexOf(leerModo()) + 1) % ORDEN.length];
    try { localStorage.setItem(CLAVE, siguiente); } catch { /* sin almacenamiento: dura hasta recargar */ }
    aplicar(siguiente);
    avisar(`Tema ${NOMBRES[siguiente]}`);
  });
}
