# Importar extractos bancarios (CSV)

Pestaña **Movimientos → Importar extracto bancario**. La importación tiene dos pasos: primero se **analiza** el archivo
(no se guarda nada) y después se **importan** las filas marcadas.

## Qué necesita el archivo

Tres columnas, en cualquier orden. Si la primera línea tiene nombres, se reconocen solos:

| Columna | Nombres reconocidos (sin importar mayúsculas ni tildes) |
|---|---|
| Fecha | `fecha`, `f. valor`, `fecha operación`, `date`… |
| Concepto | `concepto`, `descripción`, `detalle`, `movimiento`, `description`… |
| Importe | `importe`, `cantidad`, `amount`… — **con signo**: negativo = gasto, positivo = ingreso |

Columnas extra (saldo, referencia…) se ignoran.

## Formatos admitidos

- **Separador**: `;`, `,` o tabulador (se detecta con la primera línea; lo que va entre comillas no cuenta).
- **Fechas**: `dd/mm/aaaa`, `dd-mm-aaaa`, `aaaa-mm-dd`, `dd/mm/aa`… o el formato que elijas en el desplegable.
- **Importes**: `-54,30`, `1.234,56`, `1,234.56`, `(25,00)`, `25,00-`, `+450,00 €`, `12 345,67 EUR`.
- **Codificación**: UTF-8 o Windows-1252 (habitual en bancos españoles); se detecta sola.
- **Límites**: 2 MB y 5.000 filas por archivo.

## Ejemplo

```csv
Fecha;Concepto;Importe;Saldo
02/12/2026;COMPRA MERCADONA VALENCIA;-54,30;1.200,00
03/12/2026;Transferencia recibida freelance;450,00;1.650,00
04/12/2026;REPSOL GASOLINERA;-60,00;1.590,00
```

## Duplicados

Una fila se considera ya importada si en la misma cuenta existe un movimiento con la **misma fecha, tipo, importe y
descripción** (sin distinguir mayúsculas, tildes ni espacios). Aparecen desmarcadas en la vista previa y, aunque las
marques, se vuelven a comprobar al confirmar. Así puedes importar extractos que se solapan sin duplicar nada.

## Categorías

Cada fila llega con la categoría que sugieren tus **reglas** (pestaña Categorías → Reglas automáticas) y la puedes
cambiar antes de importar. Si eliges una categoría de gasto para un ingreso (o al revés), se importa sin categoría.

## Errores

Las filas que no se pueden leer (fecha o importe no válidos) se listan con su número de línea y no impiden importar
el resto. Si faltan columnas obligatorias, el análisis se detiene con un mensaje que dice cuáles.
