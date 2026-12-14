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

/** Color de fondo de la tarjeta según el tipo de cuenta (tonos de la paleta azul corporativo). */
const COLOR_TARJETA = { Corriente: "#083174", Ahorro: "#0e5a6b", Efectivo: "#2556a8", TarjetaCredito: "#1b2330", Inversion: "#051d47" };

/** Cada cuenta se pinta como una tarjeta bancaria: nombre, tipo, saldo e icono. */
const tarjeta = (a) => `
  <div class="bank-account ${a.archived ? "opacity-60" : ""}" style="background:${COLOR_TARJETA[a.type] ?? "#083174"}">
    <div class="flex items-start justify-between gap-2">
      <div class="min-w-0">
        <div class="truncate text-lg font-bold">${esc(a.name)}</div>
        <div class="text-xs text-white/70">${ETIQUETAS.tipoCuenta[a.type]}${a.archived ? " · Archivada" : ""}</div>
      </div>
      <div class="flex shrink-0">
        <button class="bank-account-btn" data-arch-acc="${a.id}" title="${a.archived ? "Reactivar" : "Archivar"}" aria-label="${a.archived ? "Reactivar" : "Archivar"} ${esc(a.name)}">${icono(a.archived ? "restaurar" : "archivar", "size-4")}</button>
        <button class="bank-account-btn" data-del-acc="${a.id}" title="Eliminar" aria-label="Eliminar ${esc(a.name)}">${icono("cerrar", "size-4")}</button>
      </div>
    </div>
    <!-- Decorativo: Zoriv no guarda números de cuenta ni de tarjeta, así que no se muestra ninguno. -->
    <div class="mt-5 text-sm tracking-[0.3em] text-white/60" aria-hidden="true">•••• •••• ••••</div>
    <div class="mt-4 flex items-end justify-between gap-2">
      <div>
        <div class="text-xs text-white/70">Saldo disponible</div>
        <div class="num text-3xl font-extrabold ${a.balance < 0 ? "text-rose-300" : ""}">${dinero(a.balance, a.currency)}</div>
      </div>
      <div class="text-white/80">${icono(ICONO_CUENTA[a.type], "size-7")}</div>
    </div>
    <div class="mt-3 flex justify-between border-t border-white/15 pt-2 text-xs text-white/70">
      <span class="num">Saldo inicial ${dinero(a.initialBalance, a.currency)}</span>
      <span>${a.lastUsed ? `Último uso: ${fecha(a.lastUsed)}` : "Sin movimientos"}</span>
    </div>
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
