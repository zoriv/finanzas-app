// Verificación en dos pasos (TOTP) en la pestaña Ajustes.
// Usa el endpoint de ASP.NET Core Identity POST /api/auth/manage/2fa, que con el cuerpo adecuado sirve para
// consultar el estado, activar, desactivar y regenerar los códigos de recuperación.
import { ErrorApi } from "../nucleo/api.js";
import { $, esc } from "../nucleo/dom.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import { mensajeIdentity } from "./acceso.js";

/**
 * Llama a /api/auth/manage/2fa. Sin cuerpo útil devuelve el estado actual y la clave compartida.
 * @returns {Promise<{sharedKey:string, recoveryCodesLeft:number, recoveryCodes?:string[], isTwoFactorEnabled:boolean}>}
 */
async function llamar2fa(cuerpo = {}) {
  const r = await fetch("/api/auth/manage/2fa", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(cuerpo),
  });
  if (!r.ok) throw new ErrorApi(await mensajeIdentity(r, "El código no es correcto."), r.status);
  return r.json();
}

/** Clave en grupos de 4 caracteres, más fácil de teclear: "ABCD EFGH IJKL…". */
const agrupar = (clave) => clave.replace(/(.{4})/g, "$1 ").trim();

/**
 * Enlace otpauth:// (estándar de Google Authenticator). En el móvil abre directamente la app de autenticación.
 * @param {string} clave  Clave compartida en Base32.
 */
function enlaceOtp(clave) {
  const cuenta = encodeURIComponent($("#userEmail").textContent || "usuario");
  return `otpauth://totp/Zoriv:${cuenta}?secret=${clave}&issuer=Zoriv&digits=6&period=30`;
}

function pintar(estado) {
  const activa = estado.isTwoFactorEnabled;
  const etiqueta = $("#tfaStatus");
  etiqueta.textContent = activa ? "Activada" : "Desactivada";
  etiqueta.className = `rounded-full px-3 py-1 text-xs font-semibold ${activa ? "bg-mint-300/30 text-mint-500" : "bg-slate-100 text-slate-500"}`;
  $("#tfaOff").classList.toggle("hidden", activa);
  $("#tfaOn").classList.toggle("hidden", !activa);
  $("#tfaSetup").classList.add("hidden");
  $("#tfaCodesLeft").textContent = estado.recoveryCodesLeft;
  if (estado.recoveryCodes?.length) mostrarCodigos(estado.recoveryCodes);
}

function mostrarCodigos(codigos) {
  $("#tfaCodeList").innerHTML = codigos.map((c) => `<li>${esc(c)}</li>`).join("");
  $("#tfaCodes").classList.remove("hidden");
}

/** Consulta el estado al entrar en Ajustes. Los códigos de una sesión anterior no se vuelven a mostrar. */
export async function cargar() {
  $("#tfaCodes").classList.add("hidden");
  pintar(await llamar2fa());
}

export function iniciar() {
  // Paso 1: mostrar la clave. Se pide una clave nueva para no reutilizar una que se hubiera visto antes.
  $("#tfaStart").addEventListener("click", protegido(async () => {
    const estado = await llamar2fa({ resetSharedKey: true });
    $("#tfaKey").textContent = agrupar(estado.sharedKey);
    $("#tfaLink").href = enlaceOtp(estado.sharedKey);
    $("#tfaOff").classList.add("hidden");
    $("#tfaSetup").classList.remove("hidden");
    $("#tfaEnableForm").code.focus();
  }));

  // Paso 2: confirmar con un código. Identity comprueba que la app genera códigos válidos antes de activarla.
  $("#tfaEnableForm").addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    const estado = await llamar2fa({ enable: true, twoFactorCode: e.target.code.value.trim() });
    e.target.reset();
    pintar(estado);
    avisar("Verificación en dos pasos activada");
  }));

  $("#tfaNewCodes").addEventListener("click", protegido(async () => {
    if (!confirm("Los códigos de recuperación anteriores dejarán de funcionar. ¿Continuar?")) return;
    pintar(await llamar2fa({ resetRecoveryCodes: true }));
    avisar("Códigos de recuperación nuevos generados");
  }));

  $("#tfaDisable").addEventListener("click", protegido(async () => {
    if (!confirm("Tu cuenta quedará protegida solo por la contraseña. ¿Desactivar la verificación en dos pasos?")) return;
    pintar(await llamar2fa({ enable: false }));
    $("#tfaCodes").classList.add("hidden");
    avisar("Verificación en dos pasos desactivada");
  }));
}
