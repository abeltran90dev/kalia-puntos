import { useState } from 'react'
import { ConfirmacionBono } from './ConfirmacionBono'
import { FormularioCanje } from './FormularioCanje'
import { MisPuntos } from './MisPuntos'
import { useCanje } from './useCanje'
import { INACTIVIDAD_MS, useInactividad } from './useInactividad'
import { useSesionActiva } from './sesion'
import { usePuntos } from './usePuntos'

/** Pantalla con sesión abierta. Al desmontarse (fin de sesión) se pierde todo su estado. */
export function PantallaMisPuntos() {
  const { terminarSesion } = useSesionActiva()
  useInactividad(INACTIVIDAD_MS, terminarSesion)
  const puntos = usePuntos()
  const canje = useCanje()
  const [enfocarFormulario, setEnfocarFormulario] = useState(false)

  const hacerOtroCanje = () => {
    canje.nuevoCanje()
    setEnfocarFormulario(true)
  }

  return (
    <>
      <MisPuntos consulta={puntos} />
      {/* Región viva única para la carga y la confirmación (UI-AC-01, UI-AC-04). */}
      <div role="status" aria-live="polite" className="region-viva">
        {puntos.isPending && <p className="cargando">Cargando tus puntos…</p>}
        {canje.bono && <ConfirmacionBono bono={canje.bono} onNuevoCanje={hacerOtroCanje} />}
      </div>
      {puntos.data && !canje.bono && (
        <FormularioCanje saldo={puntos.data.saldo_disponible} canje={canje} enfocarAlMontar={enfocarFormulario} />
      )}
    </>
  )
}
