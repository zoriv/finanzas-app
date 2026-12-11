// Punto de entrada de la interfaz. Registra las vistas, conecta sus eventos y arranca la sesión.
//
// Estructura de wwwroot/js:
//   nucleo/      utilidades sin interfaz propia (API, DOM, formato, estado, navegación, avisos)
//   componentes/ fragmentos de HTML reutilizables (gráficos SVG, listas)
//   vistas/      una por pestaña, cada una con `iniciar()` (eventos, una vez) y `cargar()` (datos, cada vez)
import { iniciarNavegacion, mostrar, registrarVista, vistaInicial } from "./nucleo/navegacion.js";
import { iniciarPwa } from "./nucleo/pwa.js";
import { iniciarTema } from "./nucleo/tema.js";
import * as acceso from "./vistas/acceso.js";
import * as ajustes from "./vistas/ajustes.js";
import * as categorias from "./vistas/categorias.js";
import * as cuentas from "./vistas/cuentas.js";
import * as informes from "./vistas/informes.js";
import * as metas from "./vistas/metas.js";
import * as movimientos from "./vistas/movimientos.js";
import * as presupuestos from "./vistas/presupuestos.js";
import * as recurrentes from "./vistas/recurrentes.js";
import * as resumen from "./vistas/resumen.js";

/** Nombre de cada vista (data-view del HTML) y su módulo. */
const VISTAS = {
  dashboard: resumen,
  transactions: movimientos,
  accounts: cuentas,
  budgets: presupuestos,
  goals: metas,
  categories: categorias,
  recurring: recurrentes,
  reports: informes,
  settings: ajustes,
};

for (const [nombre, modulo] of Object.entries(VISTAS)) {
  registrarVista(nombre, modulo.cargar);
  modulo.iniciar?.();
}
iniciarNavegacion();
iniciarTema();
iniciarPwa();

// Al entrar (sesión existente o recién iniciada) se abre la vista de la URL o el resumen.
acceso.iniciar(() => mostrar(vistaInicial()));
