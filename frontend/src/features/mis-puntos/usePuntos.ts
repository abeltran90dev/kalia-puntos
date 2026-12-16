import { useQuery } from '@tanstack/react-query'
import { useEffect } from 'react'
import { esReintentable, esSesionInvalida, obtenerPuntos } from './api'
import { useSesionActiva } from './sesion'

export const clavePuntos = (idSocio: string) => ['puntos', idSocio] as const

/** GET del saldo. Nada se conserva al dejar de usarse (gcTime 0) y solo se reintenta ante fallos de red. */
export function usePuntos() {
  const { sesion, terminarSesion } = useSesionActiva()

  const consulta = useQuery({
    queryKey: clavePuntos(sesion.id),
    queryFn: ({ signal }) => obtenerPuntos(sesion, signal),
    gcTime: 0,
    staleTime: 0,
    retry: (fallos, error) => esReintentable(error) && fallos < 2,
    retryDelay: 1000,
  })

  useEffect(() => {
    if (esSesionInvalida(consulta.error)) terminarSesion()
  }, [consulta.error, terminarSesion])

  return consulta
}
