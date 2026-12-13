// Recuperar la contraseña y confirmar el email, con los endpoints de ASP.NET Core Identity:
//   POST /api/auth/forgotPassword   → envía el correo con el enlace /#restablecer?code=…
//   POST /api/auth/resetPassword    → cambia la contraseña con ese código
//   GET  /api/auth/confirmEmail     → confirma el email desde el enlace /#confirmar?userId=…&code=…
// Los enlaces llegan por correo (ver Email/IdentityEmailSender.cs en el servidor).
import { $, $$ } from "../nucleo/dom.js";
import { avisar } from "../nucleo/notificaciones.js";
import { mensajeIdentity } from "./acceso.js";

/** Código de restablecimiento del enlace del correo, mientras se muestra el formulario de nueva contraseña. */
let codigoReset = null;

/** Muestra uno de los tres paneles de la tarjeta de acceso: "acceso", "olvido" o "nueva". */
export function mostrarPanel(panel) {
  $("#authSwitch").classList.toggle("hidden", panel !== "acceso");
  $("#authForm").classList.toggle("hidden", panel !== "acceso");
  $("#forgotForm").classList.toggle("hidden", panel !== "olvido");
  $("#resetForm").classList.toggle("hidden", panel !== "nueva");
  if (panel !== "acceso") informar(null);
  ({ acceso: $("#authEmail"), olvido: $("#forgotEmail"), nueva: $("#resetEmail") })[panel].focus();
}

/** Mensaje bajo los formularios: verde si todo ha ido bien, rojo si no. `null` lo oculta. */
function informar(texto, ok = true) {
  const p = $("#authInfo");
  p.classList.toggle("hidden", !texto);
  if (!texto) return;
  p.textContent = texto;
  p.className = `mt-4 rounded-xl px-3 py-2 text-sm ${ok ? "bg-mint-300/25 text-mint-500" : "bg-rose-50 text-rose-700"}`;
}

async function post(ruta, cuerpo) {
  return fetch(`/api/auth${ruta}`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(cuerpo) });
}

/** Conecta los formularios. Se llama una vez desde acceso.js. */
export function iniciarRecuperacion() {
  $("#forgotLink").addEventListener("click", () => {
    $("#forgotEmail").value = $("#authEmail").value; // si ya lo había escrito, no hace falta repetirlo
    mostrarPanel("olvido");
  });
  $$("[data-back-login]").forEach((b) => b.addEventListener("click", () => mostrarPanel("acceso")));

  $("#forgotForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    const boton = e.target.querySelector("button:not([type=button])");
    boton.disabled = true;
    try {
      const r = await post("/forgotPassword", { email: e.target.email.value.trim() });
      // Identity responde igual exista o no la cuenta, para no revelar qué emails están registrados.
      if (r.ok) informar("Si hay una cuenta con ese email y está confirmado, te hemos enviado un enlace. Revisa también el correo no deseado.");
      else informar(await mensajeIdentity(r), false);
    } finally {
      boton.disabled = false;
    }
  });

  $("#resetForm").addEventListener("submit", async (e) => {
    e.preventDefault();
    const f = e.target;
    const r = await post("/resetPassword", { email: f.email.value.trim(), resetCode: codigoReset, newPassword: f.newPassword.value });
    if (!r.ok) {
      // Un código caducado, ya usado o de otro email llega como "InvalidToken" (traducido en acceso.js).
      informar(await mensajeIdentity(r), false);
      return;
    }
    codigoReset = null;
    $("#authEmail").value = f.email.value.trim();
    f.reset();
    mostrarPanel("acceso");
    informar("Contraseña cambiada. Ya puedes iniciar sesión con la nueva.");
  });
}

/**
 * Si la página se abrió desde un enlace de correo, lo procesa y limpia la URL (el código no debe quedarse en el
 * historial del navegador). Devuelve "nueva" si hay que mostrar el formulario de nueva contraseña.
 */
export async function procesarEnlace() {
  const [ruta, consulta = ""] = location.hash.slice(1).split("?");
  if (ruta !== "restablecer" && ruta !== "confirmar") return null;
  const p = new URLSearchParams(consulta);
  history.replaceState(null, "", location.pathname);

  if (ruta === "restablecer") {
    codigoReset = p.get("code");
    if (!codigoReset) return null;
    mostrarPanel("nueva");
    return "nueva";
  }

  const r = await fetch(`/api/auth/confirmEmail?${new URLSearchParams(
    Object.fromEntries(["userId", "code", "changedEmail"].filter((k) => p.has(k)).map((k) => [k, p.get(k)])))}`);
  if (r.ok) avisar("Email confirmado. Si olvidas la contraseña, podrás recuperarla.");
  else avisar("El enlace de confirmación no es válido o ha caducado. Pide otro desde Ajustes.", true);
  return null;
}
