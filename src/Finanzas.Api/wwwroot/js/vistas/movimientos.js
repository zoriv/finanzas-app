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
import * as adjuntos from "./adjuntos.js";

/** Movimientos mostrados (todas las páginas cargadas), para rellenar el formulario al pulsar "editar" sin otra petición. */
let cache = [];
/** Cursor de la página siguiente (null si no hay más) y filtro con el que se obtuvo. */
let siguiente = null, consultaActual = "";
/** Número de la última carga: si llegan respuestas desordenadas (búsqueda rápida), se descartan las antiguas. */
let peticion = 0;
let temporizadorBusqueda;

/** Movimientos por página. 50 llenan la pantalla de sobra y la respuesta sigue siendo pequeña. */
const TAMANO_PAGINA = 50;

const form = () => $("#txForm");

export async function cargar() {
  rellenarSelects();
  importar.rellenarCuentas();
  if (!form().date.value) form().date.value = hoyIso();

  const consulta = parametrosFiltro(), estaPeticion = ++peticion;
  $("#exportCsv").href = `/api/transactions/export.csv${consulta ? `?${consulta}` : ""}`;
  const [pagina, gasto] = await Promise.all([
    pedirPagina(consulta, null),
    api(`/spending/monthly?year=${estado.anio}&month=${estado.mes}`),
  ]);
  if (estaPeticion !== peticion) return; // ya hay una carga más reciente en marcha
  consultaActual = consulta;
  cache = pagina.items;
  pintarPagina(pagina);
  pintarAcumulado(gasto);
}

/** GET /api/transactions/page con los filtros y el cursor indicados. */
function pedirPagina(consulta, cursor) {
  const p = new URLSearchParams(consulta);
  p.set("size", TAMANO_PAGINA);
  if (cursor) p.set("cursor", cursor);
  return api(`/transactions/page?${p}`);
}

/** Pinta la lista con todo lo cargado, el resumen del filtro y el botón "Cargar más". */
function pintarPagina(pagina) {
  siguiente = pagina.nextCursor;
  $("#txList").innerHTML = listaMovimientos(cache, true);
  const n = pagina.total;
  $("#txSummary").textContent = n === 0 ? "" :
    `${n} ${n === 1 ? "movimiento" : "movimientos"} · ingresos ${dinero(pagina.totalIncome)} · gastos ${dinero(pagina.totalExpenses)}` +
    (n > cache.length ? ` · mostrando ${cache.length}` : "");
  $("#txMore").classList.toggle("hidden", !siguiente);
  $("#txMore").textContent = `Cargar más (${Math.min(TAMANO_PAGINA, n - cache.length)} de ${n - cache.length} restantes)`;
}

/** Añade la página siguiente a la lista. */
async function cargarMas() {
  if (!siguiente) return;
  const estaPeticion = peticion;
  const pagina = await pedirPagina(consultaActual, siguiente);
  if (estaPeticion !== peticion) return; // los filtros cambiaron mientras tanto
  cache = cache.concat(pagina.items);
  pintarPagina(pagina);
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
  $("#txMore").addEventListener("click", protegido(cargarMas));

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
    const adjuntosBtn = e.target.closest("[data-attach-tx]");
    if (adjuntosBtn) await adjuntos.abrir(+adjuntosBtn.dataset.attachTx, cargar);
  }));
  adjuntos.iniciar();

  fijarTipo("Gasto");
  importar.iniciar(cargar);
}
