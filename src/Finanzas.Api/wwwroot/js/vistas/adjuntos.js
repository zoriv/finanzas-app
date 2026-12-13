// Tickets y facturas de un movimiento, en un diálogo (<dialog id="attachDialog"> en index.html).
//   GET    /api/transactions/{id}/attachments   lista
//   POST   /api/transactions/{id}/attachments   sube (multipart, campo "file"; JPG, PNG, WebP o PDF de hasta 5 MB)
//   GET    /api/attachments/{id}                ver o descargar
//   DELETE /api/attachments/{id}                eliminar
import { api } from "../nucleo/api.js";
import { $, esc, vacio } from "../nucleo/dom.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import { icono } from "../componentes/iconos.js";

const MAX_BYTES = 5 * 1024 * 1024;

let movimientoId = 0;
/** Se llama al cerrar si hubo cambios, para que la lista de movimientos actualice el contador del clip. */
let alCambiar = async () => {};
let huboCambios = false;

/** "2,4 MB", "830 KB". */
const tamano = (bytes) => bytes >= 1024 * 1024
  ? `${(bytes / 1024 / 1024).toLocaleString("es-ES", { maximumFractionDigits: 1 })} MB`
  : `${Math.max(1, Math.round(bytes / 1024))} KB`;

async function pintar() {
  const lista = await api(`/transactions/${movimientoId}/attachments`);
  $("#attachList").innerHTML = lista.length ? lista.map((a) => {
    const esImagen = a.contentType.startsWith("image/");
    const url = `/api/attachments/${a.id}`;
    // Las imágenes muestran una miniatura y se abren en otra pestaña; los PDF se descargan (ver AttachmentEndpoints).
    return `<div class="flex items-center gap-3 py-2">
      <a href="${url}" target="_blank" rel="noopener" class="grid size-12 shrink-0 place-items-center overflow-hidden rounded bg-slate-100 text-slate-500">
        ${esImagen ? `<img src="${url}" alt="" loading="lazy" class="size-full object-cover">` : icono("documento", "size-6")}</a>
      <div class="min-w-0 flex-1">
        <a href="${url}" target="_blank" rel="noopener" class="block truncate font-semibold text-slate-800 hover:underline">${esc(a.fileName)}</a>
        <div class="text-xs text-slate-400">${tamano(a.size)} · ${new Date(a.uploadedAt).toLocaleDateString("es-ES")}</div>
      </div>
      <a class="icon-btn" href="${url}?download=true" title="Descargar" aria-label="Descargar ${esc(a.fileName)}">${icono("descargar", "size-4")}</a>
      <button type="button" class="icon-btn hover:!text-rose-600" data-del-attach="${a.id}" title="Eliminar" aria-label="Eliminar ${esc(a.fileName)}">${icono("papelera", "size-4")}</button>
    </div>`;
  }).join("") : vacio("Este movimiento no tiene tickets ni facturas.");
}

/** Abre el diálogo para el movimiento `id`. `recargar` se llama al cerrarlo si se subió o borró algo. */
export async function abrir(id, recargar) {
  movimientoId = id;
  alCambiar = recargar;
  huboCambios = false;
  $("#attachList").innerHTML = "";
  await pintar();
  $("#attachDialog").showModal();
}

/**
 * Sube los archivos uno a uno y devuelve cuántos se han guardado. Si uno falla (formato no admitido…) se para y el
 * error llega al aviso, pero la lista se repinta igualmente para que aparezcan los que sí se guardaron antes.
 */
async function subir(archivos) {
  let guardados = 0;
  try {
    for (const archivo of archivos) {
      // Se comprueba también aquí para no subir 20 MB para nada; el servidor vuelve a comprobarlo todo.
      if (archivo.size > MAX_BYTES) {
        avisar(`«${archivo.name}» supera el máximo de 5 MB.`, true);
        continue;
      }
      const datos = new FormData();
      datos.append("file", archivo);
      await api(`/transactions/${movimientoId}/attachments`, { method: "POST", body: datos });
      huboCambios = true;
      guardados++;
    }
  } finally {
    await pintar();
  }
  return guardados;
}

export function iniciar() {
  const dialogo = $("#attachDialog");
  $("#attachClose").addEventListener("click", () => dialogo.close());
  dialogo.addEventListener("close", () => { if (huboCambios) alCambiar(); });

  $("#attachInput").addEventListener("change", protegido(async (e) => {
    const archivos = [...e.target.files];
    e.target.value = ""; // permite volver a elegir el mismo archivo
    if (await subir(archivos)) avisar("Adjunto guardado");
  }));

  // Arrastrar y soltar sobre el diálogo.
  dialogo.addEventListener("dragover", (e) => { e.preventDefault(); $("#attachDrop").classList.add("!border-brand-500"); });
  dialogo.addEventListener("dragleave", () => $("#attachDrop").classList.remove("!border-brand-500"));
  dialogo.addEventListener("drop", protegido(async (e) => {
    e.preventDefault();
    $("#attachDrop").classList.remove("!border-brand-500");
    if (await subir([...e.dataTransfer.files])) avisar("Adjunto guardado");
  }));

  $("#attachList").addEventListener("click", protegido(async (e) => {
    const borrar = e.target.closest("[data-del-attach]");
    if (!borrar || !confirm("¿Eliminar este adjunto?")) return;
    await api(`/attachments/${borrar.dataset.delAttach}`, { method: "DELETE" });
    huboCambios = true;
    avisar("Adjunto eliminado");
    await pintar();
  }));
}
