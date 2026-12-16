const numero = new Intl.NumberFormat('es-CO', { useGrouping: 'always' } as Intl.NumberFormatOptions)
const pesos = new Intl.NumberFormat('es-CO', { style: 'currency', currency: 'COP', maximumFractionDigits: 0 })
const fecha = new Intl.DateTimeFormat('es-CO', { dateStyle: 'long', timeZone: 'America/Bogota' })

/** 5500 → "5.500" */
export const formatoPuntos = (puntos: number): string => numero.format(puntos)

/** 15000 → "$ 15.000" */
export const formatoPesos = (valor: number): string => pesos.format(valor)

/** ISO-8601 → "25 de diciembre de 2026" (hora de Colombia) */
export const formatoFecha = (iso: string): string => fecha.format(new Date(iso))
