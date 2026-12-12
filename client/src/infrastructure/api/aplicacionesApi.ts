import type { Aplicacion, RegistrarAplicacionBody } from '../../domain/types';
import { httpClient } from '../http/httpClient';

export async function registrarAplicacion(
  body: RegistrarAplicacionBody,
  idempotencyKey: string,
): Promise<Aplicacion> {
  const { data } = await httpClient.post<Aplicacion>('/aplicaciones', body, {
    headers: { 'Idempotency-Key': idempotencyKey },
  });
  return data;
}
