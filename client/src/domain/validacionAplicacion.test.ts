import { describe, expect, it } from 'vitest';
import { ahoraBogotaLocal } from './fechas';
import { validarAplicacion, validarCantidad, validarCedula, validarFechaFin, type AplicacionFormValues } from './validacionAplicacion';

// 2026-11-19 05:30 Bogotá
const NOW = new Date('2026-11-19T05:30:00-05:00');

const validos: AplicacionFormValues = {
  lote: 'LE-04',
  producto: 'INS-01',
  cantidad: '1.20',
  cedula_aplicador: '93412877',
  fecha_hora_fin: '2026-11-18T11:00',
};

describe('validarAplicacion', () => {
  it('accepts a valid application', () => {
    expect(validarAplicacion(validos, NOW)).toEqual({});
  });

  it('requires every field', () => {
    const errores = validarAplicacion(
      { lote: '', producto: '', cantidad: '', cedula_aplicador: '', fecha_hora_fin: '' },
      NOW,
    );
    expect(Object.keys(errores).sort()).toEqual(
      ['cantidad', 'cedula_aplicador', 'fecha_hora_fin', 'lote', 'producto'].sort(),
    );
  });

  it('rejects a product outside the catalog', () => {
    expect(validarAplicacion({ ...validos, producto: 'XXX-99' }, NOW).producto).toBeDefined();
  });
});

describe('validarCantidad', () => {
  it.each(['0', '0.00', '0,0'])('rejects zero (%s)', (v) => {
    expect(validarCantidad(v)).toMatch(/mayor que 0/);
  });
  it.each(['-1', '1.234', 'abc', '1.', '1e2'])('rejects malformed or 3+ decimals (%s)', (v) => {
    expect(validarCantidad(v)).toBeDefined();
  });
  it.each(['0.01', '1', '1.2', '1.20', '10,5', '18.00'])('accepts > 0 with up to 2 decimals (%s)', (v) => {
    expect(validarCantidad(v)).toBeUndefined();
  });
});

describe('validarCedula', () => {
  it.each(['123456', '1234567890'])('accepts boundaries 6 and 10 digits (%s)', (v) => {
    expect(validarCedula(v)).toBeUndefined();
  });
  it.each(['12345', '12345678901', '12a4567', '1.234.567', ''])('rejects %s', (v) => {
    expect(validarCedula(v)).toBeDefined();
  });
});

describe('validarFechaFin', () => {
  it('accepts now', () => {
    expect(validarFechaFin(ahoraBogotaLocal(NOW), NOW)).toBeUndefined();
    expect(ahoraBogotaLocal(NOW)).toBe('2026-11-19T05:30');
  });
  it('accepts up to 2 minutes ahead (phone clock tolerance, same as server)', () => {
    expect(validarFechaFin('2026-11-19T05:32', NOW)).toBeUndefined();
  });
  it('rejects beyond the 2-minute tolerance', () => {
    expect(validarFechaFin('2026-11-19T05:33', NOW)).toMatch(/futura/);
  });
  it('accepts exactly 72 h before now', () => {
    expect(validarFechaFin('2026-11-16T05:30', NOW)).toBeUndefined();
  });
  it('rejects more than 72 h before now', () => {
    expect(validarFechaFin('2026-11-16T05:29', NOW)).toMatch(/72 horas/);
  });
  it('rejects empty and malformed values', () => {
    expect(validarFechaFin('', NOW)).toBeDefined();
    expect(validarFechaFin('19/11/2026', NOW)).toBeDefined();
  });
});
