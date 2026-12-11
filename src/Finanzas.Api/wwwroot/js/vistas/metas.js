// Vista "Metas": objetivos de ahorro con progreso, aportaciones y retiradas.
import { api } from "../nucleo/api.js";
import { $, datosFormulario, esc, vacio } from "../nucleo/dom.js";
import { dinero, dineroRedondo, fecha, pct } from "../nucleo/formato.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import { barraProgreso } from "../componentes/graficos.js";
import { icono } from "../componentes/iconos.js";

export async function cargar() {
  const metas = await api("/goals");
  $("#goalList").innerHTML = metas.length
    ? metas.map(tarjeta).join("")
    : `<div class="card sm:col-span-2 lg:col-span-3">${vacio("Aún no tienes metas de ahorro.")}</div>`;
}

const tarjeta = (g) => `
  <div class="card flex flex-col">
    <div class="flex items-start justify-between">
      <div>
        <div class="eyebrow">${g.completed ? "¡Conseguido!" : "En camino"}</div>
        <h3 class="mt-1 text-lg font-bold text-slate-900">${esc(g.name)}</h3>
      </div>
      <button class="icon-btn hover:!text-rose-600" data-del-goal="${g.id}" title="Eliminar">${icono("cerrar", "size-4")}</button>
    </div>
    <div class="mt-4 flex items-end justify-between">
      <div class="num text-2xl font-extrabold text-slate-900">${dineroRedondo(g.currentAmount)}</div>
      <div class="num text-sm text-slate-400">de ${dineroRedondo(g.targetAmount)}</div>
    </div>
    <div class="mt-3">${barraProgreso(g.progress)}</div>
    <div class="mt-3 space-y-1 text-xs text-slate-500">
      <div>${pct(g.progress)} completado</div>
      ${g.deadline ? `<div>Fecha límite: ${fecha(g.deadline)}</div>` : ""}
      ${g.monthlyNeeded ? `<div class="font-semibold text-brand-600">Ahorra ${dinero(g.monthlyNeeded)}/mes para llegar</div>` : ""}
    </div>
    <div class="mt-auto pt-5">
      <input type="number" step="0.01" min="0.01" placeholder="Importe (€)" data-amount="${g.id}" class="field w-full" aria-label="Importe para ${esc(g.name)}">
      <div class="mt-2 grid grid-cols-2 gap-2">
        <button class="btn-primary" data-contrib="${g.id}">Aportar</button>
        <button class="btn-soft" data-withdraw="${g.id}">Retirar</button>
      </div>
    </div>
  </div>`;

export function iniciar() {
  $("#goalForm").addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    const d = datosFormulario(e.target);
    await api("/goals", {
      method: "POST",
      body: { name: d.name, targetAmount: +d.targetAmount, currentAmount: +(d.currentAmount ?? 0), deadline: d.deadline },
    });
    e.target.reset();
    avisar("Meta creada");
    await cargar();
  }));

  $("#goalList").addEventListener("click", protegido(async (e) => {
    const aportar = e.target.closest("[data-contrib]"), retirar = e.target.closest("[data-withdraw]");
    const borrar = e.target.closest("[data-del-goal]");
    const id = aportar?.dataset.contrib ?? retirar?.dataset.withdraw;
    if (id) {
      const importe = +$(`[data-amount="${id}"]`).value;
      if (!importe || importe < 0) return avisar("Indica un importe positivo", true);
      // La API recibe un único importe: positivo para aportar y negativo para retirar.
      await api(`/goals/${id}/contribute`, { method: "POST", body: { amount: retirar ? -importe : importe } });
      avisar(retirar ? "Retirada registrada" : "Aportación registrada");
      await cargar();
    }
    if (borrar && confirm("¿Eliminar esta meta?")) {
      await api(`/goals/${borrar.dataset.delGoal}`, { method: "DELETE" });
      await cargar();
    }
  }));
}
