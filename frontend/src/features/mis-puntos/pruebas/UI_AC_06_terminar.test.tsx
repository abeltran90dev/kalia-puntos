import { act, fireEvent, screen } from '@testing-library/react'
import {
  abrirSesionYEsperarSaldo,
  BONO_1500,
  json,
  PUNTOS_S2001,
  llenarYCanjear,
  renderizarApp,
  servidorConCanje,
  simularServidor,
} from './utilidades'

const avanzar = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms))

beforeEach(() => vi.useFakeTimers({ shouldAdvanceTime: true }))
afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

function expectSinRastroDelSocio(container: HTMLElement) {
  expect(screen.getByRole('heading', { name: 'Simular sesión de tableta' })).toBeInTheDocument()
  expect(container.textContent).not.toMatch(/Valentina|5\.500|4\.000|K7M2Q9XR4T|\$ 15\.000/)
  expect(screen.queryByRole('button', { name: 'Terminar' })).not.toBeInTheDocument()
}

describe('UI-AC-06 terminar e inactividad (tabletas compartidas)', () => {
  test('UI_AC_06 "Terminar" borra saldo y bono, vuelve al inicio y enfoca su título', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const { usuario, container } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')
    await screen.findByText('K7M2Q9XR4T')

    await usuario.click(screen.getByRole('button', { name: 'Terminar' }))

    expectSinRastroDelSocio(container)
    expect(screen.getByRole('heading', { name: 'Simular sesión de tableta' })).toHaveFocus()
  })

  test('UI_AC_06 tras terminar, la caché de TanStack Query queda vacía: volver a entrar pide el saldo otra vez', async () => {
    let liberarSegundoGet: () => void = () => {}
    const servidor = simularServidor((_, n) =>
      n === 1 ? json(200, PUNTOS_S2001) : new Promise((r) => (liberarSegundoGet = () => r(json(200, PUNTOS_S2001)))),
    )
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await usuario.click(screen.getByRole('button', { name: 'Terminar' }))

    await usuario.click(screen.getByRole('button', { name: 'Socio de prueba s-2001' }))

    // Nada en caché: se ve la carga y no el saldo anterior.
    expect(await screen.findByText('Cargando tus puntos…')).toBeInTheDocument()
    expect(screen.queryByText('5.500 puntos')).not.toBeInTheDocument()
    act(() => liberarSegundoGet())
    await screen.findByText('5.500 puntos')
    expect(servidor.gets()).toHaveLength(2)
  })

  test('UI_AC_06 120 s sin interacción cierran la sesión aunque haya un bono en pantalla', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const { usuario, container } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')
    await screen.findByText('K7M2Q9XR4T')

    await avanzar(120_000)

    expectSinRastroDelSocio(container)
  })

  test('UI_AC_06 cualquier interacción reinicia el contador de inactividad', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await avanzar(100_000)
    fireEvent.keyDown(window, { key: 'a' })
    await avanzar(100_000)
    fireEvent.pointerDown(window)
    await avanzar(100_000)
    fireEvent.touchStart(window)
    await avanzar(119_000)
    expect(screen.getByText('5.500 puntos')).toBeInTheDocument()

    await avanzar(1_000)
    expect(screen.getByRole('heading', { name: 'Simular sesión de tableta' })).toBeInTheDocument()
  })

  test('UI_AC_06 al cerrar la sesión se retiran los listeners de inactividad', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const quitar = vi.spyOn(window, 'removeEventListener')
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await usuario.click(screen.getByRole('button', { name: 'Terminar' }))

    const eventos = quitar.mock.calls.map(([tipo]) => tipo)
    expect(eventos).toEqual(expect.arrayContaining(['pointerdown', 'keydown', 'touchstart']))
  })

  test('UI_AC_06 en todo el flujo nunca se escribe en localStorage, sessionStorage ni cookies', async () => {
    const setItem = vi.spyOn(Storage.prototype, 'setItem')
    servidorConCanje(() => json(201, BONO_1500))
    const { usuario } = renderizarApp()

    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')
    await screen.findByText('K7M2Q9XR4T')
    await usuario.click(screen.getByRole('button', { name: 'Terminar' }))

    expect(setItem).not.toHaveBeenCalled()
    expect(localStorage).toHaveLength(0)
    expect(sessionStorage).toHaveLength(0)
    expect(document.cookie).toBe('')
  })
})
