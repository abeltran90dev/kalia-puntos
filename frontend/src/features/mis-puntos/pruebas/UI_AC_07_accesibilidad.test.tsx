import { screen } from '@testing-library/react'
import { axe } from 'vitest-axe'
import { cspSoloEnBuild, POLITICA_CSP } from '../../../../csp'
import {
  abrirSesionYEsperarSaldo,
  BONO_1500,
  json,
  llenarYCanjear,
  renderizarApp,
  servidorConCanje,
} from './utilidades'

afterEach(() => vi.unstubAllGlobals())

describe('UI-AC-07 accesibilidad automática (axe)', () => {
  test('UI_AC_07 inicio sin violaciones', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const { container } = renderizarApp()

    expect(await axe(container)).toHaveNoViolations()
  })

  test('UI_AC_07 pantalla principal sin violaciones', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const { usuario, container } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)

    expect(await axe(container)).toHaveNoViolations()
  })

  test('UI_AC_07 formulario con errores sin violaciones', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const { usuario, container } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '700', '')

    expect(screen.getByLabelText('Puntos a canjear')).toHaveAttribute('aria-invalid', 'true')
    expect(await axe(container)).toHaveNoViolations()
  })

  test('UI_AC_07 aviso de error del servidor sin violaciones', async () => {
    servidorConCanje(() => json(422, { codigo: 'saldo_insuficiente', mensaje: 'No tienes puntos suficientes.' }))
    const { usuario, container } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')
    await screen.findByRole('alert')

    expect(await axe(container)).toHaveNoViolations()
  })

  test('UI_AC_07 confirmación sin violaciones', async () => {
    servidorConCanje(() => json(201, BONO_1500))
    const { usuario, container } = renderizarApp()
    await abrirSesionYEsperarSaldo(usuario)
    await llenarYCanjear(usuario, '1500', 'T-031')
    await screen.findByText('K7M2Q9XR4T')

    expect(await axe(container)).toHaveNoViolations()
  })
})

describe('Seguridad del documento', () => {
  test('UI_AC_07 la CSP solo se agrega en el build y no permite orígenes de terceros', () => {
    const plugin = cspSoloEnBuild()
    const transformar = plugin.transformIndexHtml as (html: string) => string

    expect(plugin.apply).toBe('build')
    expect(POLITICA_CSP).toBe(
      "default-src 'self'; script-src 'self'; connect-src 'self'; style-src 'self'; frame-ancestors 'none'",
    )
    const html = transformar('<html><head><meta charset="UTF-8" /></head><body></body></html>')
    expect(html).toContain(`<meta http-equiv="Content-Security-Policy" content="${POLITICA_CSP}" />`)
  })
})
