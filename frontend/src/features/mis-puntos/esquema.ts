import { z } from 'zod'
import { formatoPuntos } from './formato'

/**
 * Reglas del canje (UI-AC-02). Son las mismas del servidor (ValidadorCanje.cs) y con los mismos
 * textos; contrato/casos-validacion.json las prueba en ambos lados (D-10).
 */
export const PUNTOS_MINIMOS = 1000
export const MULTIPLO_PUNTOS = 500
const ENTERO_MAXIMO = 2_147_483_647 // int32 del servidor

export const TIENDAS: readonly string[] = [
  'web',
  ...Array.from({ length: 46 }, (_, i) => `T-${String(i + 1).padStart(3, '0')}`),
]

export const MENSAJES = {
  puntosRequeridos: 'Ingresa los puntos que quieres canjear.',
  puntosEntero: 'Los puntos deben ser un número entero.',
  puntosMinimo: 'El mínimo para canjear es 1.000 puntos.',
  puntosMultiplo: 'Los puntos deben ser múltiplos de 500.',
  puntosSaldo: (saldo: number) =>
    `No tienes puntos suficientes. Tu saldo disponible es ${formatoPuntos(saldo)} puntos.`,
  tiendaRequerida: 'Elige la tienda donde usarás el bono o web.',
  tiendaInvalida: 'La tienda debe ser de T-001 a T-046 o web.',
} as const

/**
 * Convierte el texto del campo en número: vacío → null (requerido); solo dígitos → número;
 * cualquier otra cosa (decimales, separadores, letras) → NaN (no entero).
 */
export function puntosDesdeTexto(texto: string): number | null {
  const limpio = texto.trim()
  if (limpio === '') return null
  return /^\d+$/.test(limpio) ? Number(limpio) : Number.NaN
}

/** El esquema depende del saldo que entregó el GET: el cliente no calcula el saldo, solo lo compara. */
export function crearEsquemaCanje(saldo: number) {
  return z.object({
    puntos: z.unknown().transform((valor, ctx): number => {
      const fallar = (message: string) => {
        ctx.addIssue({ code: 'custom', message })
        return z.NEVER
      }
      if (valor === null || valor === undefined || valor === '') return fallar(MENSAJES.puntosRequeridos)
      if (typeof valor !== 'number' || !Number.isInteger(valor) || Math.abs(valor) > ENTERO_MAXIMO)
        return fallar(MENSAJES.puntosEntero)
      if (valor < PUNTOS_MINIMOS) return fallar(MENSAJES.puntosMinimo)
      if (valor % MULTIPLO_PUNTOS !== 0) return fallar(MENSAJES.puntosMultiplo)
      if (valor > saldo) return fallar(MENSAJES.puntosSaldo(saldo))
      return valor
    }),
    tienda: z.unknown().transform((valor, ctx): string => {
      if (typeof valor !== 'string' || valor === '') {
        ctx.addIssue({ code: 'custom', message: MENSAJES.tiendaRequerida })
        return z.NEVER
      }
      if (!TIENDAS.includes(valor)) {
        ctx.addIssue({ code: 'custom', message: MENSAJES.tiendaInvalida })
        return z.NEVER
      }
      return valor
    }),
  })
}

export type DatosCanje = z.output<ReturnType<typeof crearEsquemaCanje>>
