// Fragmentos de lista reutilizados en varias vistas (resumen, movimientos, presupuestos).
import { esc, vacio } from "../nucleo/dom.js";
import { dinero, ETIQUETAS, fecha, importeConSigno } from "../nucleo/formato.js";
import { barraProgreso } from "./graficos.js";
import { icono, ICONO_CUENTA } from "./iconos.js";

/**
 * Lista de presupuestos con su barra de uso.
 * @param {Array} presupuestos Elementos BudgetUsage de la API.
 * @param {boolean} conBorrar  Muestra el botón de eliminar (solo en la vista de presupuestos).
 */
export function listaPresupuestos(presupuestos, conBorrar) {
  if (!presupuestos.length) return vacio("No hay presupuestos para este mes.");
  return presupuestos.map((b) => `<div>
    <div class="mb-2.5 flex items-center justify-between gap-2">
      <span class="flex items-center gap-1 text-sm font-medium text-slate-700">${esc(b.categoryName)}
        ${conBorrar ? `<button class="icon-btn" data-del-budget="${b.budgetId}" title="Eliminar" aria-label="Eliminar presupuesto de ${esc(b.categoryName)}">${icono("cerrar", "size-4")}</button>` : ""}</span>
      <span class="num text-sm font-bold text-slate-900">${dinero(b.limit)}</span>
    </div>
    ${barraProgreso(b.ratio, b.status)}
    <div class="mt-2 flex justify-between text-xs text-slate-400">
      <span class="num">Gastado ${dinero(b.spent)}</span>
      <span class="num ${b.remaining < 0 ? "font-semibold text-rose-500" : ""}">${b.remaining >= 0 ? `Quedan ${dinero(b.remaining)}` : `Excedido ${dinero(-b.remaining)}`}</span>
    </div></div>`).join("");
}

/**
 * Lista de movimientos con icono por tipo, categoría, cuenta e importe con signo.
 * @param {Array} movimientos Elementos TransactionView de la API.
 * @param {boolean} conAcciones Muestra los botones de editar y eliminar.
 */
export function listaMovimientos(movimientos, conAcciones) {
  if (!movimientos.length) return vacio("No hay movimientos.");
  return `<div class="divide-y divide-slate-100">${movimientos.map((t) => filaMovimiento(t, conAcciones)).join("")}</div>`;
}

function filaMovimiento(t, conAcciones) {
  const esTransferencia = t.type === "Transferencia";
  const color = t.type === "Ingreso" ? "text-mint-500" : t.type === "Gasto" ? "text-slate-900" : "text-brand-600";
  // Icono de línea dentro de un círculo con el borde del color de la categoría (estilo app bancaria).
  const tinta = esTransferencia ? "#0b3d91" : t.categoryColor ?? "#64748b";
  const simbolo = icono(esTransferencia ? "transferencia" : t.type === "Ingreso" ? "ingreso" : "gasto", "size-4");
  const detalle = [
    esTransferencia ? "Transferencia" : esc(t.categoryName ?? "Sin categoría"),
    esc(t.accountName) + (t.targetAccountName ? ` → ${esc(t.targetAccountName)}` : ""),
  ].join(" · ");

  // En el móvil los botones bajan a una segunda línea para que la descripción y el importe tengan todo el ancho.
  return `<div class="flex flex-wrap items-center gap-x-4 py-3 sm:flex-nowrap">
    <div class="circle grid size-10 shrink-0 place-items-center rounded-full border-2 bg-white text-base font-bold" style="border-color:${esc(tinta)};color:${esc(tinta)}">${simbolo}</div>
    <div class="min-w-0 flex-1">
      <div class="flex items-center gap-1.5 truncate font-semibold text-slate-800">${esc(t.description) || "<span class='text-slate-400'>Sin descripción</span>"}
        ${t.recurringTransactionId ? `<span class="inline-flex items-center rounded-full bg-brand-50 px-1.5 py-0.5 text-[10px] font-semibold text-brand-600" title="Generado por una serie recurrente">${icono("repetir", "size-3")}</span>` : ""}</div>
      <div class="truncate text-xs text-slate-400">${fecha(t.date)} · ${detalle}</div>
    </div>
    <div class="num shrink-0 font-bold ${color}">${importeConSigno(t.type, t.amount)}</div>
    ${conAcciones ? `<div class="flex shrink-0 basis-full justify-end sm:basis-auto">
      <button class="icon-btn ${t.attachmentCount ? "!text-brand-600" : ""}" data-attach-tx="${t.id}" title="Tickets y facturas"
        aria-label="Tickets y facturas (${t.attachmentCount})">${icono("adjunto", "size-4")}${t.attachmentCount ? `<span class="ml-0.5 text-xs font-semibold">${t.attachmentCount}</span>` : ""}</button>
      <button class="icon-btn" data-edit-tx="${t.id}" title="Editar" aria-label="Editar movimiento">${icono("editar", "size-4")}</button>
      <button class="icon-btn hover:!text-rose-600" data-del-tx="${t.id}" title="Eliminar" aria-label="Eliminar movimiento">${icono("cerrar", "size-4")}</button></div>` : ""}
  </div>`;
}

/** Tarjeta compacta de cuenta (icono, nombre, tipo y saldo) para el resumen. */
export const filaCuenta = (a) => `
  <div class="flex items-center gap-3 rounded-2xl bg-slate-50 p-3">
    <div class="grid size-10 place-items-center rounded-xl bg-white text-brand-600 shadow-sm">${icono(ICONO_CUENTA[a.type], "size-5")}</div>
    <div class="min-w-0 flex-1"><div class="truncate font-semibold text-slate-800">${esc(a.name)}</div>
      <div class="text-xs text-slate-400">${ETIQUETAS.tipoCuenta[a.type]}</div></div>
    <div class="num font-bold ${a.balance < 0 ? "text-rose-500" : "text-slate-900"}">${dinero(a.balance, a.currency)}</div>
  </div>`;

/**
 * Activa visualmente un botón de un grupo segmentado (como el selector Gasto/Ingreso/Transferencia).
 * @param {HTMLElement[]} botones
 * @param {(b: HTMLElement) => boolean} esActivo
 */
export function marcarSegmento(botones, esActivo) {
  for (const b of botones) {
    const activo = esActivo(b);
    b.classList.toggle("bg-white", activo);
    b.classList.toggle("text-brand-700", activo);
    b.classList.toggle("shadow", activo);
    b.classList.toggle("text-slate-500", !activo);
    b.setAttribute("aria-pressed", String(activo));
  }
}
