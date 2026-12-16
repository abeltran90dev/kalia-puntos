import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { vi } from 'vitest'
import App from '../../../App'
import type { Puntos } from '../api'

export type SolicitudFalsa = {
  metodo: string
  url: string
  headers: Headers
  cuerpo: unknown
  signal: AbortSignal | undefined
}

export const PUNTOS_S2001: Puntos = {
  socio: { nombre: 'Valentina Rojas Cárdenas', nivel: 'Oro' },
  saldo_disponible: 5500,
  proximo_vencimiento: { puntos: 1000, fecha: '2026-12-25T15:00:00+00:00' },
}

export const BONO_1500 = {
  codigo_bono: 'K7M2Q9XR4T',
  valor_bono: 15000,
  puntos_canjeados: 1500,
  saldo_disponible: 4000,
  emitido_en: '2026-12-15T15:00:00+00:00',
}

export function json(estado: number, cuerpo: unknown): Response {
  return new Response(JSON.stringify(cuerpo), {
    status: estado,
    headers: { 'Content-Type': 'application/json' },
  })
}

/** Una solicitud que nunca responde: solo termina cuando se aborta (timeout del cliente o desmontaje). */
export function colgada(signal: AbortSignal | undefined): Promise<Response> {
  return new Promise((_, rechazar) => {
    signal?.addEventListener('abort', () => rechazar(new DOMException('Abortada', 'AbortError')))
  })
}

/**
 * Reemplaza fetch por un manejador. Devuelve la lista de solicitudes recibidas para inspeccionar
 * método, encabezados (Idempotency-Key) y cuerpo.
 */
export function simularServidor(manejador: (s: SolicitudFalsa, n: number) => Response | Promise<Response>) {
  const solicitudes: SolicitudFalsa[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string, init: RequestInit = {}) => {
      const s: SolicitudFalsa = {
        metodo: init.method ?? 'GET',
        url,
        headers: new Headers(init.headers),
        cuerpo: typeof init.body === 'string' ? JSON.parse(init.body) : undefined,
        signal: init.signal ?? undefined,
      }
      solicitudes.push(s)
      return manejador(s, solicitudes.length)
    }),
  )
  return {
    solicitudes,
    gets: () => solicitudes.filter((s) => s.metodo === 'GET'),
    posts: () => solicitudes.filter((s) => s.metodo === 'POST'),
  }
}

/** Servidor con el GET de s-2001 y el POST que se indique. */
export function servidorConCanje(post: (s: SolicitudFalsa, n: number) => Response | Promise<Response>) {
  let numeroPost = 0
  return simularServidor((s) => (s.metodo === 'GET' ? json(200, PUNTOS_S2001) : post(s, ++numeroPost)))
}

export function renderizarApp() {
  const usuario = userEvent.setup({
    advanceTimers: (ms) => {
      if (vi.isFakeTimers()) vi.advanceTimersByTime(ms)
    },
  })
  const resultado = render(<App />)
  return { usuario, ...resultado }
}

export async function abrirSesion(usuario: ReturnType<typeof userEvent.setup>, id = 's-2001') {
  await usuario.click(screen.getByRole('button', { name: `Socio de prueba ${id}` }))
}

/** Abre la sesión de s-2001 y espera a que el saldo esté en pantalla. */
export async function abrirSesionYEsperarSaldo(usuario: ReturnType<typeof userEvent.setup>) {
  await abrirSesion(usuario)
  await screen.findByText('5.500 puntos')
}

export async function llenarYCanjear(
  usuario: ReturnType<typeof userEvent.setup>,
  puntos: string,
  tienda: string,
) {
  const campo = screen.getByLabelText('Puntos a canjear')
  await usuario.clear(campo)
  if (puntos) await usuario.type(campo, puntos)
  await usuario.selectOptions(screen.getByLabelText('Tienda donde usarás el bono'), tienda)
  await usuario.click(screen.getByRole('button', { name: /canjear/i }))
}
