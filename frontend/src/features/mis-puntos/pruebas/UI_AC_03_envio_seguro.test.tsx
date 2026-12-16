import { act, screen } from '@testing-library/react'
import {
  abrirSesionYEsperarSaldo,
  BONO_1500,
  colgada,
  json,
  llenarYCanjear,
  renderizarApp,
  servidorConCanje,
} from './utilidades'

beforeEach(() => vi.useFakeTimers({ shouldAdvanceTime: true }))
afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

const clave = (s: { headers: Headers }) => s.headers.get('Idempotency-Key')
const avanzar = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms))

describe('UI-AC-03 envío seguro ante red lenta', () => {
  test('UI_AC_03 doble clic envía un solo POST y el botón queda deshabilitado y aria-busy', async () => {
    const servidor = servidorConCanje((s) => colgada(s.signal))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await usuario.type(screen.getByLabelText('Puntos a canjear'), '1500')
    await usuario.selectOptions(screen.getByLabelText('Tienda donde usarás el bono'), 'T-031')

    await usuario.dblClick(screen.getByRole('button', { name: 'Canjear' }))

    const boton = screen.getByRole('button', { name: 'Canjeando…' })
    expect(boton).toBeDisabled()
    expect(boton).toHaveAttribute('aria-busy', 'true')
    expect(servidor.posts()).toHaveLength(1)
    expect(clave(servidor.posts()[0]!)).toMatch(/^[0-9a-f-]{36}$/)
  })

  test('UI_AC_03 tras timeout de 12 s reintenta solo una vez y "Reintentar" usa la misma clave', async () => {
    const servidor = servidorConCanje((s, n) => (n < 3 ? colgada(s.signal) : json(201, BONO_1500)))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')

    await avanzar(11_999)
    expect(servidor.posts()).toHaveLength(1) // aún no vence el timeout de 12 s
    await avanzar(1 + 1000) // timeout y espera del reintento automático
    expect(servidor.posts()).toHaveLength(2)
    expect(screen.getByText(/seguimos intentando con el mismo canje/i)).toBeInTheDocument()
    await avanzar(12_000) // segundo timeout → se muestra Reintentar

    expect(await screen.findByRole('alert')).toHaveTextContent('No pudimos comunicarnos con el servidor')
    await usuario.click(screen.getByRole('button', { name: 'Reintentar' }))

    expect(await screen.findByText('K7M2Q9XR4T')).toBeInTheDocument()
    const claves = servidor.posts().map(clave)
    expect(claves).toHaveLength(3)
    expect(new Set(claves).size).toBe(1)
    expect(servidor.posts().map((p) => p.cuerpo)).toEqual(Array(3).fill({ puntos: 1500, tienda: 'T-031' }))
  })

  test('UI_AC_03 si el usuario cambia los valores tras un fallo, la clave es nueva', async () => {
    const servidor = servidorConCanje((_, n) => (n <= 2 ? Promise.reject(new TypeError('Failed to fetch')) : json(201, BONO_1500)))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')
    await avanzar(1000) // reintento automático (también falla)
    await screen.findByRole('button', { name: 'Reintentar' })

    await llenarYCanjear(usuario, '2000', 'T-031')

    await screen.findByText('K7M2Q9XR4T')
    const [primera, reintento, cambiada] = servidor.posts().map(clave)
    expect(reintento).toBe(primera)
    expect(cambiada).not.toBe(primera)
  })

  test('UI_AC_03 tras un 201 el siguiente canje usa una clave nueva', async () => {
    const servidor = servidorConCanje(() => json(201, BONO_1500))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')
    await usuario.click(await screen.findByRole('button', { name: 'Hacer otro canje' }))

    await llenarYCanjear(usuario, '1500', 'T-031')

    await screen.findByText('K7M2Q9XR4T')
    const [a, b] = servidor.posts().map(clave)
    expect(b).not.toBe(a)
  })

  test('UI_AC_03 el timeout del cliente es de 12 s', async () => {
    const { TIMEOUT_MS } = await import('../api')
    expect(TIMEOUT_MS).toBe(12_000)
  })
})
