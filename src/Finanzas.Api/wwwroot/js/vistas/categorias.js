// Vista "Categorías": lista, alta y borrado. Las reglas automáticas se pintan debajo (reglas.js).
import { api } from "../nucleo/api.js";
import { $, datosFormulario, esc, vacio } from "../nucleo/dom.js";
import { estado } from "../nucleo/estado.js";
import { refrescar } from "../nucleo/navegacion.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import * as reglas from "./reglas.js";
import { icono } from "../componentes/iconos.js";

export async function cargar() {
  $("#catList").innerHTML = estado.categorias.map((c) => `
    <div class="flex items-center gap-3 rounded-2xl border border-slate-100 bg-slate-50 p-3">
      <span class="size-9 shrink-0 rounded-xl" style="background:${esc(c.color)}"></span>
      <div class="min-w-0 flex-1"><div class="truncate font-semibold text-slate-800">${esc(c.name)}</div>
        <div class="text-xs ${c.kind === "Ingreso" ? "text-mint-500" : "text-slate-400"}">${c.kind}</div></div>
      <button class="icon-btn hover:!text-rose-600" data-del-cat="${c.id}" title="Eliminar">${icono("cerrar", "size-4")}</button>
    </div>`).join("") || vacio("Sin categorías.");
  await reglas.cargar();
}

export function iniciar() {
  $("#catForm").addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    await api("/categories", { method: "POST", body: datosFormulario(e.target) });
    e.target.reset();
    avisar("Categoría creada");
    await refrescar();
  }));

  $("#catList").addEventListener("click", protegido(async (e) => {
    const borrar = e.target.closest("[data-del-cat]");
    if (borrar && confirm("¿Eliminar la categoría? Sus movimientos quedarán sin categoría y se borrarán sus reglas y presupuestos.")) {
      await api(`/categories/${borrar.dataset.delCat}`, { method: "DELETE" });
      avisar("Categoría eliminada");
      await refrescar();
    }
  }));

  reglas.iniciar();
}
