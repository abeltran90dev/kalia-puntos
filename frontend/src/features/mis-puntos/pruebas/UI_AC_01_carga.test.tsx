import { screen, within } from '@testing-library/react'
import { colgada, json, PUNTOS_S2001, renderizarApp, abrirSesion, simularServidor } from './utilidades'

afterEach(() => vi.unstubAllGlobals())

describe('UI-AC-01 carga y datos', () => {
  test('UI_AC_01 el inicio ofrece 3 socios de prueba sin mostrar nombres ni tokens', () => {
    simularServidor(() => json(200, PUNTOS_S2001))
    const { container } = renderizarApp()

    expect(screen.getByRole('heading', { level: 1, name: 'Simular sesión de tableta' })).toBeInTheDocument()
    for (const id of ['s-2001', 's-2002', 's-2003'])
      expect(screen.getByRole('button', { name: `Socio de prueba ${id}` })).toBeInTheDocument()
    expect(container.textContent).not.toMatch(/ses_|Valentina|Julián|Paola/)
  })

  test('UI_AC_01 muestra un estado de carga accesible mientras llega el GET', async () => {
    simularServidor((s) => colgada(s.signal))
    const { usuario } = renderizarApp()

    await abrirSesion(usuario)

    expect(await screen.findByRole('status')).toHaveTextContent('Cargando tus puntos…')
    expect(screen.getByRole('region', { name: 'Mis puntos' })).toHaveAttribute('aria-busy', 'true')
  })

  test('UI_AC_01 luego muestra nombre, nivel, saldo y próximo vencimiento con su fecha', async () => {
    const servidor = simularServidor(() => json(200, PUNTOS_S2001))
    const { usuario } = renderizarApp()

    await abrirSesion(usuario)

    const region = screen.getByRole('region', { name: 'Mis puntos' })
    expect(await within(region).findByText('Valentina Rojas Cárdenas')).toBeInTheDocument()
    expect(within(region).getByText('Nivel Oro')).toBeInTheDocument()
    expect(within(region).getByText('5.500 puntos')).toBeInTheDocument()
    expect(within(region).getByText('1.000 puntos vencen el 25 de diciembre de 2026')).toBeInTheDocument()
    expect(region).toHaveAttribute('aria-busy', 'false')

    const [get] = servidor.gets()
    expect(get!.url).toBe('/api/v1/socios/s-2001/puntos')
    expect(get!.headers.get('Authorization')).toBe('Bearer ses_8Hk2Lm4Qp7Rt9Vx1Nb6c')
  })

  test('UI_AC_01 sin vencimiento muestra "No tienes puntos por vencer"', async () => {
    simularServidor(() => json(200, { ...PUNTOS_S2001, saldo_disponible: 0, proximo_vencimiento: null }))
    const { usuario } = renderizarApp()

    await abrirSesion(usuario)

    expect(await screen.findByText('No tienes puntos por vencer')).toBeInTheDocument()
    expect(screen.getByText('0 puntos')).toBeInTheDocument()
  })

  test('UI_AC_01 muestra el saldo tal como viene del servidor, sin recalcularlo', async () => {
    // Un saldo que no cuadra con el vencimiento se muestra igual: el cliente no calcula (prohibición 4).
    simularServidor(() => json(200, { ...PUNTOS_S2001, saldo_disponible: 123 }))
    const { usuario } = renderizarApp()

    await abrirSesion(usuario)

    expect(await screen.findByText('123 puntos')).toBeInTheDocument()
  })

  test('UI_AC_01 una respuesta que no cumple el contrato se trata como error del servidor', async () => {
    simularServidor(() => json(200, { saldo: 'mucho' }))
    const { usuario } = renderizarApp()

    await abrirSesion(usuario)

    expect(await screen.findByRole('alert')).toHaveTextContent('No pudimos cargar tus puntos')
    expect(screen.getByRole('button', { name: 'Reintentar' })).toBeInTheDocument()
  })
})
