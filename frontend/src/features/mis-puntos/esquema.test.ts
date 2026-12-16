import contrato from '../../../../contrato/casos-validacion.json'
import { crearEsquemaCanje, puntosDesdeTexto, TIENDAS } from './esquema'

type Caso = {
  nombre: string
  puntos: number | null
  tienda: string | null
  saldo: number
  valido: boolean
  campo?: 'puntos' | 'tienda'
  mensaje?: string
}

describe('UI_AC_02 validación espejo con el servidor (contrato/casos-validacion.json)', () => {
  test.each(contrato.casos as Caso[])('UI_AC_02 $nombre', (caso) => {
    const resultado = crearEsquemaCanje(caso.saldo).safeParse({ puntos: caso.puntos, tienda: caso.tienda })

    expect(resultado.success).toBe(caso.valido)
    if (!caso.valido) {
      const errores = resultado.error!.issues.filter((i) => i.path[0] === caso.campo)
      expect(errores.map((e) => e.message)).toEqual([caso.mensaje])
    }
  })
})

describe('UI_AC_02 esquema', () => {
  test('UI_AC_02 la lista de tiendas es web + T-001..T-046', () => {
    expect(TIENDAS).toHaveLength(47)
    expect(TIENDAS[0]).toBe('web')
    expect(TIENDAS[1]).toBe('T-001')
    expect(TIENDAS.at(-1)).toBe('T-046')
  })

  test.each([
    ['1500', 1500],
    [' 2000 ', 2000],
    ['', null],
    ['   ', null],
    ['15.5', Number.NaN],
    ['1.500', Number.NaN],
    ['abc', Number.NaN],
  ])('UI_AC_02 el texto %j del campo se convierte en %s', (texto, esperado) => {
    expect(puntosDesdeTexto(texto)).toEqual(esperado)
  })

  test('UI_AC_02 texto no numérico se reporta como no entero', () => {
    const r = crearEsquemaCanje(5500).safeParse({ puntos: puntosDesdeTexto('abc'), tienda: 'web' })

    expect(r.success).toBe(false)
    expect(r.error!.issues[0]!.message).toBe('Los puntos deben ser un número entero.')
  })

  test('UI_AC_02 reporta los dos campos a la vez', () => {
    const r = crearEsquemaCanje(5500).safeParse({ puntos: 700, tienda: 'T-999' })

    expect(r.error!.issues.map((i) => i.path[0]).sort()).toEqual(['puntos', 'tienda'])
  })
})
