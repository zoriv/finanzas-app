// Importación de extractos bancarios en CSV, en dos pasos:
//   1. "Analizar": se envía el archivo a /api/import/preview y se muestra una tabla editable.
//   2. "Importar": se envían las filas marcadas a /api/import/confirm.
// El archivo se lee en el navegador (FileReader) y viaja como texto JSON: no hace falta multipart.
import { api } from "../nucleo/api.js";
import { $, $$, esc, opciones, rellenarSelect } from "../nucleo/dom.js";
import { categoriasDe, cuentasActivas } from "../nucleo/estado.js";
import { dinero, fecha } from "../nucleo/formato.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";

/** Tamaño máximo aceptado, igual que en el servidor (TransactionImportService.MaxContentLength). */
const TAMANO_MAXIMO = 2_000_000;

/** Vista previa actual: filas devueltas por la API y cuenta elegida. */
let vista = { filas: [], cuentaId: null };

export function rellenarCuentas() {
  rellenarSelect($("#importForm").accountId, opciones(cuentasActivas(), (a) => a.name));
}

/**
 * Lee el archivo como texto. Los bancos españoles a veces exportan en Windows-1252 (Latin-1):
 * si al leerlo como UTF-8 aparecen caracteres de reemplazo (�), se vuelve a leer con esa codificación.
 */
async function leerArchivo(archivo) {
  const leer = (codificacion) => new Promise((ok, fallo) => {
    const lector = new FileReader();
    lector.onload = () => ok(lector.result);
    lector.onerror = () => fallo(new Error("No se pudo leer el archivo."));
    lector.readAsText(archivo, codificacion);
  });
  const texto = await leer("utf-8");
  return texto.includes("�") ? leer("windows-1252") : texto;
}

function pintarVistaPrevia(resultado) {
  const nuevas = resultado.rows.filter((r) => !r.duplicate).length;
  const duplicadas = resultado.rows.length - nuevas;
  $("#importSummary").innerHTML = `
    <span class="rounded-full bg-brand-50 px-3 py-1 font-semibold text-brand-700">${resultado.rows.length} filas leídas</span>
    <span class="rounded-full bg-mint-300/30 px-3 py-1 font-semibold text-mint-500">${nuevas} nuevas</span>
    ${duplicadas ? `<span class="rounded-full bg-slate-100 px-3 py-1 text-slate-500">${duplicadas} ya existentes (desmarcadas)</span>` : ""}
    <span class="text-xs text-slate-400">Separador «${esc(resultado.delimiter === "\t" ? "tab" : resultado.delimiter)}»</span>`;

  const errores = $("#importErrors");
  errores.classList.toggle("hidden", !resultado.errors.length);
  errores.innerHTML = resultado.errors.length
    ? `<b>${resultado.errors.length} filas no se pudieron leer:</b><br>${resultado.errors.slice(0, 8).map(esc).join("<br>")}${resultado.errors.length > 8 ? "<br>…" : ""}`
    : "";

  // Cada fila ofrece solo las categorías de su tipo; la sugerida por las reglas viene preseleccionada.
  $("#importRows").innerHTML = resultado.rows.map((r, i) => {
    const categorias = categoriasDe(r.type === "Ingreso" ? "Ingreso" : "Gasto");
    const opcionesCat = `<option value="">Sin categoría</option>` + categorias
      .map((c) => `<option value="${c.id}" ${c.id === r.suggestedCategoryId ? "selected" : ""}>${esc(c.name)}</option>`).join("");
    return `<tr class="${r.duplicate ? "opacity-50" : ""}">
      <td class="p-2"><input type="checkbox" data-fila="${i}" ${r.duplicate ? "" : "checked"} class="accent-brand-600" aria-label="Importar fila ${r.line}"></td>
      <td class="whitespace-nowrap p-2 text-slate-500">${fecha(r.date)}</td>
      <td class="p-2 text-slate-800">${esc(r.description)}${r.duplicate ? ` <span class="text-xs text-slate-400">(duplicado)</span>` : ""}</td>
      <td class="p-2"><select data-cat="${i}" class="rounded-lg border border-slate-200 bg-white px-2 py-1 text-xs">${opcionesCat}</select></td>
      <td class="num whitespace-nowrap p-2 text-right font-semibold ${r.amount < 0 ? "text-slate-900" : "text-mint-500"}">${dinero(r.amount)}</td>
    </tr>`;
  }).join("");

  $("#importAll").checked = nuevas > 0;
  $("#importPreview").classList.remove("hidden");
}

function cancelar() {
  vista = { filas: [], cuentaId: null };
  $("#importPreview").classList.add("hidden");
  $("#importRows").innerHTML = "";
  $("#importForm").reset();
  rellenarCuentas();
}

/**
 * Conecta los eventos de la importación.
 * @param {() => Promise<void>} alTerminar Se llama tras importar, para recargar la lista de movimientos.
 */
export function iniciar(alTerminar) {
  $("#importForm").addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    const f = e.target, archivo = f.file.files[0];
    if (!archivo) return avisar("Elige un archivo CSV.", true);
    if (archivo.size > TAMANO_MAXIMO) return avisar("El archivo supera el tamaño máximo (2 MB).", true);

    const contenido = await leerArchivo(archivo);
    const resultado = await api("/import/preview", {
      method: "POST",
      body: { accountId: +f.accountId.value, content: contenido, options: { dateFormat: f.dateFormat.value || null } },
    });
    vista = { filas: resultado.rows, cuentaId: +f.accountId.value };
    if (!resultado.rows.length) return avisar("No se encontraron movimientos en el archivo.", true);
    pintarVistaPrevia(resultado);
  }));

  $("#importAll").addEventListener("change", (e) =>
    $$("#importRows [data-fila]").forEach((c) => (c.checked = e.target.checked)));

  $("#importCancel").addEventListener("click", cancelar);

  $("#importConfirm").addEventListener("click", protegido(async () => {
    const filas = $$("#importRows [data-fila]").filter((c) => c.checked).map((c) => {
      const i = +c.dataset.fila, r = vista.filas[i], categoria = $(`#importRows [data-cat="${i}"]`).value;
      return { date: r.date, description: r.description, amount: r.amount, categoryId: categoria ? +categoria : null };
    });
    if (!filas.length) return avisar("No hay filas seleccionadas.", true);

    const r = await api("/import/confirm", { method: "POST", body: { accountId: vista.cuentaId, rows: filas } });
    avisar(`${r.created} movimientos importados${r.skippedDuplicates ? `, ${r.skippedDuplicates} duplicados omitidos` : ""}`);
    cancelar();
    await alTerminar();
  }));
}
