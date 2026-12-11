"use strict";

const state = { year: new Date().getFullYear(), month: new Date().getMonth() + 1, view: "dashboard", accounts: [], categories: [] };
const $ = (s, el = document) => el.querySelector(s);
const $$ = (s, el = document) => [...el.querySelectorAll(s)];
const eur = new Intl.NumberFormat("es-ES", { style: "currency", currency: "EUR" });
const eur0 = new Intl.NumberFormat("es-ES", { style: "currency", currency: "EUR", maximumFractionDigits: 0 });
const money = (v, cur = "EUR") => cur === "EUR" ? eur.format(v) : new Intl.NumberFormat("es-ES", { style: "currency", currency: cur }).format(v);
const pct = v => new Intl.NumberFormat("es-ES", { style: "percent", maximumFractionDigits: 1 }).format(v);
const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const fmtDate = d => new Date(d + "T00:00:00").toLocaleDateString("es-ES", { day: "2-digit", month: "short", year: "numeric" });
const monthName = (y, m) => { const s = new Date(y, m - 1, 1).toLocaleDateString("es-ES", { month: "long", year: "numeric" }); return s[0].toUpperCase() + s.slice(1); };
const shortMonth = (y, m) => new Date(y, m - 1, 1).toLocaleDateString("es-ES", { month: "short" }).replace(".", "");
const typeLabel = { Corriente: "Corriente", Ahorro: "Ahorro", Efectivo: "Efectivo", TarjetaCredito: "Tarjeta de crédito", Inversion: "Inversión" };
const typeIcon = { Corriente: "🏦", Ahorro: "🐷", Efectivo: "💶", TarjetaCredito: "💳", Inversion: "📈" };
// Paleta azul/turquesa del diseño, usada en el donut
const PALETTE = ["#0d3bb5", "#2f5fe3", "#5b83ea", "#3fd1c0", "#8eaaf0", "#19b8a6", "#0a2668", "#b7caf7", "#7fe3d6"];
const empty = msg => `<div class="py-8 text-center text-sm text-slate-400">${esc(msg)}</div>`;

async function api(path, options = {}) {
  const res = await fetch("/api" + path, {
    headers: { "Content-Type": "application/json" }, ...options,
    body: options.body ? JSON.stringify(options.body) : undefined
  });
  if (res.status === 401) { showAuth(); throw new Error("Tu sesión ha caducado. Vuelve a iniciar sesión."); }
  if (res.status === 429) throw new Error("Demasiadas peticiones. Espera un momento.");
  if (!res.ok) {
    let msg = `Error ${res.status}`;
    try { const p = await res.json(); msg = Object.values(p.errors ?? {}).flat().join(" ") || p.title || msg; } catch { }
    throw new Error(msg);
  }
  return res.status === 204 ? null : res.json();
}

function toast(msg, error = false) {
  const t = $("#toast");
  t.textContent = msg;
  t.classList.toggle("bg-rose-600", error); t.classList.toggle("bg-slate-900", !error);
  t.classList.add("opacity-100");
  clearTimeout(toast.timer); toast.timer = setTimeout(() => t.classList.remove("opacity-100"), 2800);
}

const guard = fn => async (...args) => { try { await fn(...args); } catch (e) { toast(e.message, true); } };

function formData(form) {
  const o = Object.fromEntries(new FormData(form));
  for (const k of Object.keys(o)) if (o[k] === "") o[k] = null;
  return o;
}

// ---------- Navegación ----------
$$("#tabs button").forEach(b => b.onclick = () => show(b.dataset.view));
document.addEventListener("click", e => { const g = e.target.closest("[data-goto]"); if (g) show(g.dataset.goto); });
$("#prevMonth").onclick = () => shiftMonth(-1);
$("#nextMonth").onclick = () => shiftMonth(1);

function shiftMonth(d) {
  const dt = new Date(state.year, state.month - 1 + d, 1);
  state.year = dt.getFullYear(); state.month = dt.getMonth() + 1;
  refresh();
}

function show(view) {
  state.view = view;
  $$("#tabs button").forEach(b => b.classList.toggle("active", b.dataset.view === view));
  $$(".view").forEach(v => v.classList.toggle("active", v.id === "view-" + view));
  window.scrollTo({ top: 0, behavior: "smooth" });
  refresh();
}

const refresh = guard(async () => {
  $("#monthLabel").textContent = monthName(state.year, state.month);
  [state.accounts, state.categories] = await Promise.all([api("/accounts"), api("/categories")]);
  fillSelects();
  await ({ dashboard: loadDashboard, transactions: loadTransactions, accounts: loadAccounts,
           budgets: loadBudgets, goals: loadGoals, categories: loadCategories })[state.view]();
});

function options(items, label, emptyLabel) {
  return (emptyLabel ? `<option value="">${esc(emptyLabel)}</option>` : "") +
    items.map(i => `<option value="${i.id}">${esc(label(i))}</option>`).join("");
}

function fillSelects() {
  const active = state.accounts.filter(a => !a.archived);
  const keep = (sel, html) => { const v = sel.value; sel.innerHTML = html; if ([...sel.options].some(o => o.value === v)) sel.value = v; };
  const f = $("#txForm");
  keep(f.accountId, options(active, a => a.name));
  keep(f.targetAccountId, options(active, a => "→ " + a.name, "Cuenta destino"));
  updateTxCategories();
  keep($("#fAccount"), options(state.accounts, a => a.name, "Todas las cuentas"));
  keep($("#fCategory"), options(state.categories, c => `${c.name} (${c.kind})`, "Todas las categorías"));
  keep($("#budForm").categoryId, options(state.categories.filter(c => c.kind === "Gasto"), c => c.name));
}

// ================= GRÁFICOS =================

/** Curva suave (Catmull-Rom → Bézier) a través de los puntos. */
function smoothPath(pts) {
  if (pts.length < 2) return "";
  let d = `M${pts[0][0]},${pts[0][1]}`;
  for (let i = 0; i < pts.length - 1; i++) {
    const p0 = pts[i - 1] ?? pts[i], p1 = pts[i], p2 = pts[i + 1], p3 = pts[i + 2] ?? p2;
    const c1 = [p1[0] + (p2[0] - p0[0]) / 6, p1[1] + (p2[1] - p0[1]) / 6];
    const c2 = [p2[0] - (p3[0] - p1[0]) / 6, p2[1] - (p3[1] - p1[1]) / 6];
    d += ` C${c1[0]},${c1[1]} ${c2[0]},${c2[1]} ${p2[0]},${p2[1]}`;
  }
  return d;
}

/** Gráfico de área azul a sangre, como "Wealth Projection". */
function netWorthChart(points) {
  const W = 800, H = 230, top = 30;
  const vals = points.map(p => p.value);
  const min = Math.min(...vals), max = Math.max(...vals);
  const pad = (max - min || Math.abs(max) || 1) * 0.35;
  const lo = min - pad, hi = max + pad * 0.6;
  const x = i => (W / (points.length - 1)) * i;
  const y = v => top + (H - top - 30) * (1 - (v - lo) / (hi - lo));
  const pts = points.map((p, i) => [x(i), y(p.value)]);
  const line = smoothPath(pts);
  const area = `${line} L${W},${H} L0,${H} Z`;
  const last = pts.at(-1), maxI = vals.indexOf(max);
  return `<svg viewBox="0 0 ${W} ${H}" class="block w-full" role="img" aria-label="Evolución del patrimonio">
    <defs>
      <linearGradient id="nwFill" x1="0" x2="0" y1="0" y2="1">
        <stop offset="0" stop-color="#1349d8"/><stop offset="1" stop-color="#0a2668"/>
      </linearGradient>
    </defs>
    <path d="${area}" fill="url(#nwFill)"/>
    <path d="${line}" fill="none" stroke="#5b83ea" stroke-width="3"/>
    ${points.map((p, i) => `<text x="${Math.min(W - 24, Math.max(24, x(i)))}" y="${H - 10}" text-anchor="middle" font-size="13" fill="#b7caf7">${shortMonth(p.year, p.month)}</text>`).join("")}
    ${pts.map((p, i) => `<circle cx="${p[0]}" cy="${p[1]}" r="5" fill="#fff" stroke="#1349d8" stroke-width="2.5"><title>${shortMonth(points[i].year, points[i].month)}: ${money(points[i].value)}</title></circle>`).join("")}
    ${maxI === pts.length - 1 ? "" : `<g transform="translate(${Math.min(W - 26, Math.max(26, pts[maxI][0]))},${pts[maxI][1] - 26})">
      <circle r="16" fill="#3fd1c0"/><text text-anchor="middle" dy="5" font-size="14" fill="#fff">★</text><title>Máximo del periodo</title>
    </g>`}
    <g transform="translate(${Math.max(26, last[0] - 26)},${last[1] - 26})">
      <circle r="16" fill="#2f5fe3" stroke="#fff" stroke-width="2"/><text text-anchor="middle" dy="5" font-size="13" fill="#fff">€</text>
    </g>
  </svg>`;
}

/** Donut con porcentajes, como "Investment Profile". */
function donut(items) {
  if (!items.length) return empty("Sin gastos este mes.");
  const total = items.reduce((a, i) => a + i.total, 0);
  const R = 70, C = 2 * Math.PI * R, cx = 110, cy = 110;
  let acc = 0, segs = "", labels = "";
  items.forEach((it, i) => {
    const frac = it.total / total, color = PALETTE[i % PALETTE.length];
    segs += `<circle cx="${cx}" cy="${cy}" r="${R}" fill="none" stroke="${color}" stroke-width="34"
      stroke-dasharray="${frac * C} ${C}" stroke-dashoffset="${-acc * C}" transform="rotate(-90 ${cx} ${cy})">
      <title>${esc(it.name)}: ${money(it.total)} (${pct(frac)})</title></circle>`;
    if (frac >= 0.06) {
      const a = (acc + frac / 2) * 2 * Math.PI - Math.PI / 2;
      labels += `<text x="${cx + Math.cos(a) * R}" y="${cy + Math.sin(a) * R + 4}" text-anchor="middle" font-size="11" font-weight="700" fill="#fff">${Math.round(frac * 100)}%</text>`;
    }
    acc += frac;
  });
  const legend = items.map((it, i) => `<li class="flex items-center justify-between gap-3 text-sm">
      <span class="flex items-center gap-2 truncate"><span class="size-2.5 shrink-0 rounded-full" style="background:${PALETTE[i % PALETTE.length]}"></span>${esc(it.name)}</span>
      <span class="num font-semibold text-slate-700">${money(it.total)}</span></li>`).join("");
  return `<svg viewBox="0 0 220 220" class="mx-auto w-52">${segs}${labels}
      <text x="${cx}" y="${cy - 4}" text-anchor="middle" font-size="11" fill="#94a3b8">Total</text>
      <text x="${cx}" y="${cy + 16}" text-anchor="middle" font-size="17" font-weight="800" fill="#0f172a">${eur0.format(total)}</text></svg>
    <ul class="mt-5 space-y-2">${legend}</ul>`;
}

/** Barras agrupadas ingresos/gastos. */
function trendChart(trend) {
  const W = 320, H = 200, P = { l: 4, r: 4, t: 10, b: 26 };
  const max = Math.max(1, ...trend.flatMap(t => [t.income, t.expenses]));
  const step = (W - P.l - P.r) / trend.length, bw = Math.min(14, step / 3);
  const y = v => P.t + (H - P.t - P.b) * (1 - v / max);
  let s = `<svg viewBox="0 0 ${W} ${H}" class="block w-full" role="img" aria-label="Ingresos y gastos por mes">`;
  [0.25, 0.5, 0.75, 1].forEach(f => s += `<line x1="0" x2="${W}" y1="${y(max * f)}" y2="${y(max * f)}" stroke="#eef2f7"/>`);
  trend.forEach((t, i) => {
    const cx = P.l + step * i + step / 2;
    s += `<rect x="${cx - bw - 2}" y="${y(t.income)}" width="${bw}" height="${y(0) - y(t.income)}" rx="5" fill="#1349d8"><title>Ingresos: ${money(t.income)}</title></rect>
      <rect x="${cx + 2}" y="${y(t.expenses)}" width="${bw}" height="${y(0) - y(t.expenses)}" rx="5" fill="#3fd1c0"><title>Gastos: ${money(t.expenses)}</title></rect>
      <text x="${cx}" y="${H - 6}" text-anchor="middle" font-size="11" fill="#94a3b8">${shortMonth(t.year, t.month)}</text>`;
  });
  return s + `</svg><div class="mt-3 flex justify-center gap-5 text-xs text-slate-500">
    <span class="flex items-center gap-1.5"><span class="size-2.5 rounded-full bg-brand-600"></span>Ingresos</span>
    <span class="flex items-center gap-1.5"><span class="size-2.5 rounded-full bg-mint-400"></span>Gastos</span></div>`;
}

/** Barra estilo "slider" con mando circular, como en el diseño. */
function slider(ratio, status = "Ok") {
  const w = Math.min(100, Math.max(0, ratio * 100));
  const fill = status === "Superado" ? "bg-rose-500" : status === "Aviso" ? "bg-amber-400" : "bg-brand-600";
  const knob = status === "Superado" ? "bg-rose-500" : status === "Aviso" ? "bg-amber-400" : "bg-mint-400";
  return `<div class="track"><div class="absolute inset-y-0 left-0 rounded-full ${fill}" style="width:${w}%"></div>
    <div class="absolute top-1/2 size-4 -translate-x-1/2 -translate-y-1/2 rounded-full ${knob} ring-4 ring-white shadow" style="left:${w}%"></div></div>`;
}

function budgetList(items, withDelete) {
  if (!items.length) return empty("No hay presupuestos para este mes.");
  return items.map(b => `<div>
    <div class="mb-2.5 flex items-center justify-between gap-2">
      <span class="flex items-center gap-1 text-sm font-medium text-slate-700">${esc(b.categoryName)}
        ${withDelete ? `<button class="icon-btn" data-del-budget="${b.budgetId}" title="Eliminar">✕</button>` : ""}</span>
      <span class="num text-sm font-bold text-slate-900">${money(b.limit)}</span>
    </div>
    ${slider(b.ratio, b.status)}
    <div class="mt-2 flex justify-between text-xs text-slate-400">
      <span class="num">Gastado ${money(b.spent)}</span>
      <span class="num ${b.remaining < 0 ? "font-semibold text-rose-500" : ""}">${b.remaining >= 0 ? "Quedan " + money(b.remaining) : "Excedido " + money(-b.remaining)}</span>
    </div></div>`).join("");
}

function txTable(rows, actions) {
  if (!rows.length) return empty("No hay movimientos.");
  return `<div class="divide-y divide-slate-100">` + rows.map(t => {
    const isIn = t.type === "Ingreso", isOut = t.type === "Gasto";
    const color = isIn ? "text-mint-500" : isOut ? "text-slate-900" : "text-brand-600";
    const amount = (isOut ? "−" : isIn ? "+" : "") + money(t.amount);
    const badgeBg = t.type === "Transferencia" ? "#eef3ff" : (t.categoryColor ?? "#e2e8f0") + "22";
    const badgeFg = t.type === "Transferencia" ? "#1349d8" : t.categoryColor ?? "#64748b";
    const icon = t.type === "Transferencia" ? "⇄" : isIn ? "↓" : "↑";
    const sub = [t.type === "Transferencia" ? "Transferencia" : t.categoryName ?? "Sin categoría",
      esc(t.accountName) + (t.targetAccountName ? " → " + esc(t.targetAccountName) : "")].join(" · ");
    return `<div class="flex items-center gap-4 py-3">
      <div class="grid size-10 shrink-0 place-items-center rounded-2xl text-base font-bold" style="background:${esc(badgeBg)};color:${esc(badgeFg)}">${icon}</div>
      <div class="min-w-0 flex-1">
        <div class="truncate font-semibold text-slate-800">${esc(t.description) || "<span class='text-slate-400'>Sin descripción</span>"}</div>
        <div class="truncate text-xs text-slate-400">${fmtDate(t.date)} · ${sub}</div>
      </div>
      <div class="num shrink-0 font-bold ${color}">${amount}</div>
      ${actions ? `<div class="flex shrink-0">
        <button class="icon-btn" data-edit-tx="${t.id}" title="Editar">✎</button>
        <button class="icon-btn hover:!text-rose-600" data-del-tx="${t.id}" title="Eliminar">✕</button></div>` : ""}
    </div>`;
  }).join("") + `</div>`;
}

// ================= RESUMEN =================
async function loadDashboard() {
  const d = await api(`/dashboard?year=${state.year}&month=${state.month}`);
  const hist = d.netWorthHistory, delta = hist.at(-1).value - hist[0].value;
  $("#kNetWorth").textContent = eur0.format(d.netWorth);
  $("#kNetWorthDelta").textContent = (delta >= 0 ? "+" : "−") + eur0.format(Math.abs(delta));
  $("#kNetWorthDelta").className = "num text-3xl font-extrabold " + (delta >= 0 ? "text-mint-500" : "text-rose-500");
  $("#kIncome").textContent = money(d.month.income);
  $("#kExpenses").textContent = money(d.month.expenses);
  $("#kNet").textContent = money(d.month.net);
  $("#kRate").textContent = d.month.income ? `Tasa de ahorro ${pct(d.month.savingsRate)}` : "";
  $("#netWorthChart").innerHTML = netWorthChart(hist);
  $("#catDonut").innerHTML = donut(d.expensesByCategory);
  $("#trendChart").innerHTML = trendChart(d.trend);
  $("#dashBudgets").innerHTML = budgetList(d.budgets.slice(0, 4), false);
  $("#dashAccounts").innerHTML = d.accounts.length ? d.accounts.map(a => `
    <div class="flex items-center gap-3 rounded-2xl bg-slate-50 p-3">
      <div class="grid size-10 place-items-center rounded-xl bg-white text-lg shadow-sm">${typeIcon[a.type]}</div>
      <div class="min-w-0 flex-1"><div class="truncate font-semibold text-slate-800">${esc(a.name)}</div>
        <div class="text-xs text-slate-400">${typeLabel[a.type]}</div></div>
      <div class="num font-bold ${a.balance < 0 ? "text-rose-500" : "text-slate-900"}">${money(a.balance, a.currency)}</div>
    </div>`).join("") : empty("Sin cuentas.");
  $("#dashRecent").innerHTML = txTable(d.recent, false);
}

// ================= MOVIMIENTOS =================
let txCache = [];

function setTxType(type) {
  const f = $("#txForm");
  f.type.value = type;
  $$("#txTypeSwitch [data-type]").forEach(b => {
    const on = b.dataset.type === type;
    b.classList.toggle("bg-white", on); b.classList.toggle("text-brand-700", on); b.classList.toggle("shadow", on);
    b.classList.toggle("text-slate-500", !on);
  });
  updateTxCategories();
}
$$("#txTypeSwitch [data-type]").forEach(b => b.onclick = () => setTxType(b.dataset.type));

function updateTxCategories() {
  const f = $("#txForm"), type = f.type.value;
  const kind = type === "Ingreso" ? "Ingreso" : "Gasto";
  const v = f.categoryId.value;
  f.categoryId.innerHTML = options(state.categories.filter(c => c.kind === kind), c => c.name, "Sin categoría");
  if ([...f.categoryId.options].some(o => o.value === v)) f.categoryId.value = v;
  $$(".only-transfer", f).forEach(e => e.classList.toggle("hidden", type !== "Transferencia"));
  $$(".no-transfer", f).forEach(e => e.classList.toggle("hidden", type === "Transferencia"));
}

function txQuery() {
  const p = new URLSearchParams();
  if ($("#fMonth").checked) {
    const last = new Date(state.year, state.month, 0).getDate();
    const mm = String(state.month).padStart(2, "0");
    p.set("from", `${state.year}-${mm}-01`); p.set("to", `${state.year}-${mm}-${last}`);
  }
  if ($("#fAccount").value) p.set("accountId", $("#fAccount").value);
  if ($("#fCategory").value) p.set("categoryId", $("#fCategory").value);
  if ($("#fQ").value.trim()) p.set("q", $("#fQ").value.trim());
  return p.toString();
}

async function loadTransactions() {
  const f = $("#txForm");
  if (!f.date.value) f.date.value = new Date().toISOString().slice(0, 10);
  const q = txQuery();
  $("#exportCsv").href = "/api/transactions/export.csv" + (q ? "?" + q : "");
  txCache = await api("/transactions" + (q ? "?" + q : ""));
  $("#txList").innerHTML = txTable(txCache, true);
}

let searchTimer;
$("#fQ").oninput = () => { clearTimeout(searchTimer); searchTimer = setTimeout(guard(loadTransactions), 250); };
["#fAccount", "#fCategory", "#fMonth"].forEach(s => $(s).onchange = guard(loadTransactions));

function resetTxForm() {
  const f = $("#txForm"), date = f.date.value;
  f.reset(); f.id.value = ""; f.date.value = date;
  $("#txCancel").hidden = true;
  $("#txFormTitle").textContent = "Nuevo movimiento";
  f.querySelector("[type=submit]").textContent = "Guardar movimiento";
  setTxType("Gasto");
}
$("#txCancel").onclick = resetTxForm;

$("#txForm").onsubmit = guard(async e => {
  e.preventDefault();
  const d = formData(e.target), isTransfer = d.type === "Transferencia";
  const body = {
    accountId: +d.accountId, type: d.type, amount: +d.amount, date: d.date, description: d.description,
    categoryId: !isTransfer && d.categoryId ? +d.categoryId : null,
    targetAccountId: isTransfer && d.targetAccountId ? +d.targetAccountId : null
  };
  if (d.id) await api(`/transactions/${d.id}`, { method: "PUT", body });
  else await api("/transactions", { method: "POST", body });
  toast(d.id ? "Movimiento actualizado" : "Movimiento guardado");
  resetTxForm(); await loadTransactions();
});

$("#txList").onclick = guard(async e => {
  const del = e.target.closest("[data-del-tx]"), edit = e.target.closest("[data-edit-tx]");
  if (del && confirm("¿Eliminar este movimiento?")) {
    await api(`/transactions/${del.dataset.delTx}`, { method: "DELETE" }); toast("Movimiento eliminado"); await loadTransactions();
  }
  if (edit) {
    const t = txCache.find(x => x.id === +edit.dataset.editTx), f = $("#txForm");
    f.id.value = t.id; setTxType(t.type);
    f.amount.value = t.amount; f.date.value = t.date; f.accountId.value = t.accountId;
    f.targetAccountId.value = t.targetAccountId ?? ""; f.categoryId.value = t.categoryId ?? ""; f.description.value = t.description;
    $("#txCancel").hidden = false;
    $("#txFormTitle").textContent = "Editar movimiento";
    f.querySelector("[type=submit]").textContent = "Actualizar";
    f.scrollIntoView({ behavior: "smooth", block: "center" });
  }
});

// ================= CUENTAS =================
async function loadAccounts() {
  $("#accList").innerHTML = state.accounts.length ? state.accounts.map(a => `
    <div class="card ${a.archived ? "opacity-60" : ""}">
      <div class="flex items-start justify-between">
        <div class="grid size-12 place-items-center rounded-2xl bg-brand-50 text-2xl">${typeIcon[a.type]}</div>
        <div class="flex">
          <button class="icon-btn" data-arch-acc="${a.id}" title="${a.archived ? "Reactivar" : "Archivar"}">${a.archived ? "↺" : "⊘"}</button>
          <button class="icon-btn hover:!text-rose-600" data-del-acc="${a.id}" title="Eliminar">✕</button>
        </div>
      </div>
      <div class="mt-4 font-semibold text-slate-800">${esc(a.name)}</div>
      <div class="text-xs text-slate-400">${typeLabel[a.type]}${a.archived ? " · Archivada" : ""}</div>
      <div class="num mt-4 text-3xl font-extrabold ${a.balance < 0 ? "text-rose-500" : "text-slate-900"}">${money(a.balance, a.currency)}</div>
      <div class="num mt-1 text-xs text-slate-400">Saldo inicial ${money(a.initialBalance, a.currency)}</div>
    </div>`).join("") : `<div class="card sm:col-span-2 lg:col-span-3">${empty("Aún no hay cuentas.")}</div>`;
}

$("#accForm").onsubmit = guard(async e => {
  e.preventDefault();
  const d = formData(e.target);
  await api("/accounts", { method: "POST", body: { ...d, initialBalance: +(d.initialBalance ?? 0) } });
  e.target.reset(); toast("Cuenta creada"); await refresh();
});

$("#accList").onclick = guard(async e => {
  const del = e.target.closest("[data-del-acc]"), arch = e.target.closest("[data-arch-acc]");
  if (del && confirm("¿Eliminar la cuenta y TODOS sus movimientos? No se puede deshacer.")) {
    await api(`/accounts/${del.dataset.delAcc}`, { method: "DELETE" }); toast("Cuenta eliminada"); await refresh();
  }
  if (arch) {
    const a = state.accounts.find(x => x.id === +arch.dataset.archAcc);
    await api(`/accounts/${a.id}`, { method: "PUT", body: { name: a.name, type: a.type, currency: a.currency, initialBalance: a.initialBalance, archived: !a.archived } });
    await refresh();
  }
});

// ================= PRESUPUESTOS =================
async function loadBudgets() {
  $("#budList").innerHTML = budgetList(await api(`/budgets?year=${state.year}&month=${state.month}`), true);
}

$("#budForm").onsubmit = guard(async e => {
  e.preventDefault();
  const d = formData(e.target);
  await api("/budgets", { method: "POST", body: { categoryId: +d.categoryId, limit: +d.limit, year: state.year, month: state.month } });
  e.target.limit.value = ""; toast("Presupuesto guardado"); await loadBudgets();
});

$("#copyBudgets").onclick = guard(async () => {
  const r = await api(`/budgets/copy-previous?year=${state.year}&month=${state.month}`, { method: "POST" });
  toast(r.copied ? `${r.copied} presupuestos copiados` : "No había nada nuevo que copiar"); await loadBudgets();
});

$("#budList").onclick = guard(async e => {
  const del = e.target.closest("[data-del-budget]");
  if (del) { await api(`/budgets/${del.dataset.delBudget}`, { method: "DELETE" }); await loadBudgets(); }
});

// ================= METAS =================
async function loadGoals() {
  const goals = await api("/goals");
  $("#goalList").innerHTML = goals.length ? goals.map(g => `
    <div class="card flex flex-col">
      <div class="flex items-start justify-between">
        <div>
          <div class="eyebrow">${g.completed ? "¡Conseguido!" : "En camino"}</div>
          <h3 class="mt-1 text-lg font-bold text-slate-900">${esc(g.name)}</h3>
        </div>
        <button class="icon-btn hover:!text-rose-600" data-del-goal="${g.id}" title="Eliminar">✕</button>
      </div>
      <div class="mt-4 flex items-end justify-between">
        <div class="num text-2xl font-extrabold text-slate-900">${eur0.format(g.currentAmount)}</div>
        <div class="num text-sm text-slate-400">de ${eur0.format(g.targetAmount)}</div>
      </div>
      <div class="mt-3">${slider(g.progress, "Ok")}</div>
      <div class="mt-3 space-y-1 text-xs text-slate-500">
        <div>${pct(g.progress)} completado</div>
        ${g.deadline ? `<div>Fecha límite: ${fmtDate(g.deadline)}</div>` : ""}
        ${g.monthlyNeeded ? `<div class="font-semibold text-brand-600">Ahorra ${money(g.monthlyNeeded)}/mes para llegar</div>` : ""}
      </div>
      <div class="mt-auto pt-5">
        <input type="number" step="0.01" min="0.01" placeholder="Importe (€)" data-amount="${g.id}" class="field w-full">
        <div class="mt-2 grid grid-cols-2 gap-2">
          <button class="btn-primary" data-contrib="${g.id}">Aportar</button>
          <button class="btn-soft" data-withdraw="${g.id}">Retirar</button>
        </div>
      </div>
    </div>`).join("") : `<div class="card sm:col-span-2 lg:col-span-3">${empty("Aún no tienes metas de ahorro.")}</div>`;
}

$("#goalForm").onsubmit = guard(async e => {
  e.preventDefault();
  const d = formData(e.target);
  await api("/goals", { method: "POST", body: { name: d.name, targetAmount: +d.targetAmount, currentAmount: +(d.currentAmount ?? 0), deadline: d.deadline } });
  e.target.reset(); toast("Meta creada"); await loadGoals();
});

$("#goalList").onclick = guard(async e => {
  const c = e.target.closest("[data-contrib]"), w = e.target.closest("[data-withdraw]"), del = e.target.closest("[data-del-goal]");
  const id = c?.dataset.contrib ?? w?.dataset.withdraw;
  if (id) {
    const amount = +$(`[data-amount="${id}"]`).value;
    if (!amount || amount < 0) return toast("Indica un importe positivo", true);
    await api(`/goals/${id}/contribute`, { method: "POST", body: { amount: w ? -amount : amount } });
    toast(w ? "Retirada registrada" : "Aportación registrada"); await loadGoals();
  }
  if (del && confirm("¿Eliminar esta meta?")) { await api(`/goals/${del.dataset.delGoal}`, { method: "DELETE" }); await loadGoals(); }
});

// ================= CATEGORÍAS =================
async function loadCategories() {
  $("#catList").innerHTML = state.categories.map(c => `
    <div class="flex items-center gap-3 rounded-2xl border border-slate-100 bg-slate-50 p-3">
      <span class="size-9 shrink-0 rounded-xl" style="background:${esc(c.color)}"></span>
      <div class="min-w-0 flex-1"><div class="truncate font-semibold text-slate-800">${esc(c.name)}</div>
        <div class="text-xs ${c.kind === "Ingreso" ? "text-mint-500" : "text-slate-400"}">${c.kind}</div></div>
      <button class="icon-btn hover:!text-rose-600" data-del-cat="${c.id}" title="Eliminar">✕</button>
    </div>`).join("") || empty("Sin categorías.");
}

$("#catForm").onsubmit = guard(async e => {
  e.preventDefault();
  await api("/categories", { method: "POST", body: formData(e.target) });
  e.target.reset(); toast("Categoría creada"); await refresh();
});

$("#catList").onclick = guard(async e => {
  const del = e.target.closest("[data-del-cat]");
  if (del && confirm("¿Eliminar la categoría? Sus movimientos quedarán sin categoría.")) {
    await api(`/categories/${del.dataset.delCat}`, { method: "DELETE" }); toast("Categoría eliminada"); await refresh();
  }
});

// ================= ACCESO =================
const IDENTITY_ERRORS = {
  DuplicateUserName: "Ya existe una cuenta con ese email.",
  DuplicateEmail: "Ya existe una cuenta con ese email.",
  InvalidEmail: "El email no es válido.",
  InvalidUserName: "El email no es válido.",
  PasswordTooShort: "La contraseña debe tener al menos 8 caracteres.",
  PasswordRequiresNonAlphanumeric: "La contraseña necesita al menos un símbolo (!, @, #…).",
  PasswordRequiresDigit: "La contraseña necesita al menos un número.",
  PasswordRequiresUpper: "La contraseña necesita al menos una mayúscula.",
  PasswordRequiresLower: "La contraseña necesita al menos una minúscula.",
  PasswordRequiresUniqueChars: "La contraseña necesita más caracteres distintos."
};
let authMode = "login";

function setAuthMode(mode) {
  authMode = mode;
  const register = mode === "register";
  $$("#authSwitch [data-mode]").forEach(b => {
    const on = b.dataset.mode === mode;
    b.classList.toggle("bg-white", on); b.classList.toggle("text-brand-700", on); b.classList.toggle("shadow", on);
    b.classList.toggle("text-slate-500", !on);
  });
  $("#authSubmit").textContent = register ? "Crear cuenta" : "Entrar";
  $("#authPassword").autocomplete = register ? "new-password" : "current-password";
  $("#passwordHint").classList.toggle("hidden", !register);
  $("#demoOption").classList.toggle("hidden", !register);
  $("#demoOption").classList.toggle("flex", register);
  $("#authError").classList.add("hidden");
}
$$("#authSwitch [data-mode]").forEach(b => b.onclick = () => setAuthMode(b.dataset.mode));

function showAuth() {
  $("#appShell").classList.add("hidden");
  $("#authScreen").classList.remove("hidden");
  $("#authScreen").classList.add("flex");
  $("#authEmail").focus();
}

function showApp(email) {
  $("#authScreen").classList.add("hidden");
  $("#authScreen").classList.remove("flex");
  $("#appShell").classList.remove("hidden");
  $("#userEmail").textContent = email ?? "";
  show("dashboard");
}

async function authPost(path, body) {
  const res = await fetch("/api/auth" + path, {
    method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body)
  });
  if (res.ok) return;
  if (res.status === 429) throw new Error("Demasiados intentos. Espera un minuto y vuelve a probar.");
  let p = {};
  try { p = await res.json(); } catch { }
  if (p.errors) throw new Error(Object.entries(p.errors).map(([k, v]) => IDENTITY_ERRORS[k] ?? v.join(" ")).join(" "));
  if (p.detail === "LockedOut") throw new Error("Cuenta bloqueada temporalmente por demasiados intentos. Prueba en 15 minutos.");
  throw new Error(res.status === 401 ? "Email o contraseña incorrectos." : `Error ${res.status}`);
}

$("#authForm").onsubmit = async e => {
  e.preventDefault();
  const email = $("#authEmail").value.trim(), password = $("#authPassword").value;
  const demoData = e.target.demoData.checked;
  const btn = $("#authSubmit"), err = $("#authError");
  btn.disabled = true; err.classList.add("hidden");
  try {
    if (authMode === "register") await authPost("/register", { email, password });
    await authPost("/login?useCookies=true", { email, password });
    if (authMode === "register") await api("/onboarding", { method: "POST", body: { demoData } });
    e.target.reset(); setAuthMode("login");
    showApp(email);
  } catch (ex) {
    err.textContent = ex.message; err.classList.remove("hidden");
  } finally {
    btn.disabled = false;
  }
};

$("#logoutBtn").onclick = async () => {
  await fetch("/api/auth/logout", { method: "POST" });
  showAuth();
};

async function boot() {
  setTxType("Gasto");
  setAuthMode("login");
  const res = await fetch("/api/me");
  if (res.ok) showApp((await res.json()).email);
  else showAuth();
}

boot();
