import { useEffect, useRef } from 'react'
import type { Bono } from './api'
import { formatoPesos, formatoPuntos } from './formato'

/**
 * Confirmación del canje (UI-AC-04). Sin botón de copiar a propósito: el portapapeles de una
 * tableta compartida lo leería el siguiente socio.
 */
export function ConfirmacionBono({ bono, onNuevoCanje }: { bono: Bono; onNuevoCanje: () => void }) {
  const titulo = useRef<HTMLHeadingElement>(null)

  useEffect(() => {
    titulo.current?.focus()
  }, [])

  return (
    <section aria-labelledby="titulo-confirmacion" className="tarjeta confirmacion">
      <h2 id="titulo-confirmacion" ref={titulo} tabIndex={-1}>
        Tu bono está listo
      </h2>
      <p>Código del bono</p>
      <p className="codigo-bono">{bono.codigo_bono}</p>
      <p>
        Valor: <span className="valor-bono">{formatoPesos(bono.valor_bono)}</span>
      </p>
      <p>Canjeaste {formatoPuntos(bono.puntos_canjeados)} puntos. Muéstralo en caja o úsalo en la web; sirve una sola vez.</p>
      <button type="button" className="boton boton-secundario" onClick={onNuevoCanje}>
        Hacer otro canje
      </button>
    </section>
  )
}
