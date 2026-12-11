// Vista "Informes": resumen anual con indicadores, gráfico mensual, mayores gastos y mapa de calor.
import { api } from "../nucleo/api.js";
import { $, esc, vacio } from "../nucleo/dom.js";
import { dinero, dineroRedondo, fecha, nombreMes, pct } from "../nucleo/formato.js";
import { protegido } from "../nucleo/notificaciones.js";
import { graficoTendencia, mapaDeCalor } from "../componentes/graficos.js";

/** Año mostrado. Es independiente del mes de la cabecera: un informe anual se consulta por año. */
let anio = new Date().getFullYear();

export async function cargar() {
  const anios = await api("/reports/years");
  if (!anios.includes(anio)) anio = anios[0];
  $("#reportYear").innerHTML = anios.map((a) => `<option ${a === anio ? "selected" : ""}>${a}</option>`).join("");
  $("#reportCsv").href = `/api/reports/annual.csv?year=${anio}`;

  const r = await api(`/reports/annual?year=${anio}`);
  $("#reportKpis").innerHTML = indicadores(r);
  $("#reportMonths").innerHTML = graficoTendencia(r.months, { ancho: 640, alto: 220 });
  $("#reportTop").innerHTML = r.topExpenses.length
    ? r.topExpenses.map((t) => `
      <div class="flex items-center justify-between gap-3 py-2 text-sm">
        <div class="min-w-0">
          <div class="truncate font-medium text-slate-700">${esc(t.description) || "Sin descripción"}</div>
          <div class="text-xs text-slate-400">${fecha(t.date)}${t.categoryName ? ` · ${esc(t.categoryName)}` : ""}</div>
        </div>
        <div class="num shrink-0 font-bold text-slate-900">${dinero(t.amount)}</div>
      </div>`).join("")
    : vacio("Sin gastos este año.");
  $("#reportHeatmap").innerHTML = mapaDeCalor(r.categories, r.year);
}

/** Cuatro tarjetas: ingresos, gastos, ahorro y mejor/peor mes, con la variación frente al año anterior. */
function indicadores(r) {
  const variacion = (v, subirEsBueno) => {
    if (v === null || v === undefined) return "";
    const bueno = subirEsBueno ? v >= 0 : v <= 0;
    return `<div class="num mt-1 text-xs font-semibold ${bueno ? "text-mint-500" : "text-rose-500"}">${v >= 0 ? "▲" : "▼"} ${pct(Math.abs(v))} vs ${r.year - 1}</div>`;
  };
  const tarjeta = (titulo, valor, extra = "") => `
    <div class="card"><div class="label">${titulo}</div>
      <div class="num mt-2 text-2xl font-extrabold text-slate-900">${valor}</div>${extra}</div>`;

  return [
    tarjeta("Ingresos", dineroRedondo(r.totalIncome), variacion(r.previousYear?.incomeChange, true)),
    tarjeta("Gastos", dineroRedondo(r.totalExpenses), variacion(r.previousYear?.expenseChange, false)),
    tarjeta("Ahorro", dineroRedondo(r.net),
      `<div class="mt-1 text-xs text-slate-400">Tasa ${pct(r.savingsRate)} · gasto medio ${dineroRedondo(r.averageMonthlyExpense)}/mes</div>`),
    tarjeta("Mejor mes", r.bestMonth ? nombreMes(r.year, r.bestMonth).split(" ")[0] : "—",
      r.worstMonth ? `<div class="mt-1 text-xs text-slate-400">Peor: ${nombreMes(r.year, r.worstMonth).split(" ")[0]}</div>` : ""),
  ].join("");
}

export function iniciar() {
  $("#reportYear").addEventListener("change", protegido(async (e) => {
    anio = +e.target.value;
    await cargar();
  }));
}
