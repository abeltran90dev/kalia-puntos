import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useRef } from 'react'
import { canjear, esReintentable, esSesionInvalida, FalloApi, tipoDeFallo, type Bono, type Puntos } from './api'
import type { DatosCanje } from './esquema'
import { useSesionActiva } from './sesion'
import { clavePuntos } from './usePuntos'

type Intento = { clave: string; firma: string }
type Variables = { datos: DatosCanje; clave: string }

const firmaDe = (d: DatosCanje) => `${d.puntos}|${d.tienda}`

/**
 * Canje con una Idempotency-Key por intento (D-04, D-09, UI-AC-03):
 * - la clave se crea al confirmar un intento y se guarda en un ref;
 * - el reintento automático (1, tras timeout o red) y "Reintentar" reutilizan la misma clave;
 * - se genera otra solo si cambian los valores, tras un 201 o tras un 409.
 */
export function useCanje() {
  const { sesion, terminarSesion } = useSesionActiva()
  const queryClient = useQueryClient()
  const intento = useRef<Intento | null>(null)
  const enviando = useRef(false)
  const abortar = useRef<AbortController | null>(null)

  // Si la pantalla se desmonta (Terminar, inactividad) se aborta la solicitud en curso.
  useEffect(() => () => abortar.current?.abort(), [])

  const mutacion = useMutation<Bono, Error, Variables>({
    mutationFn: ({ datos, clave }) => {
      abortar.current = new AbortController()
      return canjear(sesion, datos, clave, abortar.current.signal)
    },
    retry: (fallos, error) => fallos < 1 && esReintentable(error),
    retryDelay: 1000,
    onSuccess: (bono) => {
      intento.current = null
      // El saldo nuevo es el que devuelve el servidor: el cliente nunca lo calcula.
      queryClient.setQueryData<Puntos>(clavePuntos(sesion.id), (previo) =>
        previo ? { ...previo, saldo_disponible: bono.saldo_disponible } : previo,
      )
      // El próximo vencimiento también cambió: se pide de nuevo al servidor.
      void queryClient.invalidateQueries({ queryKey: clavePuntos(sesion.id) })
    },
    onError: (error) => {
      if (esSesionInvalida(error)) return terminarSesion()
      const tipo = tipoDeFallo(error)
      if (tipo === 'saldo_insuficiente') void queryClient.invalidateQueries({ queryKey: clavePuntos(sesion.id) })
      if (tipo === 'conflicto') intento.current = null
    },
    onSettled: () => {
      enviando.current = false
    },
  })

  const { mutate, reset } = mutacion

  const enviar = useCallback(
    (datos: DatosCanje) => {
      if (enviando.current) return // doble clic o doble envío: un solo fetch
      const firma = firmaDe(datos)
      if (intento.current?.firma !== firma) intento.current = { clave: crypto.randomUUID(), firma }
      enviando.current = true
      mutate({ datos, clave: intento.current.clave })
    },
    [mutate],
  )

  const reintentar = useCallback(() => {
    if (mutacion.variables) enviar(mutacion.variables.datos)
  }, [enviar, mutacion.variables])

  const nuevoCanje = useCallback(() => {
    intento.current = null
    reset()
  }, [reset])

  return {
    enviar,
    reintentar,
    nuevoCanje,
    enviando: mutacion.isPending,
    reintentando: mutacion.isPending && mutacion.failureCount > 0,
    bono: mutacion.data ?? null,
    error: mutacion.error instanceof FalloApi ? mutacion.error : null,
  }
}

export type EstadoCanje = ReturnType<typeof useCanje>
