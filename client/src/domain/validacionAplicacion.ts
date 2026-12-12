// Validación del cliente equivalente a las reglas del servidor (D-12). Un solo módulo, con pruebas.
// El servidor sigue siendo la autoridad; los nombres de campo coinciden con el cuerpo del contrato.
import { buscarProducto } from './catalogo';
import { localBogotaAIso } from './fechas';

export type CampoAplicacion = 'lote' | 'producto' | 'cantidad' | 'cedula_aplicador' | 'fecha_hora_fin';

export const CAMPOS_EN_ORDEN: readonly CampoAplicacion[] = [
  'lote',
  'producto',
  'cantidad',
  'cedula_aplicador',
  'fecha_hora_fin',
];

export interface AplicacionFormValues {
  lote: string;
  producto: string;
  cantidad: string;
  cedula_aplicador: string;
  /** valor datetime-local en hora de pared de Bogotá (YYYY-MM-DDTHH:mm) */
  fecha_hora_fin: string;
}

export type ErroresAplicacion = Partial<Record<CampoAplicacion, string>>;

export const MAX_HORAS_ATRAS = 72;
/** Misma tolerancia que el servidor (RegistrarAplicacionValidator.ToleranciaReloj): el reloj del celular puede ir adelantado. */
export const TOLERANCIA_RELOJ_MS = 2 * 60_000;
const CANTIDAD_RE = /^\d+([.,]\d{1,2})?$/;
const CEDULA_RE = /^\d{6,10}$/;
const FECHA_LOCAL_RE = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2})?$/;

export function normalizarCantidad(valor: string): number {
  return Number(valor.trim().replace(',', '.'));
}

export function validarCantidad(valor: string): string | undefined {
  const v = valor.trim();
  if (!v) return 'Ingrese la cantidad.';
  if (!CANTIDAD_RE.test(v)) return 'La cantidad debe ser un número con máximo 2 decimales.';
  if (!(normalizarCantidad(v) > 0)) return 'La cantidad debe ser mayor que 0.';
  return undefined;
}

export function validarCedula(valor: string): string | undefined {
  const v = valor.trim();
  if (!v) return 'Ingrese la cédula del aplicador.';
  if (!CEDULA_RE.test(v)) return 'La cédula debe tener entre 6 y 10 dígitos, solo números.';
  return undefined;
}

export function validarFechaFin(valorLocal: string, now: Date): string | undefined {
  if (!valorLocal) return 'Ingrese la fecha y hora de fin.';
  if (!FECHA_LOCAL_RE.test(valorLocal)) return 'La fecha y hora de fin no es válida.';
  const fin = new Date(localBogotaAIso(valorLocal));
  if (Number.isNaN(fin.getTime())) return 'La fecha y hora de fin no es válida.';
  if (fin.getTime() > now.getTime() + TOLERANCIA_RELOJ_MS) return 'La fecha y hora de fin no puede ser futura.';
  if (now.getTime() - fin.getTime() > MAX_HORAS_ATRAS * 3600_000) {
    return 'La fecha de fin no puede ser de hace más de 72 horas.';
  }
  return undefined;
}

export function validarAplicacion(values: AplicacionFormValues, now: Date): ErroresAplicacion {
  const errores: ErroresAplicacion = {};
  if (!values.lote) errores.lote = 'Seleccione el lote.';
  if (!values.producto) errores.producto = 'Seleccione el producto.';
  else if (!buscarProducto(values.producto)) errores.producto = 'El producto no está en el catálogo.';
  const cantidad = validarCantidad(values.cantidad);
  if (cantidad) errores.cantidad = cantidad;
  const cedula = validarCedula(values.cedula_aplicador);
  if (cedula) errores.cedula_aplicador = cedula;
  const fecha = validarFechaFin(values.fecha_hora_fin, now);
  if (fecha) errores.fecha_hora_fin = fecha;
  return errores;
}
