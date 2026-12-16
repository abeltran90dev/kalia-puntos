import { MisPuntos } from './MisPuntos'
import { usePuntos } from './usePuntos'

/** Pantalla con sesión abierta. Al desmontarse (fin de sesión) se pierde todo su estado. */
export function PantallaMisPuntos() {
  const puntos = usePuntos()

  return (
    <>
      <MisPuntos consulta={puntos} />
      {/* Región viva única para la carga y la confirmación (UI-AC-01, UI-AC-04). */}
      <div role="status" aria-live="polite" className="region-viva">
        {puntos.isPending && <p className="cargando">Cargando tus puntos…</p>}
      </div>
    </>
  )
}
