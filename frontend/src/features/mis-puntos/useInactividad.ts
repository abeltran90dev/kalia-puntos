import { useEffect, useRef } from 'react'

export const INACTIVIDAD_MS = 120_000

const EVENTOS = ['pointerdown', 'keydown', 'touchstart'] as const

/**
 * Llama a `alExpirar` tras `ms` sin interacción (UI-AC-06, D-08). Cualquier toque o tecla reinicia
 * el contador. Al desmontar retira sus listeners y su temporizador.
 */
export function useInactividad(ms: number, alExpirar: () => void) {
  const callback = useRef(alExpirar)

  useEffect(() => {
    callback.current = alExpirar
  }, [alExpirar])

  useEffect(() => {
    let temporizador = setTimeout(() => callback.current(), ms)
    const reiniciar = () => {
      clearTimeout(temporizador)
      temporizador = setTimeout(() => callback.current(), ms)
    }
    for (const evento of EVENTOS) window.addEventListener(evento, reiniciar, { passive: true })
    return () => {
      clearTimeout(temporizador)
      for (const evento of EVENTOS) window.removeEventListener(evento, reiniciar)
    }
  }, [ms])
}
