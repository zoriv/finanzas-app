// Estado global de la interfaz. Es un único objeto mutable compartido por los módulos:
// la aplicación es pequeña y así no hace falta ninguna librería de gestión de estado.

const hoy = new Date();

export const estado = {
  /** Año y mes seleccionados en el selector de la cabecera. */
  anio: hoy.getFullYear(),
  mes: hoy.getMonth() + 1,

  /** Vista visible (coincide con data-view de las pestañas). */
  vista: "dashboard",

  /** Cuentas y categorías del usuario. Se recargan en cada cambio de vista porque casi todas las usan. */
  cuentas: [],
  categorias: [],
};

/** Cuentas no archivadas: las únicas que se ofrecen al crear movimientos, series o importaciones. */
export const cuentasActivas = () => estado.cuentas.filter((c) => !c.archived);

/** Categorías de un tipo ("Ingreso" o "Gasto"). */
export const categoriasDe = (tipo) => estado.categorias.filter((c) => c.kind === tipo);

/** Primer y último día del mes seleccionado en formato yyyy-mm-dd, para filtrar por fechas. */
export function rangoDelMes() {
  const mm = String(estado.mes).padStart(2, "0");
  const ultimo = new Date(estado.anio, estado.mes, 0).getDate();
  return { desde: `${estado.anio}-${mm}-01`, hasta: `${estado.anio}-${mm}-${ultimo}` };
}
