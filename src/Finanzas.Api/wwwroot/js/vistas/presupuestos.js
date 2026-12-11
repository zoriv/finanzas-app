// Vista "Presupuestos": límite de gasto por categoría para el mes seleccionado.
import { api } from "../nucleo/api.js";
import { $, datosFormulario, opciones, rellenarSelect } from "../nucleo/dom.js";
import { categoriasDe, estado } from "../nucleo/estado.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import { dinero, nombreMes, pct } from "../nucleo/formato.js";
import { barraProgreso } from "../componentes/graficos.js";
import { listaPresupuestos } from "../componentes/listas.js";

export async function cargar() {
  rellenarSelect($("#budForm").categoryId, opciones(categoriasDe("Gasto"), (c) => c.name));
  const presupuestos = await api(`/budgets?year=${estado.anio}&month=${estado.mes}`);
  $("#budList").innerHTML = listaPresupuestos(presupuestos, true);
  pintarTotal(presupuestos);
}

/**
 * Fila "Todas las categorías": suma de límites y de gasto de las categorías con presupuesto.
 * Se oculta si no hay presupuestos este mes.
 */
function pintarTotal(presupuestos) {
  const tarjeta = $("#budTotal");
  tarjeta.classList.toggle("hidden", !presupuestos.length);
  if (!presupuestos.length) return;

  const limite = presupuestos.reduce((s, b) => s + b.limit, 0);
  const gastado = presupuestos.reduce((s, b) => s + b.spent, 0);
  const fraccion = limite ? gastado / limite : 0;
  // Mismos umbrales que el servidor (BudgetStatus): aviso desde el 80 % y superado desde el 100 %.
  const estadoTotal = fraccion >= 1 ? "Superado" : fraccion >= 0.8 ? "Aviso" : "Ok";
  const superados = presupuestos.filter((b) => b.status === "Superado").length;

  tarjeta.innerHTML = `
    <div class="mb-3 flex items-center justify-between gap-2">
      <div>
        <h2 class="card-title">Todas las categorías</h2>
        <p class="text-xs text-slate-400">${nombreMes(estado.anio, estado.mes)} · ${presupuestos.length} presupuestos${superados ? ` · <span class="font-semibold text-rose-500">${superados} superados</span>` : ""}</p>
      </div>
      <div class="text-right">
        <div class="num text-lg font-extrabold text-slate-900">${dinero(gastado)} <span class="text-sm font-medium text-slate-400">/ ${dinero(limite)}</span></div>
        <div class="num text-xs ${estadoTotal === "Superado" ? "font-semibold text-rose-500" : "text-slate-400"}">${pct(fraccion)} usado</div>
      </div>
    </div>
    ${barraProgreso(fraccion, estadoTotal)}`;
}

export function iniciar() {
  // Guardar un presupuesto de una categoría que ya tiene uno este mes actualiza su límite (lo resuelve la API).
  $("#budForm").addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    const d = datosFormulario(e.target);
    await api("/budgets", { method: "POST", body: { categoryId: +d.categoryId, limit: +d.limit, year: estado.anio, month: estado.mes } });
    e.target.limit.value = "";
    avisar("Presupuesto guardado");
    await cargar();
  }));

  $("#copyBudgets").addEventListener("click", protegido(async () => {
    const r = await api(`/budgets/copy-previous?year=${estado.anio}&month=${estado.mes}`, { method: "POST" });
    avisar(r.copied ? `${r.copied} presupuestos copiados` : "No había nada nuevo que copiar");
    await cargar();
  }));

  $("#budList").addEventListener("click", protegido(async (e) => {
    const borrar = e.target.closest("[data-del-budget]");
    if (borrar) {
      await api(`/budgets/${borrar.dataset.delBudget}`, { method: "DELETE" });
      await cargar();
    }
  }));
}
