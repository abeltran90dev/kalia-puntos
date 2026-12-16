import { screen } from '@testing-library/react'
import {
  abrirSesion,
  abrirSesionYEsperarSaldo,
  BONO_1500,
  json,
  llenarYCanjear,
  PUNTOS_S2001,
  renderizarApp,
  servidorConCanje,
  simularServidor,
} from './utilidades'

beforeEach(() => vi.useFakeTimers({ shouldAdvanceTime: true }))
afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

const SALDO_INSUFICIENTE = {
  codigo: 'saldo_insuficiente',
  mensaje: 'No tienes puntos suficientes. Tu saldo disponible es 3.000 puntos.',
}

describe('UI-AC-05 saldo insuficiente y errores', () => {
  test('UI_AC_05 422 muestra el mensaje específico con el saldo actual y refresca el saldo', async () => {
    // Otro dispositivo canjeó mientras tanto: el servidor responde 422 y el GET trae el saldo nuevo.
    let saldo = 5500
    const servidor = simularServidor((s) => {
      if (s.metodo === 'POST') {
        saldo = 3000
        return json(422, SALDO_INSUFICIENTE)
      }
      return json(200, { ...PUNTOS_S2001, saldo_disponible: saldo })
    })
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await llenarYCanjear(usuario, '5000', 'web')

    expect(await screen.findByRole('alert')).toHaveTextContent(SALDO_INSUFICIENTE.mensaje)
    expect(await screen.findByText('3.000 puntos')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Reintentar' })).not.toBeInTheDocument()
    expect(servidor.gets()).toHaveLength(2)
  })

  test('UI_AC_05 401 en el canje vuelve al inicio y no deja datos del socio', async () => {
    servidorConCanje(() => json(401, { codigo: 'no_autenticado', mensaje: 'Tu sesión no es válida.' }))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await llenarYCanjear(usuario, '1500', 'T-031')

    expect(await screen.findByRole('heading', { name: 'Simular sesión de tableta' })).toHaveFocus()
    expect(screen.queryByText(/Valentina|5\.500/)).not.toBeInTheDocument()
  })

  test.each([401, 403])('UI_AC_05 %i en la consulta del saldo vuelve al inicio', async (estado) => {
    simularServidor(() => json(estado, { codigo: 'x', mensaje: 'x' }))
    const { usuario } = renderizarApp()

    await abrirSesion(usuario)

    expect(await screen.findByRole('heading', { name: 'Simular sesión de tableta' })).toBeInTheDocument()
  })

  test('UI_AC_05 red caída muestra "Reintentar" y reintentar usa la misma clave', async () => {
    const servidor = servidorConCanje((_, n) => (n <= 2 ? Promise.reject(new TypeError('Failed to fetch')) : json(201, BONO_1500)))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await llenarYCanjear(usuario, '1500', 'T-031')

    expect(await screen.findByRole('alert', {}, { timeout: 3000 })).toHaveTextContent('No pudimos comunicarnos con el servidor')
    await usuario.click(screen.getByRole('button', { name: 'Reintentar' }))
    expect(await screen.findByText('K7M2Q9XR4T')).toBeInTheDocument()
    expect(new Set(servidor.posts().map((p) => p.headers.get('Idempotency-Key'))).size).toBe(1)
  })

  test('UI_AC_05 un 5xx no se reintenta solo, pero ofrece "Reintentar" con la misma clave', async () => {
    const servidor = servidorConCanje((_, n) =>
      n === 1 ? json(500, { codigo: 'error_interno', mensaje: 'Ocurrió un error inesperado.' }) : json(201, BONO_1500),
    )
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await llenarYCanjear(usuario, '1500', 'T-031')

    expect(await screen.findByRole('alert')).toHaveTextContent('El servicio no respondió como esperábamos')
    expect(servidor.posts()).toHaveLength(1)
    await usuario.click(screen.getByRole('button', { name: 'Reintentar' }))
    await screen.findByText('K7M2Q9XR4T')
    const [a, b] = servidor.posts().map((p) => p.headers.get('Idempotency-Key'))
    expect(b).toBe(a)
  })

  test('UI_AC_05 409 muestra el mensaje y el siguiente intento usa una clave nueva', async () => {
    const servidor = servidorConCanje((_, n) =>
      n === 1
        ? json(409, { codigo: 'idempotencia_conflicto', mensaje: 'Esta solicitud de canje ya se usó con otros datos.' })
        : json(201, BONO_1500),
    )
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')
    expect(await screen.findByRole('alert')).toHaveTextContent('ya se usó con otros datos')

    await usuario.click(screen.getByRole('button', { name: 'Canjear' }))

    await screen.findByText('K7M2Q9XR4T')
    const [a, b] = servidor.posts().map((p) => p.headers.get('Idempotency-Key'))
    expect(b).not.toBe(a)
  })

  test('UI_AC_05 la consulta del saldo con la red caída ofrece "Reintentar"', async () => {
    let fallar = true
    simularServidor(() => (fallar ? Promise.reject(new TypeError('Failed to fetch')) : json(200, PUNTOS_S2001)))
    const { usuario } = renderizarApp()
    await abrirSesion(usuario)

    expect(await screen.findByRole('alert', {}, { timeout: 5000 })).toHaveTextContent('No pudimos cargar tus puntos')
    fallar = false
    await usuario.click(screen.getByRole('button', { name: 'Reintentar' }))

    expect(await screen.findByText('5.500 puntos')).toBeInTheDocument()
  })
})
