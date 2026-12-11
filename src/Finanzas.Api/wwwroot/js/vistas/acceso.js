// Pantalla de acceso: inicio de sesión y registro con los endpoints de ASP.NET Core Identity.
// La sesión queda en una cookie HttpOnly (login con ?useCookies=true), inaccesible desde JavaScript.
import { api, alNoAutorizado } from "../nucleo/api.js";
import { $, $$ } from "../nucleo/dom.js";
import { marcarSegmento } from "../componentes/listas.js";

/** Traducción de los códigos de error de Identity, que vienen en inglés. */
const ERRORES_IDENTITY = {
  DuplicateUserName: "Ya existe una cuenta con ese email.",
  DuplicateEmail: "Ya existe una cuenta con ese email.",
  InvalidEmail: "El email no es válido.",
  InvalidUserName: "El email no es válido.",
  PasswordMismatch: "La contraseña actual no es correcta.",
  PasswordTooShort: "La contraseña debe tener al menos 8 caracteres.",
  PasswordRequiresNonAlphanumeric: "La contraseña necesita al menos un símbolo (!, @, #…).",
  PasswordRequiresDigit: "La contraseña necesita al menos un número.",
  PasswordRequiresUpper: "La contraseña necesita al menos una mayúscula.",
  PasswordRequiresLower: "La contraseña necesita al menos una minúscula.",
  PasswordRequiresUniqueChars: "La contraseña necesita más caracteres distintos.",
};

let modo = "login";
let alEntrar = () => {};

/**
 * Convierte una respuesta de error de Identity en un mensaje en español.
 * @param {Response} respuesta
 * @param {string} [porDefecto401] Mensaje para un 401 sin más detalle.
 */
export async function mensajeIdentity(respuesta, porDefecto401 = "Email o contraseña incorrectos.") {
  if (respuesta.status === 429) return "Demasiados intentos. Espera un minuto y vuelve a probar.";
  let problema = {};
  try { problema = await respuesta.json(); } catch { /* respuesta sin cuerpo */ }
  if (problema.errors) {
    const mensajes = Object.entries(problema.errors).map(([codigo, textos]) => ERRORES_IDENTITY[codigo] ?? textos.join(" "));
    return [...new Set(mensajes)].join(" ");
  }
  if (problema.detail === "LockedOut") return "Cuenta bloqueada temporalmente por demasiados intentos. Prueba en 15 minutos.";
  return respuesta.status === 401 ? porDefecto401 : `Error ${respuesta.status}`;
}

async function postIdentity(ruta, cuerpo) {
  const respuesta = await fetch(`/api/auth${ruta}`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(cuerpo),
  });
  if (!respuesta.ok) throw new Error(await mensajeIdentity(respuesta));
}

function fijarModo(nuevo) {
  modo = nuevo;
  const registro = modo === "register";
  marcarSegmento($$("#authSwitch [data-mode]"), (b) => b.dataset.mode === modo);
  $("#authSubmit").textContent = registro ? "Crear cuenta" : "Entrar";
  $("#authPassword").autocomplete = registro ? "new-password" : "current-password";
  $("#passwordHint").classList.toggle("hidden", !registro);
  $("#demoOption").classList.toggle("hidden", !registro);
  $("#demoOption").classList.toggle("flex", registro);
  $("#authError").classList.add("hidden");
}

/** Oculta la aplicación y muestra el formulario de acceso. */
export function mostrarAcceso() {
  $("#appShell").classList.add("hidden");
  $("#authScreen").classList.remove("hidden");
  $("#authScreen").classList.add("flex");
  $("#authEmail").focus();
}

/** Oculta el acceso, muestra la aplicación y avisa a main.js para que cargue la vista inicial. */
function mostrarAplicacion(email) {
  $("#authScreen").classList.add("hidden");
  $("#authScreen").classList.remove("flex");
  $("#appShell").classList.remove("hidden");
  $("#userEmail").textContent = email ?? "";
  alEntrar();
}

/**
 * Conecta la pantalla de acceso y comprueba si ya hay sesión (GET /api/me).
 * @param {() => void} entrar Se llama cada vez que el usuario entra en la aplicación.
 */
export async function iniciar(entrar) {
  alEntrar = entrar;
  alNoAutorizado(mostrarAcceso);
  $$("#authSwitch [data-mode]").forEach((b) => b.addEventListener("click", () => fijarModo(b.dataset.mode)));
  fijarModo("login");

  $("#authForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    const email = $("#authEmail").value.trim(), password = $("#authPassword").value;
    const datosDemo = e.target.demoData.checked;
    const boton = $("#authSubmit"), error = $("#authError");
    boton.disabled = true;
    error.classList.add("hidden");
    try {
      if (modo === "register") await postIdentity("/register", { email, password });
      await postIdentity("/login?useCookies=true", { email, password });
      // El alta inicial crea las categorías por defecto y, si se pidió, los datos de ejemplo.
      if (modo === "register") await api("/onboarding", { method: "POST", body: { demoData: datosDemo } });
      e.target.reset();
      fijarModo("login");
      mostrarAplicacion(email);
    } catch (ex) {
      error.textContent = ex.message;
      error.classList.remove("hidden");
    } finally {
      boton.disabled = false;
    }
  });

  $("#logoutBtn").addEventListener("click", async () => {
    await fetch("/api/auth/logout", { method: "POST" });
    mostrarAcceso();
  });

  const yo = await fetch("/api/me");
  if (yo.ok) mostrarAplicacion((await yo.json()).email);
  else mostrarAcceso();
}
