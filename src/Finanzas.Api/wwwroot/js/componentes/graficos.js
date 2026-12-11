// Gráficos SVG dibujados a mano, sin librerías externas (la CSP solo permite scripts propios).
// Cada función devuelve una cadena HTML/SVG lista para asignar a innerHTML.
import { esc, vacio } from "../nucleo/dom.js";
import { dinero, dineroRedondo, mesCorto, pct } from "../nucleo/formato.js";

/** Paleta azul/turquesa del diseño, para series categóricas (donut, mapa de calor). */
export const PALETA = ["#0d3bb5", "#2f5fe3", "#5b83ea", "#3fd1c0", "#8eaaf0", "#19b8a6", "#0a2668", "#b7caf7", "#7fe3d6"];

/**
 * Curva suave que pasa por todos los puntos (spline de Catmull-Rom convertida a curvas Bézier cúbicas).
 * @param {Array<[number, number]>} puntos Coordenadas [x, y] en el sistema del SVG.
 * @returns {string} Atributo `d` de un <path>.
 */
export function trazoSuave(puntos) {
  if (puntos.length < 2) return "";
  let d = `M${puntos[0][0]},${puntos[0][1]}`;
  for (let i = 0; i < puntos.length - 1; i++) {
    const p0 = puntos[i - 1] ?? puntos[i], p1 = puntos[i], p2 = puntos[i + 1], p3 = puntos[i + 2] ?? p2;
    const c1 = [p1[0] + (p2[0] - p0[0]) / 6, p1[1] + (p2[1] - p0[1]) / 6];
    const c2 = [p2[0] - (p3[0] - p1[0]) / 6, p2[1] - (p3[1] - p1[1]) / 6];
    d += ` C${c1[0]},${c1[1]} ${c2[0]},${c2[1]} ${p2[0]},${p2[1]}`;
  }
  return d;
}

/**
 * Gráfico de área del patrimonio, a sangre en la tarjeta azul del resumen.
 * Marca con una estrella el máximo del periodo (si no es el último punto) y con € el valor actual.
 * @param {Array<{year:number, month:number, value:number}>} puntos Patrimonio al cierre de cada mes.
 */
export function graficoPatrimonio(puntos) {
  const W = 800, H = 230, arriba = 30;
  const valores = puntos.map((p) => p.value);
  const min = Math.min(...valores), max = Math.max(...valores);
  // Margen vertical para que la curva no toque los bordes; si todos los valores son iguales, se usa el propio valor.
  const margen = (max - min || Math.abs(max) || 1) * 0.35;
  const bajo = min - margen, alto = max + margen * 0.6;
  const x = (i) => (W / (puntos.length - 1)) * i;
  const y = (v) => arriba + (H - arriba - 30) * (1 - (v - bajo) / (alto - bajo));
  const pts = puntos.map((p, i) => [x(i), y(p.value)]);
  const linea = trazoSuave(pts);
  const area = `${linea} L${W},${H} L0,${H} Z`;
  const ultimo = pts.at(-1), iMax = valores.indexOf(max);
  const dentro = (v) => Math.min(W - 26, Math.max(26, v)); // evita que los marcadores se corten en los bordes

  return `<svg viewBox="0 0 ${W} ${H}" class="block w-full" role="img" aria-label="Evolución del patrimonio">
    <defs>
      <linearGradient id="nwFill" x1="0" x2="0" y1="0" y2="1">
        <stop offset="0" stop-color="#1349d8"/><stop offset="1" stop-color="#0a2668"/>
      </linearGradient>
    </defs>
    <path d="${area}" fill="url(#nwFill)"/>
    <path d="${linea}" fill="none" stroke="#5b83ea" stroke-width="3"/>
    ${puntos.map((p, i) => `<text x="${Math.min(W - 24, Math.max(24, x(i)))}" y="${H - 10}" text-anchor="middle" font-size="13" fill="#b7caf7">${mesCorto(p.year, p.month)}</text>`).join("")}
    ${pts.map((p, i) => `<circle cx="${p[0]}" cy="${p[1]}" r="5" fill="#fff" stroke="#1349d8" stroke-width="2.5"><title>${mesCorto(puntos[i].year, puntos[i].month)}: ${dinero(puntos[i].value)}</title></circle>`).join("")}
    ${iMax === pts.length - 1 ? "" : `<g transform="translate(${dentro(pts[iMax][0])},${pts[iMax][1] - 26})">
      <circle r="16" fill="#3fd1c0"/><g transform="translate(-8 -8) scale(.667)" fill="#fff" stroke="#fff" stroke-width="1.5" stroke-linejoin="round"><path d="m12 3 2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17l-5.4 2.9 1-6.1-4.4-4.3 6.1-.9z"/></g><title>Máximo del periodo</title>
    </g>`}
    <g transform="translate(${Math.max(26, ultimo[0] - 26)},${ultimo[1] - 26})">
      <circle r="16" fill="#2f5fe3" stroke="#fff" stroke-width="2"/><text text-anchor="middle" dy="5" font-size="13" fill="#fff">€</text>
    </g>
  </svg>`;
}

/**
 * Donut de gasto por categoría con porcentajes sobre cada segmento (si ocupa al menos un 6 %) y leyenda.
 * @param {Array<{name:string, total:number}>} elementos Ordenados de mayor a menor.
 */
export function donut(elementos) {
  if (!elementos.length) return vacio("Sin gastos este mes.");
  const total = elementos.reduce((a, e) => a + e.total, 0);
  const R = 70, C = 2 * Math.PI * R, cx = 110, cy = 110;
  let acumulado = 0, segmentos = "", etiquetas = "";

  elementos.forEach((e, i) => {
    const fraccion = e.total / total, color = PALETA[i % PALETA.length];
    // Cada segmento es un círculo con trazo discontinuo: la longitud del trazo es su fracción del perímetro.
    segmentos += `<circle cx="${cx}" cy="${cy}" r="${R}" fill="none" stroke="${color}" stroke-width="34"
      stroke-dasharray="${fraccion * C} ${C}" stroke-dashoffset="${-acumulado * C}" transform="rotate(-90 ${cx} ${cy})">
      <title>${esc(e.name)}: ${dinero(e.total)} (${pct(fraccion)})</title></circle>`;
    if (fraccion >= 0.06) {
      const angulo = (acumulado + fraccion / 2) * 2 * Math.PI - Math.PI / 2;
      etiquetas += `<text x="${cx + Math.cos(angulo) * R}" y="${cy + Math.sin(angulo) * R + 4}" text-anchor="middle" font-size="11" font-weight="700" fill="#fff">${Math.round(fraccion * 100)}%</text>`;
    }
    acumulado += fraccion;
  });

  const leyenda = elementos.map((e, i) => `<li class="flex items-center justify-between gap-3 text-sm">
      <span class="flex items-center gap-2 truncate"><span class="size-2.5 shrink-0 rounded-full" style="background:${PALETA[i % PALETA.length]}"></span>${esc(e.name)}</span>
      <span class="num font-semibold text-slate-700">${dinero(e.total)}</span></li>`).join("");

  return `<svg viewBox="0 0 220 220" class="mx-auto w-52" role="img" aria-label="Gasto por categoría">${segmentos}${etiquetas}
      <text x="${cx}" y="${cy - 4}" text-anchor="middle" font-size="11" fill="#94a3b8">Total</text>
      <text x="${cx}" y="${cy + 16}" text-anchor="middle" font-size="17" font-weight="800" fill="#0f172a">${dineroRedondo(total)}</text></svg>
    <ul class="mt-5 space-y-2">${leyenda}</ul>`;
}

/**
 * Barras agrupadas de ingresos (azul) y gastos (turquesa) por mes.
 * @param {Array<{year:number, month:number, income:number, expenses:number}>} meses
 * @param {{ancho?: number, alto?: number}} [tamano] Tamaño del lienzo; el SVG se escala al contenedor.
 */
export function graficoTendencia(meses, { ancho = 320, alto = 200 } = {}) {
  const W = ancho, H = alto, M = { izq: 4, der: 4, arr: 10, abj: 26 };
  const max = Math.max(1, ...meses.flatMap((m) => [m.income, m.expenses]));
  const paso = (W - M.izq - M.der) / meses.length, anchoBarra = Math.min(14, paso / 3);
  const y = (v) => M.arr + (H - M.arr - M.abj) * (1 - v / max);

  let s = `<svg viewBox="0 0 ${W} ${H}" class="block w-full" role="img" aria-label="Ingresos y gastos por mes">`;
  [0.25, 0.5, 0.75, 1].forEach((f) => (s += `<line x1="0" x2="${W}" y1="${y(max * f)}" y2="${y(max * f)}" stroke="#eef2f7"/>`));
  meses.forEach((m, i) => {
    const cx = M.izq + paso * i + paso / 2;
    s += `<rect x="${cx - anchoBarra - 2}" y="${y(m.income)}" width="${anchoBarra}" height="${y(0) - y(m.income)}" rx="5" fill="#1349d8"><title>Ingresos ${mesCorto(m.year, m.month)}: ${dinero(m.income)}</title></rect>
      <rect x="${cx + 2}" y="${y(m.expenses)}" width="${anchoBarra}" height="${y(0) - y(m.expenses)}" rx="5" fill="#3fd1c0"><title>Gastos ${mesCorto(m.year, m.month)}: ${dinero(m.expenses)}</title></rect>
      <text x="${cx}" y="${H - 6}" text-anchor="middle" font-size="11" fill="#94a3b8">${mesCorto(m.year, m.month)}</text>`;
  });
  return s + `</svg><div class="mt-3 flex justify-center gap-5 text-xs text-slate-500">
    <span class="flex items-center gap-1.5"><span class="size-2.5 rounded-full bg-brand-600"></span>Ingresos</span>
    <span class="flex items-center gap-1.5"><span class="size-2.5 rounded-full bg-mint-400"></span>Gastos</span></div>`;
}

/**
 * Barra de progreso con mando circular, como los sliders del diseño. No es interactiva.
 * @param {number} fraccion Progreso de 0 a 1 (se recorta a ese rango).
 * @param {"Ok"|"Aviso"|"Superado"} [estado] Cambia el color: azul, ámbar o rojo.
 */
export function barraProgreso(fraccion, estado = "Ok") {
  const ancho = Math.min(100, Math.max(0, fraccion * 100));
  const relleno = estado === "Superado" ? "bg-rose-500" : estado === "Aviso" ? "bg-amber-400" : "bg-brand-600";
  const mando = estado === "Superado" ? "bg-rose-500" : estado === "Aviso" ? "bg-amber-400" : "bg-mint-400";
  return `<div class="track" role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${Math.round(ancho)}">
    <div class="absolute inset-y-0 left-0 rounded-full ${relleno}" style="width:${ancho}%"></div>
    <div class="absolute top-1/2 size-4 -translate-x-1/2 -translate-y-1/2 rounded-full ${mando} ring-4 ring-white shadow" style="left:${ancho}%"></div></div>`;
}

/**
 * Mapa de calor categoría × mes. La intensidad de cada celda es relativa al máximo de su fila,
 * para que se vea en qué meses se concentra el gasto de cada categoría.
 * @param {Array<{name:string, color:string, total:number, monthly:number[]}>} categorias
 * @param {number} anio Año del informe (para los nombres de mes).
 */
export function mapaDeCalor(categorias, anio) {
  if (!categorias.length) return vacio("Sin gastos este año.");
  const cabecera = Array.from({ length: 12 }, (_, i) => `<th class="px-1 py-2 text-center font-medium">${mesCorto(anio, i + 1)}</th>`).join("");
  const filas = categorias.map((c) => {
    const maxFila = Math.max(...c.monthly, 0.01);
    const celdas = c.monthly.map((v, i) => {
      // Opacidad mínima 0,08 para que una celda con poco gasto se distinga de una vacía.
      const alfa = v > 0 ? 0.08 + 0.92 * (v / maxFila) : 0;
      const texto = alfa > 0.55 ? "text-white" : "text-slate-600";
      return `<td class="p-0.5"><div class="num rounded-md px-1 py-1.5 text-center text-[11px] ${texto}"
        style="background:rgb(19 73 216 / ${alfa.toFixed(2)})" title="${esc(c.name)} · ${mesCorto(anio, i + 1)}: ${dinero(v)}">${v > 0 ? Math.round(v) : "·"}</div></td>`;
    }).join("");
    return `<tr><th class="whitespace-nowrap py-1 pr-3 text-left font-medium text-slate-700">
        <span class="mr-1.5 inline-block size-2.5 rounded-full" style="background:${esc(c.color)}"></span>${esc(c.name)}</th>
      ${celdas}<td class="num whitespace-nowrap pl-3 text-right font-bold text-slate-900">${dinero(c.total)}</td></tr>`;
  }).join("");
  return `<table class="w-full min-w-[720px] text-sm"><thead class="text-xs text-slate-400"><tr><th></th>${cabecera}<th class="pl-3 text-right font-medium">Total</th></tr></thead><tbody>${filas}</tbody></table>`;
}

/**
 * Barras verticales del gasto de cada día (p. ej. los últimos 7 días del resumen).
 * El día de mayor gasto se resalta en turquesa.
 * @param {Array<{date:string, expenses:number}>} dias
 */
export function graficoDias(dias) {
  if (!dias.length) return vacio("Sin datos.");
  const W = 320, H = 130, abajo = 22, arriba = 16;
  const max = Math.max(1, ...dias.map((d) => d.expenses));
  const paso = W / dias.length, anchoBarra = Math.min(26, paso * 0.6);
  const iMax = dias.findIndex((d) => d.expenses === max && max > 1);
  const y = (v) => arriba + (H - arriba - abajo) * (1 - v / max);

  let s = `<svg viewBox="0 0 ${W} ${H}" class="block w-full" role="img" aria-label="Gasto por día">`;
  dias.forEach((d, i) => {
    const cx = paso * i + paso / 2;
    const dia = new Date(`${d.date}T00:00:00`);
    const etiqueta = dia.toLocaleDateString("es-ES", { weekday: "short" }).replace(".", "");
    // Los días sin gasto muestran una barra mínima gris para que se vea que el día existe.
    const alto = Math.max(3, y(0) - y(d.expenses));
    s += `<rect x="${cx - anchoBarra / 2}" y="${y(0) - alto}" width="${anchoBarra}" height="${alto}" rx="5"
        fill="${d.expenses === 0 ? "#e2e8f0" : i === iMax ? "#3fd1c0" : "#1349d8"}">
        <title>${dia.toLocaleDateString("es-ES", { weekday: "long", day: "numeric", month: "long" })}: ${dinero(d.expenses)}</title></rect>
      ${d.expenses > 0 ? `<text x="${cx}" y="${y(0) - alto - 4}" text-anchor="middle" font-size="9" fill="#64748b">${Math.round(d.expenses)}</text>` : ""}
      <text x="${cx}" y="${H - 6}" text-anchor="middle" font-size="10" fill="#94a3b8">${etiqueta}</text>`;
  });
  return s + "</svg>";
}

/**
 * Área del gasto acumulado día a día con la línea del presupuesto total del mes.
 * El tramo por encima de la suma de presupuestos se pinta en rojo. Ojo: esa suma puede no cubrir todas las categorías.
 * @param {Array<{date:string, cumulative:number}>} dias  Días transcurridos del mes.
 * @param {number} presupuesto  Suma de presupuestos del mes (0 = sin línea).
 * @param {number} diasDelMes   Días totales del mes, para que el eje X abarque el mes entero.
 */
export function graficoAcumulado(dias, presupuesto, diasDelMes) {
  if (!dias.length) return vacio("Este mes aún no ha empezado.");
  const W = 800, H = 220, M = { izq: 8, der: 8, arr: 16, abj: 26 };
  const max = Math.max(1, presupuesto * 1.1, ...dias.map((d) => d.cumulative * 1.1));
  const x = (i) => M.izq + (W - M.izq - M.der) * (i / Math.max(1, diasDelMes - 1));
  const y = (v) => M.arr + (H - M.arr - M.abj) * (1 - v / max);
  const pts = dias.map((d, i) => [x(i), y(d.cumulative)]);
  // Línea escalonada: el acumulado sube de golpe el día del gasto, como un extracto.
  let linea = `M${pts[0][0]},${y(0)} L${pts[0][0]},${pts[0][1]}`;
  for (let i = 1; i < pts.length; i++) linea += ` L${pts[i][0]},${pts[i - 1][1]} L${pts[i][0]},${pts[i][1]}`;
  const area = `${linea} L${pts.at(-1)[0]},${y(0)} Z`;
  const superado = presupuesto > 0 && dias.at(-1).cumulative > presupuesto;
  const yPres = y(presupuesto);

  let s = `<svg viewBox="0 0 ${W} ${H}" class="block w-full" role="img" aria-label="Gasto acumulado del mes">
    <defs>
      <linearGradient id="cumFill" x1="0" x2="0" y1="0" y2="1">
        <stop offset="0" stop-color="${superado ? "#f43f5e" : "#1349d8"}" stop-opacity=".45"/>
        <stop offset="1" stop-color="${superado ? "#f43f5e" : "#1349d8"}" stop-opacity=".05"/>
      </linearGradient>
      <clipPath id="sobrePresupuesto"><rect x="0" y="0" width="${W}" height="${Math.max(0, yPres)}"/></clipPath>
    </defs>`;
  [0.25, 0.5, 0.75, 1].forEach((f) => (s += `<line x1="0" x2="${W}" y1="${y(max * f)}" y2="${y(max * f)}" stroke="#eef2f7"/>`));
  s += `<path d="${area}" fill="url(#cumFill)"/>
    <path d="${linea}" fill="none" stroke="#1349d8" stroke-width="2.5"/>`;
  if (presupuesto > 0) {
    // El tramo por encima del presupuesto se repinta en rojo recortando con clipPath.
    s += `<path d="${linea}" fill="none" stroke="#f43f5e" stroke-width="2.5" clip-path="url(#sobrePresupuesto)"/>
      <line x1="0" x2="${W}" y1="${yPres}" y2="${yPres}" stroke="#f43f5e" stroke-width="1.5" stroke-dasharray="6 5"/>
      <text x="${W - 8}" y="${yPres - 6}" text-anchor="end" font-size="12" font-weight="600" fill="#f43f5e">Suma de presupuestos ${dinero(presupuesto)}</text>`;
  }
  for (let dia = 1; dia <= diasDelMes; dia += dia === 1 ? 4 : 5)
    s += `<text x="${x(dia - 1)}" y="${H - 6}" text-anchor="middle" font-size="11" fill="#94a3b8">${dia}</text>`;
  const ultimo = pts.at(-1);
  s += `<circle cx="${ultimo[0]}" cy="${ultimo[1]}" r="5" fill="#fff" stroke="${superado ? "#f43f5e" : "#1349d8"}" stroke-width="2.5">
    <title>${dinero(dias.at(-1).cumulative)} gastado a día ${dias.length}</title></circle>`;
  return s + "</svg>";
}
