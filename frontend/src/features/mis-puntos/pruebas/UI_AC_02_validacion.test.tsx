import { screen } from '@testing-library/react'
import {
  abrirSesionYEsperarSaldo,
  BONO_1500,
  json,
  llenarYCanjear,
  renderizarApp,
  servidorConCanje,
} from './utilidades'

afterEach(() => vi.unstubAllGlobals())

const campoPuntos = () => screen.getByLabelText('Puntos a canjear')
const campoTienda = () => screen.getByLabelText('Tienda donde usarás el bono')

describe('UI-AC-02 validación coherente con el servidor', () => {
  test.each([
    ['', 'web', 'Ingresa los puntos que quieres canjear.'],
    ['500', 'web', 'El mínimo para canjear es 1.000 puntos.'],
    ['1200', 'web', 'Los puntos deben ser múltiplos de 500.'],
    ['15.5', 'web', 'Los puntos deben ser un número entero.'],
    ['abc', 'web', 'Los puntos deben ser un número entero.'],
    ['6000', 'web', 'No tienes puntos suficientes. Tu saldo disponible es 5.500 puntos.'],
  ])('UI_AC_02 puntos %j bloquea el envío con "%s" junto al campo', async (puntos, tienda, mensaje) => {
    const servidor = servidorConCanje(() => json(201, BONO_1500))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await llenarYCanjear(usuario, puntos, tienda)

    const campo = campoPuntos()
    expect(campo).toHaveAttribute('aria-invalid', 'true')
    expect(campo).toHaveAccessibleDescription(expect.stringContaining(mensaje))
    expect(screen.getByText(mensaje)).toBeInTheDocument()
    expect(campo).toHaveFocus()
    expect(servidor.posts()).toHaveLength(0)
  })

  test('UI_AC_02 sin tienda bloquea el envío y marca el select', async () => {
    const servidor = servidorConCanje(() => json(201, BONO_1500))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await llenarYCanjear(usuario, '1500', '')

    expect(campoTienda()).toHaveAttribute('aria-invalid', 'true')
    expect(campoTienda()).toHaveAccessibleDescription('Elige la tienda donde usarás el bono o web.')
    expect(campoPuntos()).toHaveAttribute('aria-invalid', 'false')
    expect(servidor.posts()).toHaveLength(0)
  })

  test('UI_AC_02 las tiendas disponibles son web y T-001 a T-046', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    const opciones = Array.from((campoTienda() as HTMLSelectElement).options).map((o) => o.value)

    expect(opciones).toHaveLength(48) // opción vacía + web + 46 tiendas
    expect(opciones.slice(0, 3)).toEqual(['', 'web', 'T-001'])
    expect(opciones.at(-1)).toBe('T-046')
  })

  test('UI_AC_02 el campo de puntos usa teclado numérico y tiene instrucciones', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    expect(campoPuntos()).toHaveAttribute('inputmode', 'numeric')
    expect(campoPuntos()).toHaveAccessibleDescription('Mínimo 1.000, en múltiplos de 500.')
  })

  test('UI_AC_02 al corregir el valor se quita el error y el envío procede', async () => {
    const servidor = servidorConCanje(() => json(201, BONO_1500))
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1200', 'T-031')

    await usuario.type(campoPuntos(), '{backspace}{backspace}{backspace}500')

    expect(campoPuntos()).toHaveAttribute('aria-invalid', 'false')
    await usuario.click(screen.getByRole('button', { name: 'Canjear' }))
    expect(servidor.posts()).toHaveLength(1)
    expect(servidor.posts()[0]!.cuerpo).toEqual({ puntos: 1500, tienda: 'T-031' })
  })

  test('UI_AC_02 los errores 400 del servidor se muestran junto a su campo', async () => {
    servidorConCanje(() =>
      json(400, {
        codigo: 'validacion',
        mensaje: 'Revisa los datos del canje.',
        errores: [{ campo: 'tienda', mensaje: 'La tienda debe ser de T-001 a T-046 o web.' }],
      }),
    )
    const { usuario } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    await llenarYCanjear(usuario, '1500', 'T-031')

    expect(await screen.findByText('La tienda debe ser de T-001 a T-046 o web.')).toBeInTheDocument()
    expect(campoTienda()).toHaveAttribute('aria-invalid', 'true')
  })
})
