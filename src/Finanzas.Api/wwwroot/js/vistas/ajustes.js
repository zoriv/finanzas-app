// Vista "Ajustes": contraseña, verificación en dos pasos, exportación de datos (RGPD), borrado de la cuenta
// y registro de actividad.
import { api, ErrorApi } from "../nucleo/api.js";
import { $ } from "../nucleo/dom.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import { mensajeIdentity, mostrarAcceso } from "./acceso.js";
import * as actividad from "./actividad.js";
import * as dosPasos from "./dosPasos.js";

/** Al entrar se consultan el estado de la verificación en dos pasos y la actividad reciente. */
export async function cargar() {
  await Promise.all([dosPasos.cargar(), actividad.cargar()]);
}

export function iniciar() {
  dosPasos.iniciar();
  actividad.iniciar();

  // Identity expone el cambio de contraseña en POST /api/auth/manage/info con oldPassword y newPassword.
  $("#passwordForm").addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    const f = e.target;
    const respuesta = await fetch("/api/auth/manage/info", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ oldPassword: f.oldPassword.value, newPassword: f.newPassword.value }),
    });
    if (!respuesta.ok) throw new ErrorApi(await mensajeIdentity(respuesta, "La contraseña actual no es correcta."), respuesta.status);
    f.reset();
    avisar("Contraseña actualizada");
  }));

  $("#deleteAccountForm").addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    if (!confirm("¿Seguro? Se borrarán tu usuario y TODOS tus datos. No se puede deshacer.")) return;
    await api("/privacy/delete-account", { method: "POST", body: { password: e.target.password.value } });
    e.target.reset();
    mostrarAcceso();
    avisar("Tu cuenta y todos tus datos se han eliminado.");
  }));
}
