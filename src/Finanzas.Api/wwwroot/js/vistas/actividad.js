// Registro de actividad en la pestaña Ajustes: qué se creó, cambió o borró y cuándo (GET /api/activity).
import { api } from "../nucleo/api.js";
import { $, esc } from "../nucleo/dom.js";
import { protegido } from "../nucleo/notificaciones.js";
import { icono } from "../componentes/iconos.js";

/** Cursor de la página siguiente (Id de la última entrada mostrada) o null si no hay más. */
let antesDe = null;

const ESTILO = {
  Creado: { icono: "crear", clases: "bg-mint-300/25 text-mint-500", verbo: "Creado" },
  Modificado: { icono: "editar", clases: "bg-brand-50 text-brand-600", verbo: "Modificado" },
  Borrado: { icono: "papelera", clases: "bg-rose-50 text-rose-600", verbo: "Borrado" },
};

const formatoFecha = new Intl.DateTimeFormat("es-ES", { day: "2-digit", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });

/**
 * "hace 5 min", "hace 3 h", "ayer"… para lo reciente; fecha completa para lo antiguo.
 * El servidor guarda la hora en UTC; el navegador la muestra en la zona horaria del usuario.
 */
function cuando(iso) {
  const fecha = new Date(iso.endsWith("Z") ? iso : `${iso}Z`);
  const minutos = Math.round((Date.now() - fecha) / 60000);
  if (minutos < 1) return "ahora mismo";
  if (minutos < 60) return `hace ${minutos} min`;
  if (minutos < 24 * 60) return `hace ${Math.round(minutos / 60)} h`;
  if (minutos < 48 * 60) return "ayer";
  return formatoFecha.format(fecha);
}

const fila = (e) => {
  const estilo = ESTILO[e.action] ?? ESTILO.Modificado;
  return `<li class="flex items-start gap-3 py-3">
    <span class="grid size-8 shrink-0 place-items-center rounded-lg ${estilo.clases}">${icono(estilo.icono, "size-4")}</span>
    <div class="min-w-0 flex-1">
      <div class="text-sm text-slate-800"><b>${esc(e.entityType)}</b> ${estilo.verbo.toLowerCase()}
        ${e.automatic ? `<span class="ml-1 inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-0.5 text-[10px] font-semibold text-slate-500">${icono("repetir", "size-3")} automático</span>` : ""}</div>
      <div class="truncate text-xs text-slate-500" title="${esc(e.summary)}">${esc(e.summary)}</div>
    </div>
    <time class="shrink-0 text-xs text-slate-400" datetime="${esc(e.at)}">${cuando(e.at)}</time>
  </li>`;
};

async function pedir(anterior) {
  const p = new URLSearchParams({ size: 20 });
  if (anterior) p.set("before", anterior);
  if ($("#activityType").value) p.set("type", $("#activityType").value);
  return api(`/activity?${p}`);
}

function pintar(pagina, anadir) {
  antesDe = pagina.nextBefore;
  const html = pagina.items.map(fila).join("");
  if (anadir) $("#activityList").insertAdjacentHTML("beforeend", html);
  else $("#activityList").innerHTML = html || `<li class="py-6 text-center text-sm text-slate-400">Todavía no hay actividad.</li>`;
  $("#activityMore").classList.toggle("hidden", !antesDe);
}

/** Primera página, al entrar en Ajustes o al cambiar el filtro. */
export async function cargar() {
  pintar(await pedir(null), false);
}

export function iniciar() {
  $("#activityType").addEventListener("change", protegido(cargar));
  $("#activityMore").addEventListener("click", protegido(async () => pintar(await pedir(antesDe), true)));
}
