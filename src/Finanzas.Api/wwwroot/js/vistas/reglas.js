// Reglas de categorización automática (dentro de la pestaña "Categorías").
// Una regla asigna una categoría a los movimientos cuya descripción contiene, empieza por o es igual a un texto.
import { api } from "../nucleo/api.js";
import { $, datosFormulario, esc, opciones, rellenarSelect, vacio } from "../nucleo/dom.js";
import { estado } from "../nucleo/estado.js";
import { ETIQUETAS } from "../nucleo/formato.js";
import { avisar, protegido } from "../nucleo/notificaciones.js";
import { icono } from "../componentes/iconos.js";

let temporizadorPrueba;

export async function cargar() {
  rellenarSelect($("#ruleForm").categoryId, opciones(estado.categorias, (c) => `${c.name} (${c.kind})`));
  const lista = await api("/rules");
  $("#ruleList").innerHTML = lista.length ? lista.map(fila).join("") : vacio("Aún no hay reglas.");
}

const fila = (r) => `
  <div class="flex items-center gap-3 py-2.5 ${r.enabled ? "" : "opacity-50"}">
    <span class="num w-12 shrink-0 text-xs text-slate-400" title="Prioridad: menor número = se evalúa antes">#${r.priority}</span>
    <div class="min-w-0 flex-1 text-sm">
      Si la descripción <span class="text-slate-400">${ETIQUETAS.coincidencia[r.matchType]}</span>
      <b class="text-slate-800">«${esc(r.pattern)}»</b> →
      <span class="inline-flex items-center gap-1 font-semibold" style="color:${esc(r.categoryColor)}">
        <span class="size-2 rounded-full" style="background:${esc(r.categoryColor)}"></span>${esc(r.categoryName)}</span>
    </div>
    <button class="icon-btn" data-toggle-rule="${r.id}" title="${r.enabled ? "Desactivar" : "Activar"}">${icono(r.enabled ? "pausa" : "reanudar", "size-4")}</button>
    <button class="icon-btn hover:!text-rose-600" data-del-rule="${r.id}" title="Eliminar">${icono("cerrar", "size-4")}</button>
  </div>`;

export function iniciar() {
  $("#ruleForm").addEventListener("submit", protegido(async (e) => {
    e.preventDefault();
    const d = datosFormulario(e.target);
    await api("/rules", {
      method: "POST",
      body: { pattern: d.pattern, matchType: d.matchType, categoryId: +d.categoryId, priority: +(d.priority ?? 100), enabled: true },
    });
    e.target.pattern.value = "";
    avisar("Regla creada");
    await cargar();
  }));

  $("#ruleList").addEventListener("click", protegido(async (e) => {
    const borrar = e.target.closest("[data-del-rule]"), alternar = e.target.closest("[data-toggle-rule]");
    if (borrar) {
      await api(`/rules/${borrar.dataset.delRule}`, { method: "DELETE" });
      await cargar();
    }
    if (alternar) {
      // La API no tiene un endpoint de activar/desactivar: se reenvía la regla completa con Enabled invertido.
      const regla = (await api("/rules")).find((r) => r.id === +alternar.dataset.toggleRule);
      if (regla) {
        await api(`/rules/${regla.id}`, {
          method: "PUT",
          body: { pattern: regla.pattern, matchType: regla.matchType, categoryId: regla.categoryId, priority: regla.priority, enabled: !regla.enabled },
        });
        await cargar();
      }
    }
  }));

  $("#applyRules").addEventListener("click", protegido(async () => {
    const r = await api("/rules/apply", { method: "POST" });
    avisar(r.categorized ? `${r.categorized} movimientos categorizados` : "No había movimientos que categorizar");
  }));

  // Prueba en vivo: muestra qué regla se aplicaría a lo que se escribe.
  $("#ruleTestInput").addEventListener("input", (e) => {
    clearTimeout(temporizadorPrueba);
    const texto = e.target.value.trim();
    if (!texto) return ($("#ruleTestResult").textContent = "");
    temporizadorPrueba = setTimeout(protegido(async () => {
      const r = await api(`/rules/test?description=${encodeURIComponent(texto)}`);
      $("#ruleTestResult").innerHTML = r.categoryName
        ? `→ <b class="text-brand-700">${esc(r.categoryName)}</b>`
        : "Ninguna regla coincide";
    }), 250);
  });
}
