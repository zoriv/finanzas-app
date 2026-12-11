// Vista "Cuentas": tarjetas con saldo, alta, archivado y borrado.
import { api } from "../nucleo/api.js";
import { $, datosFormulario, esc, vacio } from "../nucleo/dom.js";
import { estado } from "../nucleo/estado.js";
import { dinero, ETIQUETAS, fecha } from "../nucleo/formato.js";
import { refrescar } from "../nucleo/navegacion.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import { icono, ICONO_CUENTA } from "../componentes/iconos.js";

/** Las cuentas ya vienen en el estado (las recarga `refrescar`), así que esta vista no hace peticiones propias. */
export async function cargar() {
  $("#accList").innerHTML = estado.cuentas.length
    ? estado.cuentas.map(tarjeta).join("")
    : `<div class="card sm:col-span-2 lg:col-span-3">${vacio("Aún no hay cuentas.")}</div>`;
}

const tarjeta = (a) => `
  <div class="card ${a.archived ? "opacity-60" : ""}">
    <div class="flex items-start justify-between">
      <div class="grid size-12 place-items-center rounded-2xl bg-brand-50 text-brand-600">${icono(ICONO_CUENTA[a.type], "size-6")}</div>
      <div class="flex">
        <button class="icon-btn" data-arch-acc="${a.id}" title="${a.archived ? "Reactivar" : "Archivar"}">${icono(a.archived ? "restaurar" : "archivar", "size-4")}</button>
        <button class="icon-btn hover:!text-rose-600" data-del-acc="${a.id}" title="Eliminar">${icono("cerrar", "size-4")}</button>
      </div>
    </div>
    <div class="mt-4 font-semibold text-slate-800">${esc(a.name)}</div>
    <div class="text-xs text-slate-400">${ETIQUETAS.tipoCuenta[a.type]}${a.archived ? " · Archivada" : ""}</div>
    <div class="num mt-4 text-3xl font-extrabold ${a.balance < 0 ? "text-rose-500" : "text-slate-900"}">${dinero(a.balance, a.currency)}</div>
    <div class="num mt-1 text-xs text-slate-400">Saldo inicial ${dinero(a.initialBalance, a.currency)}</div>
    <div class="mt-1 text-xs text-slate-400">${a.lastUsed ? `Último uso: ${fecha(a.lastUsed)}` : "Sin movimientos todavía"}</div>
  </div>`;

export function iniciar() {
  $("#accForm").addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    const d = datosFormulario(e.target);
    await api("/accounts", { method: "POST", body: { ...d, initialBalance: +(d.initialBalance ?? 0) } });
    e.target.reset();
    avisar("Cuenta creada");
    await refrescar();
  }));

  $("#accList").addEventListener("click", protegido(async (e) => {
    const borrar = e.target.closest("[data-del-acc]"), archivar = e.target.closest("[data-arch-acc]");
    if (borrar && confirm("¿Eliminar la cuenta y TODOS sus movimientos? No se puede deshacer.")) {
      await api(`/accounts/${borrar.dataset.delAcc}`, { method: "DELETE" });
      avisar("Cuenta eliminada");
      await refrescar();
    }
    if (archivar) {
      // Archivar conserva el historial pero oculta la cuenta del patrimonio y de los formularios.
      const a = estado.cuentas.find((x) => x.id === +archivar.dataset.archAcc);
      await api(`/accounts/${a.id}`, {
        method: "PUT",
        body: { name: a.name, type: a.type, currency: a.currency, initialBalance: a.initialBalance, archived: !a.archived },
      });
      await refrescar();
    }
  }));
}
