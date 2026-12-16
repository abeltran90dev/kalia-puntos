import { screen, within } from '@testing-library/react'
import {
  abrirSesionYEsperarSaldo,
  BONO_1500,
  colgada,
  json,
  llenarYCanjear,
  PUNTOS_S2001,
  renderizarApp,
  simularServidor,
} from './utilidades'

afterEach(() => vi.unstubAllGlobals())

describe('UI-AC-04 confirmación', () => {
  test('UI_AC_04 201 muestra código y valor en la región viva, mueve el foco y usa el saldo del servidor', async () => {
    // Después del POST, el GET de refresco se queda colgado: el saldo visible tiene que venir del 201.
    simularServidor((s, n) => {
      if (s.metodo === 'POST') return json(201, BONO_1500)
      return n === 1 ? json(200, PUNTOS_S2001) : colgada(s.signal)
    })
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await llenarYCanjear(usuario, '1500', 'T-031')

    const region = screen.getByRole('status')
    expect(await within(region).findByText('K7M2Q9XR4T')).toBeInTheDocument()
    expect(within(region).getByText('$ 15.000')).toBeInTheDocument()
    expect(within(region).getByText(/muéstralo en caja/i)).toBeInTheDocument()
    const titulo = within(region).getByRole('heading', { level: 2, name: 'Tu bono está listo' })
    expect(titulo).toHaveFocus()
    expect(screen.getByText('4.000 puntos')).toBeInTheDocument()
    expect(screen.queryByText('5.500 puntos')).not.toBeInTheDocument()
  })

  test('UI_AC_04 la confirmación no ofrece copiar el código (tableta compartida)', async () => {
    simularServidor((s) => (s.metodo === 'POST' ? json(201, BONO_1500) : json(200, PUNTOS_S2001)))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await llenarYCanjear(usuario, '1500', 'T-031')
    await screen.findByText('K7M2Q9XR4T')

    expect(screen.queryByRole('button', { name: /copiar/i })).not.toBeInTheDocument()
  })

  test('UI_AC_04 "Hacer otro canje" vuelve al formulario vacío', async () => {
    simularServidor((s) => (s.metodo === 'POST' ? json(201, BONO_1500) : json(200, PUNTOS_S2001)))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')

    await usuario.click(await screen.findByRole('button', { name: 'Hacer otro canje' }))

    expect(screen.queryByText('K7M2Q9XR4T')).not.toBeInTheDocument()
    expect(screen.getByLabelText('Puntos a canjear')).toHaveValue('')
    expect(screen.getByLabelText('Puntos a canjear')).toHaveFocus()
  })
})
