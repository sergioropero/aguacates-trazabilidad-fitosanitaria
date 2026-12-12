// Catálogo de productos que mantiene el agrónomo (configuración del cliente, usada para la
// lista de productos y la advertencia no bloqueante de dosis máxima). El servidor es la autoridad.
export interface Producto {
  codigo: string;
  nombre: string;
  unidad: string;
  dosisMaximaPorHa: number;
}

export const CATALOGO: readonly Producto[] = [
  { codigo: 'FUN-01', nombre: 'Fungicida cúprico CX-50', unidad: 'kg', dosisMaximaPorHa: 3.0 },
  { codigo: 'FUN-02', nombre: 'Fungicida sistémico AZ-25', unidad: 'L', dosisMaximaPorHa: 0.8 },
  { codigo: 'INS-01', nombre: 'Insecticida biológico SP-12', unidad: 'L', dosisMaximaPorHa: 0.4 },
  { codigo: 'INS-02', nombre: 'Acaricida AB-18', unidad: 'L', dosisMaximaPorHa: 0.6 },
  { codigo: 'FER-01', nombre: 'Fertilizante foliar NK-10', unidad: 'L', dosisMaximaPorHa: 5.0 },
];

export function buscarProducto(codigo: string): Producto | undefined {
  return CATALOGO.find((p) => p.codigo === codigo);
}

/** Verdadero si cantidad / área supera la dosis máxima de la etiqueta (estrictamente mayor, S-04). */
export function excedeDosisMaxima(codigo: string, cantidad: number, areaHa: number): boolean {
  const producto = buscarProducto(codigo);
  if (!producto || !(areaHa > 0) || !(cantidad > 0)) return false;
  return cantidad / areaHa > producto.dosisMaximaPorHa;
}
