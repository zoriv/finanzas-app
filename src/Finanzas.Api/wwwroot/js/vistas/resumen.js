// Vista "Resumen": patrimonio, ingresos y gastos del mes, gráficos, cuentas, próximos recurrentes y últimos movimientos.
import { api } from "../nucleo/api.js";
import { $, esc, vacio } from "../nucleo/dom.js";
import { estado } from "../nucleo/estado.js";
import { dinero, dineroRedondo, fecha, importeConSigno, pct } from "../nucleo/formato.js";
import { donut, graficoDias, graficoPatrimonio, graficoTendencia } from "../componentes/graficos.js";
import { filaCuenta, listaMovimientos, listaPresupuestos } from "../componentes/listas.js";

/** Pinta el resumen del mes seleccionado con una sola llamada a GET /api/dashboard. */
export async function cargar() {
  const d = await api(`/dashboard?year=${estado.anio}&month=${estado.mes}`);

  // Variación del patrimonio en el periodo mostrado (primer y último punto del histórico).
  const historico = d.netWorthHistory;
  const variacion = historico.at(-1).value - historico[0].value;
  $("#kNetWorth").textContent = dineroRedondo(d.netWorth);
  $("#kNetWorthDelta").textContent = `${variacion >= 0 ? "+" : "−"}${dineroRedondo(Math.abs(variacion))}`;
  $("#kNetWorthDelta").className = `num text-3xl font-extrabold ${variacion >= 0 ? "text-mint-500" : "text-rose-500"}`;

  $("#kIncome").textContent = dinero(d.month.income);
  $("#kExpenses").textContent = dinero(d.month.expenses);
  $("#kNet").textContent = dinero(d.month.net);
  $("#kRate").textContent = d.month.income ? `Tasa de ahorro ${pct(d.month.savingsRate)}` : "";

  $("#netWorthChart").innerHTML = graficoPatrimonio(historico);
  $("#catDonut").innerHTML = donut(d.expensesByCategory);
  $("#trendChart").innerHTML = graficoTendencia(d.trend);
  // Los últimos 7 días son siempre hasta hoy, sea cual sea el mes seleccionado.
  $("#last7Chart").innerHTML = graficoDias(d.lastSevenDays);
  $("#last7Total").textContent = dinero(d.lastSevenDays.reduce((total, dia) => total + dia.expenses, 0));
  $("#dashBudgets").innerHTML = listaPresupuestos(d.budgets.slice(0, 4), false);
  $("#dashAccounts").innerHTML = d.accounts.length ? d.accounts.map(filaCuenta).join("") : vacio("Sin cuentas.");
  $("#dashUpcoming").innerHTML = proximos(d.upcoming);
  $("#dashRecent").innerHTML = listaMovimientos(d.recent, false);
}

/** Lista compacta de los próximos movimientos recurrentes. */
function proximos(lista) {
  if (!lista.length) return vacio("Nada previsto en los próximos 30 días.");
  return lista.map((u) => `
    <div class="flex items-center justify-between gap-3 text-sm">
      <div class="min-w-0">
        <div class="truncate font-medium text-slate-700">${esc(u.description)}</div>
        <div class="text-xs text-slate-400">${fecha(u.date)}</div>
      </div>
      <div class="num shrink-0 font-semibold ${u.type === "Ingreso" ? "text-mint-500" : "text-slate-900"}">${importeConSigno(u.type, u.amount)}</div>
    </div>`).join("");
}
