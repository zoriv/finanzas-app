// Aplica el tema (claro u oscuro) ANTES de pintar la página, para evitar un destello blanco al cargar en modo oscuro.
// Es un script clásico (no módulo) y se carga en <head> de forma bloqueante a propósito: la CSP no permite
// scripts en línea, así que no puede ir dentro del HTML. La lógica del botón está en js/nucleo/tema.js.
(function () {
  var guardado = null;
  try { guardado = localStorage.getItem("zoriv.tema"); } catch (e) { /* almacenamiento bloqueado: se usa el del sistema */ }
  var oscuro = guardado === "oscuro" || (guardado !== "claro" && window.matchMedia("(prefers-color-scheme: dark)").matches);
  document.documentElement.classList.toggle("dark", oscuro);
})();
