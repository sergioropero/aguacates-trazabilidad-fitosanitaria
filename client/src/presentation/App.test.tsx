import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import axe from 'axe-core';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { Aplicacion } from '../domain/types';
import { registrarAplicacion } from '../infrastructure/api/aplicacionesApi';
import { listarLotes } from '../infrastructure/api/lotesApi';
import { HttpError } from '../infrastructure/http/httpClient';
import { sessionStore } from '../infrastructure/session/sessionStore';
import { lotesCache } from '../infrastructure/storage/lotesCache';
import { TOKEN_COORDINADOR, TOKEN_JEFE, lotesPage } from '../test/fixtures';
import { App } from './App';

vi.mock('../infrastructure/api/lotesApi', async (orig) => ({
  ...(await orig<typeof import('../infrastructure/api/lotesApi')>()),
  listarLotes: vi.fn(),
}));
vi.mock('../infrastructure/api/aplicacionesApi', () => ({ registrarAplicacion: vi.fn() }));

const listarMock = vi.mocked(listarLotes);
const registrarMock = vi.mocked(registrarAplicacion);

function aplicacionRespuesta(): Aplicacion {
  const fin = new Date(Date.now() - 3600_000).toISOString();
  return {
    id: 'A-1',
    lote: 'LE-04',
    producto: { codigo: 'INS-01', nombre: 'Insecticida biológico SP-12', unidad: 'L' },
    cantidad: 2,
    dosis_por_ha: 0.77,
    aplicador: { cedula_enmascarada: 'XXXX2877' },
    fecha_hora_fin: fin,
    fecha_hora_registro: new Date().toISOString(),
    estado_lote: {
      lote: 'LE-04',
      area_ha: 2.6,
      estado: 'BLOQUEADO',
      reingreso_desde: new Date(Date.now() + 3 * 3600_000).toISOString(),
      cosecha_desde: null,
      determinante: { producto: 'INS-01', fecha_hora_fin: fin },
    },
  };
}

function renderAs(token: string) {
  act(() => {
    sessionStore.start(token);
  });
  return render(<App />);
}

async function llenarFormulario(user: ReturnType<typeof userEvent.setup>, cantidad = '1.00') {
  const lote = await screen.findByRole('option', { name: /LE-04/ });
  await user.selectOptions(screen.getByLabelText('Lote'), lote);
  await user.selectOptions(screen.getByLabelText('Producto'), 'INS-01');
  await user.type(screen.getByLabelText(/Cantidad/), cantidad);
  await user.type(screen.getByLabelText('Cédula del aplicador'), '93412877');
}

beforeEach(() => {
  listarMock.mockReset();
  registrarMock.mockReset();
  listarMock.mockResolvedValue(lotesPage(1));
});

afterEach(() => {
  act(() => sessionStore.clear());
});

describe('registration form', () => {
  it('is not shown to the harvest coordinator', async () => {
    renderAs(TOKEN_COORDINADOR);
    await screen.findByText('LE-01', { exact: false });
    expect(screen.queryByRole('heading', { name: 'Registrar aplicación' })).not.toBeInTheDocument();
    expect(screen.queryByLabelText('Cédula del aplicador')).not.toBeInTheDocument();
  });

  it('shows client field errors linked to their inputs and focuses the first invalid field', async () => {
    const user = userEvent.setup();
    renderAs(TOKEN_JEFE);
    await user.click(screen.getByRole('button', { name: 'Registrar aplicación' }));
    const lote = screen.getByLabelText('Lote');
    await waitFor(() => expect(lote).toHaveFocus());
    expect(lote).toHaveAttribute('aria-invalid', 'true');
    expect(lote).toHaveAccessibleDescription(/Seleccione el lote/);
    expect(registrarMock).not.toHaveBeenCalled();
  });

  it('maps a server 400 error to the matching field', async () => {
    const user = userEvent.setup();
    registrarMock.mockRejectedValueOnce(
      new HttpError('validation', 'x', [{ campo: 'cedula_aplicador', mensaje: 'Cédula rechazada por el servidor' }], 400),
    );
    renderAs(TOKEN_JEFE);
    await llenarFormulario(user);
    await user.click(screen.getByRole('button', { name: 'Registrar aplicación' }));
    const cedula = screen.getByLabelText('Cédula del aplicador');
    await waitFor(() => expect(cedula).toHaveAccessibleDescription(/Cédula rechazada por el servidor/));
    expect(cedula).toHaveAttribute('aria-invalid', 'true');
    expect(cedula).toHaveFocus();
  });

  it('uses a new Idempotency-Key when the form is edited after a network failure', async () => {
    const user = userEvent.setup();
    registrarMock
      .mockRejectedValueOnce(new HttpError('network', 'Sin conexión con el servidor.'))
      .mockResolvedValueOnce(aplicacionRespuesta());
    renderAs(TOKEN_JEFE);
    await llenarFormulario(user);
    await user.click(screen.getByRole('button', { name: 'Registrar aplicación' }));
    await screen.findByRole('button', { name: 'Reintentar' });

    const cantidad = screen.getByLabelText(/Cantidad/);
    await user.clear(cantidad);
    await user.type(cantidad, '0.90');
    await user.click(screen.getByRole('button', { name: 'Registrar aplicación' }));
    await screen.findByText(/Aplicación registrada/);

    const [, key1] = registrarMock.mock.calls[0];
    const [body2, key2] = registrarMock.mock.calls[1];
    expect(body2).toMatchObject({ cantidad: 0.9 });
    expect(key2).not.toBe(key1);
  });

  it('keeps typed values after a network failure and retries with the same Idempotency-Key', async () => {
    const user = userEvent.setup();
    registrarMock
      .mockRejectedValueOnce(new HttpError('network', 'Sin conexión con el servidor.'))
      .mockResolvedValueOnce(aplicacionRespuesta());
    renderAs(TOKEN_JEFE);
    await llenarFormulario(user);
    await user.click(screen.getByRole('button', { name: 'Registrar aplicación' }));

    const reintentar = await screen.findByRole('button', { name: 'Reintentar' });
    expect(screen.getByLabelText('Cédula del aplicador')).toHaveValue('93412877');
    expect(screen.getByLabelText(/Cantidad/)).toHaveValue('1.00');
    expect(screen.getByLabelText('Lote')).toHaveValue('LE-04');

    await user.click(reintentar);
    await screen.findByText(/Aplicación registrada/);
    expect(registrarMock).toHaveBeenCalledTimes(2);
    const [body1, key1] = registrarMock.mock.calls[0];
    const [body2, key2] = registrarMock.mock.calls[1];
    expect(key2).toBe(key1);
    expect(body2).toEqual(body1);
    expect(body1).toMatchObject({ lote: 'LE-04', producto: 'INS-01', cantidad: 1, cedula_aplicador: '93412877' });
    expect(body1.fecha_hora_fin).toMatch(/-05:00$/);

    // Tras el éxito: la cédula se borra, solo se muestra la enmascarada y el siguiente envío usa una clave nueva.
    expect(screen.getByLabelText('Cédula del aplicador')).toHaveValue('');
    expect(screen.getByText(/XXXX2877/)).toBeInTheDocument();
    expect(screen.queryByText(/93412877/)).not.toBeInTheDocument();

    registrarMock.mockResolvedValueOnce(aplicacionRespuesta());
    await llenarFormulario(user);
    await user.click(screen.getByRole('button', { name: 'Registrar aplicación' }));
    await waitFor(() => expect(registrarMock).toHaveBeenCalledTimes(3));
    expect(registrarMock.mock.calls[2][1]).not.toBe(key1);
  });

  it('warns when the dose exceeds the maximum but still allows submitting', async () => {
    const user = userEvent.setup();
    registrarMock.mockResolvedValueOnce(aplicacionRespuesta());
    renderAs(TOKEN_JEFE);
    // LE-04 = 2,6 ha, INS-01 máx. 0,4 L/ha → 2 L = 0,77 L/ha
    await llenarFormulario(user, '2');
    expect(screen.getByText('La dosis supera la máxima; el lote quedará BLOQUEADO')).toBeInTheDocument();
    expect(screen.getByLabelText(/Cantidad/)).toHaveAccessibleDescription(/supera la máxima/);
    await user.click(screen.getByRole('button', { name: 'Registrar aplicación' }));
    await waitFor(() => expect(registrarMock).toHaveBeenCalledTimes(1));
    const resultado = await screen.findByText(/Así queda el lote LE-04/);
    expect(within(resultado.parentElement!).getByText('Bloqueado hasta liberación del laboratorio')).toBeInTheDocument();
    // El listado se actualiza después de registrar.
    await waitFor(() => expect(listarMock.mock.calls.length).toBeGreaterThan(2));
  });
});

describe('lots list', () => {
  it('shows fresh data with confirmed HABILITADO and the computed time', async () => {
    renderAs(TOKEN_COORDINADOR);
    await screen.findByText(/Calculado: .* \(hace 1 min\)/);
    expect(screen.queryByText(/Datos desactualizados/)).not.toBeInTheDocument();
    const badges = screen.getAllByTestId('estado-badge').map((b) => b.dataset.estado);
    expect(badges).toContain('HABILITADO');
    expect(screen.getByText('Bloqueado hasta liberación del laboratorio')).toBeInTheDocument();
    expect(screen.getAllByText('No entrar hasta:').length).toBe(1);
  });

  it('marks data older than 10 minutes as stale and never renders confirmed HABILITADO', async () => {
    listarMock.mockResolvedValue(lotesPage(11));
    renderAs(TOKEN_COORDINADOR);
    expect(await screen.findByText(/Datos desactualizados: no usar para asignar cuadrillas/)).toBeInTheDocument();
    const badges = screen.getAllByTestId('estado-badge').map((b) => b.dataset.estado);
    expect(badges).not.toContain('HABILITADO');
    expect(screen.getAllByText(/HABILITADO \(sin confirmar\)/)).toHaveLength(2);
  });

  it('falls back to the cached page when offline, with the stale banner', async () => {
    lotesCache.save(null, lotesPage(1));
    listarMock.mockRejectedValue(new HttpError('timeout', 'El servidor no respondió a tiempo.'));
    renderAs(TOKEN_COORDINADOR);
    expect(await screen.findByText(/Datos desactualizados/)).toBeInTheDocument();
    expect(screen.getByText(/Sin conexión: se muestran los últimos datos guardados/)).toBeInTheDocument();
    expect(screen.getByText('LE-03', { exact: false })).toBeInTheDocument();
    const badges = screen.getAllByTestId('estado-badge').map((b) => b.dataset.estado);
    expect(badges).not.toContain('HABILITADO');
    expect(screen.getByRole('button', { name: 'Reintentar' })).toBeInTheDocument();
  });

  it('requests the selected estado filter from page 1', async () => {
    const user = userEvent.setup();
    renderAs(TOKEN_COORDINADOR);
    await screen.findByText(/Calculado/);
    await user.selectOptions(screen.getByLabelText('Filtrar por estado'), 'EN_CARENCIA');
    await waitFor(() =>
      expect(listarMock).toHaveBeenLastCalledWith({ estado: 'EN_CARENCIA', pagina: 1, tamano: 10 }),
    );
  });
});

describe('privacy', () => {
  it('stores no cédula nor personal data after a successful POST and GET', async () => {
    const user = userEvent.setup();
    const page = lotesPage(1);
    // Un campo fuera del contrato tampoco debe llegar al almacenamiento.
    (page.items[0] as unknown as Record<string, unknown>).aplicador = { cedula: '93412877' };
    listarMock.mockResolvedValue(page);
    registrarMock.mockResolvedValueOnce(aplicacionRespuesta());
    renderAs(TOKEN_JEFE);
    await llenarFormulario(user);
    await user.click(screen.getByRole('button', { name: 'Registrar aplicación' }));
    await screen.findByText(/Aplicación registrada/);

    const dump = JSON.stringify({ ...localStorage }) + JSON.stringify({ ...sessionStorage });
    expect(localStorage.length).toBe(1);
    expect(dump).not.toContain('93412877');
    expect(dump).not.toContain('2877');
    expect(dump).not.toContain('aplicador');
    expect(dump).not.toContain(TOKEN_JEFE);
    expect(sessionStorage.length).toBe(0);
  });

  it('clears the in-memory session on logout', async () => {
    const user = userEvent.setup();
    renderAs(TOKEN_JEFE);
    await user.click(screen.getByRole('button', { name: 'Cerrar sesión' }));
    expect(sessionStore.get()).toBeNull();
    expect(screen.getByRole('heading', { name: 'Sesión simulada' })).toBeInTheDocument();
  });
});

describe('accessibility', () => {
  it('has no axe violations (WCAG 2.x A/AA) for the jefe screen with list data', async () => {
    const user = userEvent.setup();
    const { container } = renderAs(TOKEN_JEFE);
    await screen.findByText(/Calculado/);
    // Se incluyen errores de campo y la advertencia de dosis en el estado auditado.
    await user.click(screen.getByRole('button', { name: 'Registrar aplicación' }));
    await screen.findByText('Seleccione el lote.');
    const results = await axe.run(container, {
      runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'] },
    });
    expect(results.violations.map((v) => `${v.id}: ${v.help}`)).toEqual([]);
  });
});
