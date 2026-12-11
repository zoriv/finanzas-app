// Formato de números, fechas y textos en español de España.
// Se usa Intl para que separadores y nombres de mes sigan las convenciones del idioma.

const euros = new Intl.NumberFormat("es-ES", { style: "currency", currency: "EUR" });
const eurosSinDecimales = new Intl.NumberFormat("es-ES", { style: "currency", currency: "EUR", maximumFractionDigits: 0 });
const porcentaje = new Intl.NumberFormat("es-ES", { style: "percent", maximumFractionDigits: 1 });
const cacheMonedas = new Map();

/** Importe con 2 decimales en la moneda indicada (EUR por defecto): 1.234,56 €. */
export function dinero(valor, moneda = "EUR") {
  if (moneda === "EUR") return euros.format(valor);
  if (!cacheMonedas.has(moneda)) {
    try {
      cacheMonedas.set(moneda, new Intl.NumberFormat("es-ES", { style: "currency", currency: moneda }));
    } catch {
      // Un código de moneda inventado haría fallar a Intl: se muestra el número con el código detrás.
      cacheMonedas.set(moneda, { format: (v) => `${v.toFixed(2)} ${moneda}` });
    }
  }
  return cacheMonedas.get(moneda).format(valor);
}

/** Importe redondeado a euros, para cifras grandes en titulares: 14.225 €. */
export const dineroRedondo = (valor) => eurosSinDecimales.format(valor);

/** Fracción como porcentaje con un decimal: 0,253 → "25,3 %". */
export const pct = (valor) => porcentaje.format(valor);

/** Fecha ISO (yyyy-mm-dd) a "11 dic 2026". Se añade la hora para que no cambie de día por la zona horaria. */
export const fecha = (iso) =>
  new Date(`${iso}T00:00:00`).toLocaleDateString("es-ES", { day: "2-digit", month: "short", year: "numeric" });

/** "Diciembre de 2026", con la inicial en mayúscula. */
export function nombreMes(anio, mes) {
  const texto = new Date(anio, mes - 1, 1).toLocaleDateString("es-ES", { month: "long", year: "numeric" });
  return texto[0].toUpperCase() + texto.slice(1);
}

/** Abreviatura del mes sin punto final: "dic". */
export const mesCorto = (anio, mes) =>
  new Date(anio, mes - 1, 1).toLocaleDateString("es-ES", { month: "short" }).replace(".", "");

/** Etiquetas legibles de los valores de enumerados que devuelve la API. */
export const ETIQUETAS = {
  tipoCuenta: { Corriente: "Corriente", Ahorro: "Ahorro", Efectivo: "Efectivo", TarjetaCredito: "Tarjeta de crédito", Inversion: "Inversión" },
  iconoCuenta: { Corriente: "🏦", Ahorro: "🐷", Efectivo: "💶", TarjetaCredito: "💳", Inversion: "📈" },
  frecuencia: { Semanal: "Cada semana", Quincenal: "Cada 2 semanas", Mensual: "Cada mes", Trimestral: "Cada 3 meses", Anual: "Cada año" },
  coincidencia: { Contiene: "contiene", EmpiezaPor: "empieza por", Exacto: "es exactamente" },
};

/** Importe con signo visual según el tipo de movimiento: "+100,00 €", "−50,00 €" o "300,00 €" (transferencia). */
export function importeConSigno(tipo, importe) {
  if (tipo === "Ingreso") return `+${dinero(importe)}`;
  if (tipo === "Gasto") return `−${dinero(importe)}`;
  return dinero(importe);
}
