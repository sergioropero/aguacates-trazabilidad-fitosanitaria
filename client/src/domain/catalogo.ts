// Product catalog kept by the agronomist (client-side config, used for the
// product select and the non-blocking max-dose warning). The server is the authority.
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

/** True when cantidad / area exceeds the label max dose (strictly greater, S-04). */
export function excedeDosisMaxima(codigo: string, cantidad: number, areaHa: number): boolean {
  const producto = buscarProducto(codigo);
  if (!producto || !(areaHa > 0) || !(cantidad > 0)) return false;
  return cantidad / areaHa > producto.dosisMaximaPorHa;
}
