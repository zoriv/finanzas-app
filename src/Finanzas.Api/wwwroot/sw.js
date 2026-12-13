// Service worker de Zoriv: permite instalar la aplicación y abrir la interfaz sin conexión.
//
// Estrategia "primero la red": siempre se pide la versión más reciente al servidor y la copia en caché solo se usa
// si no hay conexión. Así nunca se queda una versión vieja de la interfaz tras desplegar.
//
// IMPORTANTE: las respuestas de /api/* NO se guardan nunca. Son datos financieros personales y no deben quedar en
// el disco del dispositivo (ni mezclarse entre usuarios que compartan navegador).

const CACHE = "zoriv-interfaz-v3";

/** Archivos mínimos para que la interfaz arranque sin conexión. */
const ESENCIALES = [
  "/",
  "/css/app.css",
  "/js/main.js",
  "/img/zoriv-logo-blanco.svg",
  "/img/zoriv-icono.svg",
  "/manifest.webmanifest",
];

self.addEventListener("install", (evento) => {
  evento.waitUntil(caches.open(CACHE).then((cache) => cache.addAll(ESENCIALES)));
  self.skipWaiting(); // la versión nueva toma el control sin esperar a que se cierren todas las pestañas
});

self.addEventListener("activate", (evento) => {
  // Borra las cachés de versiones anteriores.
  evento.waitUntil(
    caches.keys()
      .then((nombres) => Promise.all(nombres.filter((n) => n !== CACHE).map((n) => caches.delete(n))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener("fetch", (evento) => {
  const peticion = evento.request;
  const url = new URL(peticion.url);

  // Solo GET del propio sitio y nunca la API, los health checks ni OpenAPI.
  if (peticion.method !== "GET" || url.origin !== self.location.origin) return;
  if (url.pathname.startsWith("/api/") || url.pathname.startsWith("/health") || url.pathname.startsWith("/openapi")) return;

  evento.respondWith(
    // cache: "no-cache" → se revalida siempre con el servidor, aunque la caché HTTP del navegador crea que su copia
    // sigue fresca. Sin esto, "primero la red" podía devolver JavaScript viejo durante un rato tras desplegar.
    fetch(peticion, { cache: "no-cache" })
      .then((respuesta) => {
        if (respuesta.ok) {
          const copia = respuesta.clone();
          caches.open(CACHE).then((cache) => cache.put(peticion, copia));
        }
        return respuesta;
      })
      // Sin conexión: la copia guardada; para navegaciones, la página principal.
      .catch(() => caches.match(peticion).then((r) => r ?? (peticion.mode === "navigate" ? caches.match("/") : Response.error()))),
  );
});
