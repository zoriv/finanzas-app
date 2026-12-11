// Aplicación instalable (PWA): registro del service worker, botón "Instalar app" y aviso de conexión.
import { $ } from "./dom.js";
import { avisar } from "./notificaciones.js";

/** Evento que guarda el navegador para lanzar el diálogo de instalación cuando el usuario pulse el botón. */
let solicitudInstalacion = null;

/**
 * Registra el service worker (sw.js) y prepara el botón de instalación.
 * Si el navegador no admite service workers, la aplicación funciona igual, solo que no es instalable.
 */
export function iniciarPwa() {
  if ("serviceWorker" in navigator) {
    // Se registra cuando la página ya ha cargado, para no competir con las peticiones iniciales.
    window.addEventListener("load", () => {
      navigator.serviceWorker.register("/sw.js").catch(() => { /* sin PWA, la web sigue funcionando */ });
    });
  }

  // Chrome y Edge avisan de que la app es instalable: se muestra nuestro botón en lugar del aviso del navegador.
  window.addEventListener("beforeinstallprompt", (e) => {
    e.preventDefault();
    solicitudInstalacion = e;
    $("#installBtn")?.classList.remove("hidden");
  });

  $("#installBtn")?.addEventListener("click", async () => {
    if (!solicitudInstalacion) return;
    solicitudInstalacion.prompt();
    const { outcome } = await solicitudInstalacion.userChoice;
    if (outcome === "accepted") avisar("¡Zoriv instalada! Ya puedes abrirla desde el escritorio o el móvil.");
    solicitudInstalacion = null;
    $("#installBtn").classList.add("hidden");
  });

  window.addEventListener("appinstalled", () => $("#installBtn")?.classList.add("hidden"));

  // Aviso cuando se pierde o recupera la conexión: sin red se puede navegar, pero no cargar ni guardar datos.
  window.addEventListener("offline", () => avisar("Sin conexión: no se pueden cargar ni guardar datos.", true));
  window.addEventListener("online", () => avisar("Conexión recuperada"));
}
