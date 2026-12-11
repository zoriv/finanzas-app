// Vista "Movimientos": alta y edición, filtros, búsqueda y exportación a CSV.
// La importación de extractos vive en la misma pestaña pero en su propio módulo (importar.js).
import { api } from "../nucleo/api.js";
import { $, $$, datosFormulario, hoyIso, opciones, rellenarSelect } from "../nucleo/dom.js";
import { categoriasDe, cuentasActivas, estado, rangoDelMes } from "../nucleo/estado.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import { dinero, nombreMes } from "../nucleo/formato.js";
import { graficoAcumulado } from "../componentes/graficos.js";
import { listaMovimientos, marcarSegmento } from "../componentes/listas.js";
import * as importar from "./importar.js";

/** Últimos movimientos cargados, para rellenar el formulario al pulsar "editar" sin otra petición. */
let cache = [];
let temporizadorBusqueda;

const form = () => $("#txForm");

export async function cargar() {
  rellenarSelects();
  importar.rellenarCuentas();
  if (!form().date.value) form().date.value = hoyIso();

  const consulta = parametrosFiltro();
  $("#exportCsv").href = `/api/transactions/export.csv${consulta ? `?${consulta}` : ""}`;
  const [movimientos, gasto] = await Promise.all([
    api(`/transactions${consulta ? `?${consulta}` : ""}`),
    api(`/spending/monthly?year=${estado.anio}&month=${estado.mes}`),
  ]);
  cache = movimientos;
  $("#txList").innerHTML = listaMovimientos(cache, true);
  pintarAcumulado(gasto);
}

/** Tarjeta de gasto acumulado del mes seleccionado, con el presupuesto total y la proyección a fin de mes. */
function pintarAcumulado(g) {
  const diasDelMes = new Date(g.year, g.month, 0).getDate();
  $("#cumulativeChart").innerHTML = graficoAcumulado(g.days, g.totalBudget, diasDelMes);
  $("#cumulativeTotal").textContent = dinero(g.totalExpenses);
  const partes = [nombreMes(g.year, g.month)];
  // La línea es la suma de los presupuestos, que pueden no cubrir todas las categorías (p. ej. el alquiler):
  // por eso se informa de ella sin afirmar que "sobra" o "falta" dinero. El detalle está en la pestaña Presupuestos.
  if (g.totalBudget > 0) partes.push(`tus presupuestos del mes suman ${dinero(g.totalBudget)}`);
  // Solo se muestra la proyección si el mes está en curso (difiere del total).
  if (g.projectedExpenses !== g.totalExpenses) partes.push(`a este ritmo terminarás en ${dinero(g.projectedExpenses)}`);
  $("#cumulativeInfo").textContent = partes.join(" · ");
}

function rellenarSelects() {
  const f = form();
  rellenarSelect(f.accountId, opciones(cuentasActivas(), (a) => a.name));
  rellenarSelect(f.targetAccountId, opciones(cuentasActivas(), (a) => `→ ${a.name}`, "Cuenta destino"));
  actualizarCategorias();
  rellenarSelect($("#fAccount"), opciones(estado.cuentas, (a) => a.name, "Todas las cuentas"));
  rellenarSelect($("#fCategory"), opciones(estado.categorias, (c) => `${c.name} (${c.kind})`, "Todas las categorías"));
}

/** Parámetros de consulta según los filtros visibles (mes, cuenta, categoría y texto). */
function parametrosFiltro() {
  const p = new URLSearchParams();
  if ($("#fMonth").checked) {
    const { desde, hasta } = rangoDelMes();
    p.set("from", desde);
    p.set("to", hasta);
  }
  if ($("#fAccount").value) p.set("accountId", $("#fAccount").value);
  if ($("#fCategory").value) p.set("categoryId", $("#fCategory").value);
  if ($("#fQ").value.trim()) p.set("q", $("#fQ").value.trim());
  return p.toString();
}

/** Cambia el tipo del formulario y muestra u oculta los campos que dependen de él. */
function fijarTipo(tipo) {
  const f = form();
  f.type.value = tipo;
  marcarSegmento($$("#txTypeSwitch [data-type]"), (b) => b.dataset.type === tipo);
  actualizarCategorias();
}

/** Las transferencias no llevan categoría; los ingresos solo admiten categorías de ingreso y viceversa. */
function actualizarCategorias() {
  const f = form(), tipo = f.type.value;
  const deTipo = categoriasDe(tipo === "Ingreso" ? "Ingreso" : "Gasto");
  rellenarSelect(f.categoryId, opciones(deTipo, (c) => c.name, "Sin categoría (usar reglas)"));
  $$(".only-transfer", f).forEach((e) => e.classList.toggle("hidden", tipo !== "Transferencia"));
  $$(".no-transfer", f).forEach((e) => e.classList.toggle("hidden", tipo === "Transferencia"));
}

/** Vuelve al modo "nuevo movimiento" conservando la fecha (suele repetirse al meter varios seguidos). */
function reiniciarFormulario() {
  const f = form(), fechaAnterior = f.date.value;
  f.reset();
  f.id.value = "";
  f.date.value = fechaAnterior;
  $("#txCancel").hidden = true;
  $("#txFormTitle").textContent = "Nuevo movimiento";
  f.querySelector("[type=submit]").textContent = "Guardar movimiento";
  fijarTipo("Gasto");
}

function editar(id) {
  const t = cache.find((x) => x.id === id), f = form();
  if (!t) return;
  f.id.value = t.id;
  fijarTipo(t.type);
  f.amount.value = t.amount;
  f.date.value = t.date;
  f.accountId.value = t.accountId;
  f.targetAccountId.value = t.targetAccountId ?? "";
  f.categoryId.value = t.categoryId ?? "";
  f.description.value = t.description;
  $("#txCancel").hidden = false;
  $("#txFormTitle").textContent = "Editar movimiento";
  f.querySelector("[type=submit]").textContent = "Actualizar";
  f.scrollIntoView({ behavior: "smooth", block: "center" });
}

/** Conecta los eventos de la vista. Se llama una sola vez al arrancar. */
export function iniciar() {
  $$("#txTypeSwitch [data-type]").forEach((b) => b.addEventListener("click", () => fijarTipo(b.dataset.type)));
  $("#txCancel").addEventListener("click", reiniciarFormulario);

  // La búsqueda espera 250 ms tras la última tecla para no lanzar una petición por cada pulsación.
  $("#fQ").addEventListener("input", () => {
    clearTimeout(temporizadorBusqueda);
    temporizadorBusqueda = setTimeout(protegido(cargar), 250);
  });
  ["#fAccount", "#fCategory", "#fMonth"].forEach((s) => $(s).addEventListener("change", protegido(cargar)));

  form().addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    const d = datosFormulario(e.target), esTransferencia = d.type === "Transferencia";
    const cuerpo = {
      accountId: +d.accountId, type: d.type, amount: +d.amount, date: d.date, description: d.description,
      categoryId: !esTransferencia && d.categoryId ? +d.categoryId : null,
      targetAccountId: esTransferencia && d.targetAccountId ? +d.targetAccountId : null,
    };
    if (d.id) await api(`/transactions/${d.id}`, { method: "PUT", body: cuerpo });
    else await api("/transactions", { method: "POST", body: cuerpo });
    avisar(d.id ? "Movimiento actualizado" : "Movimiento guardado");
    reiniciarFormulario();
    await cargar();
  }));

  // Delegación de eventos: un único manejador para los botones de todas las filas.
  $("#txList").addEventListener("click", protegido(async (e) => {
    const borrar = e.target.closest("[data-del-tx]"), editarBtn = e.target.closest("[data-edit-tx]");
    if (borrar && confirm("¿Eliminar este movimiento?")) {
      await api(`/transactions/${borrar.dataset.delTx}`, { method: "DELETE" });
      avisar("Movimiento eliminado");
      await cargar();
    }
    if (editarBtn) editar(+editarBtn.dataset.editTx);
  }));

  fijarTipo("Gasto");
  importar.iniciar(cargar);
}
