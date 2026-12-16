import { useQueryClient } from '@tanstack/react-query'
import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react'

/** Sesión simulada del socio. Vive solo en memoria (D-08): nada en localStorage, sessionStorage ni cookies. */
export type Sesion = { id: string; token: string }

type ValorSesion = {
  sesion: Sesion | null
  /** Cuántas sesiones se han cerrado en esta pestaña (para devolver el foco al inicio). */
  sesionesCerradas: number
  iniciarSesion: (sesion: Sesion) => void
  terminarSesion: () => void
}

const SesionContext = createContext<ValorSesion | null>(null)

export function SesionProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const [sesion, setSesion] = useState<Sesion | null>(null)
  const [sesionesCerradas, setSesionesCerradas] = useState(0)

  const iniciarSesion = useCallback(
    (nueva: Sesion) => {
      queryClient.clear()
      setSesion(nueva)
    },
    [queryClient],
  )

  /**
   * ÚNICA función de limpieza (Terminar, inactividad, 401/403). Vacía la caché de consultas y
   * mutaciones (saldo y bono) y borra la sesión; al desmontarse la pantalla se pierden el
   * formulario y la confirmación.
   */
  const terminarSesion = useCallback(() => {
    void queryClient.cancelQueries()
    queryClient.clear()
    setSesion(null)
    setSesionesCerradas((n) => n + 1)
  }, [queryClient])

  const valor = useMemo(
    () => ({ sesion, sesionesCerradas, iniciarSesion, terminarSesion }),
    [sesion, sesionesCerradas, iniciarSesion, terminarSesion],
  )
  return <SesionContext.Provider value={valor}>{children}</SesionContext.Provider>
}

export function useSesion(): ValorSesion {
  const valor = useContext(SesionContext)
  if (!valor) throw new Error('useSesion requiere <SesionProvider>')
  return valor
}

/** Para componentes que solo existen con una sesión abierta. */
export function useSesionActiva(): ValorSesion & { sesion: Sesion } {
  const valor = useSesion()
  if (!valor.sesion) throw new Error('No hay una sesión activa')
  return valor as ValorSesion & { sesion: Sesion }
}
