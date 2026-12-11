// Vista "Recurrentes": series de movimientos periódicos (nómina, alquiler, suscripciones…).
// El servidor genera los movimientos solo cuando llega cada fecha (RecurringTransactionWorker).
import { api } from "../nucleo/api.js";
import { $, $$, datosFormulario, esc, hoyIso, opciones, rellenarSelect, vacio } from "../nucleo/dom.js";
import { categoriasDe, cuentasActivas } from "../nucleo/estado.js";
import { ETIQUETAS, fecha, importeConSigno } from "../nucleo/formato.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import { icono } from "../componentes/iconos.js";

/** Series cargadas, para rellenar el formulario al editar. */
let cache = [];

const form = () => $("#recForm");

export async function cargar() {
  rellenarSelects();
  if (!form().startDate.value) form().startDate.value = hoyIso();
  cache = await api("/recurring");
  $("#recList").innerHTML = cache.length ? cache.map(fila).join("") : vacio("Aún no hay series recurrentes.");
}

function rellenarSelects() {
  const f = form();
  rellenarSelect(f.accountId, opciones(cuentasActivas(), (a) => a.name));
  rellenarSelect(f.targetAccountId, opciones(cuentasActivas(), (a) => `→ ${a.name}`, "Cuenta destino"));
  actualizarPorTipo();
}

/** Igual que en movimientos: las transferencias llevan cuenta destino y no categoría. */
function actualizarPorTipo() {
  const f = form(), tipo = f.type.value;
  rellenarSelect(f.categoryId, opciones(categoriasDe(tipo === "Ingreso" ? "Ingreso" : "Gasto"), (c) => c.name, "Sin categoría"));
  $$(".rec-only-transfer", f).forEach((e) => e.classList.toggle("hidden", tipo !== "Transferencia"));
  $$(".rec-no-transfer", f).forEach((e) => e.classList.toggle("hidden", tipo === "Transferencia"));
}

const fila = (r) => `
  <div class="flex flex-wrap items-center gap-4 py-3 ${r.active ? "" : "opacity-50"}">
    <div class="grid size-10 shrink-0 place-items-center rounded-2xl bg-brand-50 text-brand-600">${icono("repetir", "size-5")}</div>
    <div class="min-w-0 flex-1">
      <div class="truncate font-semibold text-slate-800">${esc(r.description)}</div>
      <div class="truncate text-xs text-slate-400">
        ${ETIQUETAS.frecuencia[r.frequency]} · ${esc(r.accountName)}${r.targetAccountName ? ` → ${esc(r.targetAccountName)}` : ""}
        ${r.categoryName ? ` · ${esc(r.categoryName)}` : ""}${r.endDate ? ` · hasta ${fecha(r.endDate)}` : ""}
      </div>
      <div class="mt-1 text-xs ${r.active ? "text-brand-600" : "text-slate-400"}">
        ${r.active ? `Próximas: ${r.nextDates.map(fecha).join(" · ") || "—"}` : "En pausa"}
      </div>
    </div>
    <div class="num shrink-0 font-bold ${r.type === "Ingreso" ? "text-mint-500" : "text-slate-900"}">${importeConSigno(r.type, r.amount)}</div>
    <div class="flex shrink-0">
      <button class="icon-btn" data-toggle-rec="${r.id}" title="${r.active ? "Pausar" : "Reanudar"}">${icono(r.active ? "pausa" : "reanudar", "size-4")}</button>
      <button class="icon-btn" data-edit-rec="${r.id}" title="Editar">${icono("editar", "size-4")}</button>
      <button class="icon-btn hover:!text-rose-600" data-del-rec="${r.id}" title="Eliminar">${icono("cerrar", "size-4")}</button>
    </div>
  </div>`;

function reiniciarFormulario() {
  const f = form();
  f.reset();
  f.id.value = "";
  f.startDate.value = hoyIso();
  $("#recCancel").hidden = true;
  $("#recFormTitle").textContent = "Nueva serie recurrente";
  actualizarPorTipo();
}

function editar(id) {
  const r = cache.find((x) => x.id === id), f = form();
  if (!r) return;
  f.id.value = r.id;
  f.type.value = r.type;
  actualizarPorTipo();
  f.description.value = r.description;
  f.amount.value = r.amount;
  f.frequency.value = r.frequency;
  f.accountId.value = r.accountId;
  f.targetAccountId.value = r.targetAccountId ?? "";
  f.categoryId.value = r.categoryId ?? "";
  f.startDate.value = r.startDate;
  f.endDate.value = r.endDate ?? "";
  $("#recCancel").hidden = false;
  $("#recFormTitle").textContent = "Editar serie";
  f.scrollIntoView({ behavior: "smooth", block: "center" });
}

export function iniciar() {
  form().type.addEventListener("change", actualizarPorTipo);
  $("#recCancel").addEventListener("click", reiniciarFormulario);

  form().addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    const d = datosFormulario(e.target), esTransferencia = d.type === "Transferencia";
    const cuerpo = {
      accountId: +d.accountId, type: d.type, amount: +d.amount, description: d.description,
      frequency: d.frequency, startDate: d.startDate, endDate: d.endDate,
      categoryId: !esTransferencia && d.categoryId ? +d.categoryId : null,
      targetAccountId: esTransferencia && d.targetAccountId ? +d.targetAccountId : null,
    };
    if (d.id) {
      await api(`/recurring/${d.id}`, { method: "PUT", body: cuerpo });
      avisar("Serie actualizada");
    } else {
      // Si la primera fecha ya pasó, el servidor genera al momento los movimientos atrasados y lo indica.
      const r = await api("/recurring", { method: "POST", body: cuerpo });
      avisar(r.generated ? `Serie creada y ${r.generated} movimientos generados` : "Serie creada");
    }
    reiniciarFormulario();
    await cargar();
  }));

  $("#recList").addEventListener("click", protegido(async (e) => {
    const alternar = e.target.closest("[data-toggle-rec]"), editarBtn = e.target.closest("[data-edit-rec]");
    const borrar = e.target.closest("[data-del-rec]");
    if (alternar) {
      const r = await api(`/recurring/${alternar.dataset.toggleRec}/toggle`, { method: "POST" });
      avisar(r.active ? "Serie reanudada" : "Serie en pausa");
      await cargar();
    }
    if (editarBtn) editar(+editarBtn.dataset.editRec);
    if (borrar && confirm("¿Eliminar la serie? Los movimientos ya generados se conservan.")) {
      await api(`/recurring/${borrar.dataset.delRec}`, { method: "DELETE" });
      avisar("Serie eliminada");
      await cargar();
    }
  }));

  $("#recRun").addEventListener("click", protegido(async () => {
    const r = await api("/recurring/run", { method: "POST" });
    avisar(r.created ? `${r.created} movimientos generados` : "No había nada pendiente");
    await cargar();
  }));
}
