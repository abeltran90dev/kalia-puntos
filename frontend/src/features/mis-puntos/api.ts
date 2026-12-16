import { z } from 'zod'
import type { DatosCanje } from './esquema'
import type { Sesion } from './sesion'

/** Mayor que el corte de 10 s del gateway: si el gateway corta, el cliente se entera antes de rendirse (D-09). */
export const TIMEOUT_MS = 12_000

const esquemaPuntos = z.object({
  socio: z.object({ nombre: z.string(), nivel: z.string() }),
  saldo_disponible: z.number().int(),
  proximo_vencimiento: z.object({ puntos: z.number().int(), fecha: z.string() }).nullable(),
})
export type Puntos = z.infer<typeof esquemaPuntos>

const esquemaBono = z.object({
  codigo_bono: z.string(),
  valor_bono: z.number(),
  puntos_canjeados: z.number().int(),
  saldo_disponible: z.number().int(),
  emitido_en: z.string(),
})
export type Bono = z.infer<typeof esquemaBono>

const esquemaError = z.object({
  codigo: z.string().optional(),
  mensaje: z.string().optional(),
  errores: z.array(z.object({ campo: z.string(), mensaje: z.string() })).optional(),
})

/** Todos los fallos posibles de la API, discriminados por `tipo`. */
export type ErrorApi =
  | { tipo: 'validacion'; mensaje: string; errores: { campo: string; mensaje: string }[] }
  | { tipo: 'no_autenticado'; mensaje: string }
  | { tipo: 'prohibido'; mensaje: string }
  | { tipo: 'no_encontrado'; mensaje: string }
  | { tipo: 'conflicto'; mensaje: string }
  | { tipo: 'saldo_insuficiente'; mensaje: string }
  | { tipo: 'timeout'; mensaje: string }
  | { tipo: 'red'; mensaje: string }
  | { tipo: 'servidor'; mensaje: string; estado: number }

/** Error lanzado por el cliente. `message` es solo el tipo: nunca lleva token, bono ni datos del socio. */
export class FalloApi extends Error {
  readonly error: ErrorApi

  constructor(error: ErrorApi) {
    super(error.tipo)
    this.name = 'FalloApi'
    this.error = error
  }
}

const SIN_CONEXION = 'No pudimos comunicarnos con el servidor. Revisa la conexión e intenta de nuevo.'
const ERROR_SERVIDOR = 'El servicio no respondió como esperábamos. Intenta de nuevo en unos segundos.'

export const tipoDeFallo = (e: unknown): ErrorApi['tipo'] | null => (e instanceof FalloApi ? e.error.tipo : null)
export const esReintentable = (e: unknown) => ['timeout', 'red'].includes(tipoDeFallo(e) ?? '')
export const esSesionInvalida = (e: unknown) => ['no_autenticado', 'prohibido'].includes(tipoDeFallo(e) ?? '')

function mapearError(estado: number, cuerpo: unknown): ErrorApi {
  const datos = esquemaError.safeParse(cuerpo)
  const recibido = datos.success ? datos.data : {}
  const mensaje = recibido.mensaje ?? ERROR_SERVIDOR
  switch (estado) {
    case 400:
      return { tipo: 'validacion', mensaje, errores: recibido.errores ?? [] }
    case 401:
      return { tipo: 'no_autenticado', mensaje }
    case 403:
      return { tipo: 'prohibido', mensaje }
    case 404:
      return { tipo: 'no_encontrado', mensaje }
    case 409:
      return { tipo: 'conflicto', mensaje }
    case 422:
      return { tipo: 'saldo_insuficiente', mensaje }
    default:
      return { tipo: 'servidor', mensaje: ERROR_SERVIDOR, estado }
  }
}

type Opciones = {
  metodo?: 'GET' | 'POST'
  cuerpo?: unknown
  encabezados?: Record<string, string>
  signal?: AbortSignal
}

async function solicitar<T>(ruta: string, sesion: Sesion, esquema: z.ZodType<T>, opciones: Opciones = {}): Promise<T> {
  const control = new AbortController()
  let porTimeout = false
  const temporizador = setTimeout(() => {
    porTimeout = true
    control.abort()
  }, TIMEOUT_MS)
  const abortarDesdeFuera = () => control.abort()
  opciones.signal?.addEventListener('abort', abortarDesdeFuera, { once: true })

  try {
    const respuesta = await fetch(ruta, {
      method: opciones.metodo ?? 'GET',
      headers: {
        Accept: 'application/json',
        Authorization: `Bearer ${sesion.token}`,
        ...(opciones.cuerpo !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...opciones.encabezados,
      },
      body: opciones.cuerpo !== undefined ? JSON.stringify(opciones.cuerpo) : undefined,
      signal: control.signal,
      cache: 'no-store',
      credentials: 'omit',
    })
    const cuerpo: unknown = await respuesta.json().catch(() => null)

    if (!respuesta.ok) throw new FalloApi(mapearError(respuesta.status, cuerpo))
    const datos = esquema.safeParse(cuerpo)
    if (!datos.success) throw new FalloApi({ tipo: 'servidor', mensaje: ERROR_SERVIDOR, estado: respuesta.status })
    return datos.data
  } catch (e) {
    if (e instanceof FalloApi) throw e
    if (porTimeout) throw new FalloApi({ tipo: 'timeout', mensaje: SIN_CONEXION })
    if (opciones.signal?.aborted) throw e // cancelación pedida por quien llamó (desmontaje, fin de sesión)
    throw new FalloApi({ tipo: 'red', mensaje: SIN_CONEXION })
  } finally {
    clearTimeout(temporizador)
    opciones.signal?.removeEventListener('abort', abortarDesdeFuera)
  }
}

const rutaSocio = (sesion: Sesion) => `/api/v1/socios/${encodeURIComponent(sesion.id)}`

export const obtenerPuntos = (sesion: Sesion, signal?: AbortSignal) =>
  solicitar(`${rutaSocio(sesion)}/puntos`, sesion, esquemaPuntos, { signal })

export const canjear = (sesion: Sesion, datos: DatosCanje, idempotencyKey: string, signal?: AbortSignal) =>
  solicitar(`${rutaSocio(sesion)}/redenciones`, sesion, esquemaBono, {
    metodo: 'POST',
    cuerpo: { puntos: datos.puntos, tienda: datos.tienda },
    encabezados: { 'Idempotency-Key': idempotencyKey },
    signal,
  })
