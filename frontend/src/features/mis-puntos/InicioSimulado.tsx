import { useEffect, useRef } from 'react'
import { useSesion, type Sesion } from './sesion'

/**
 * Simulación del emisor de sesiones, que está fuera de la prueba (S-03). Los tokens son los de
 * ejemplo de la sección 4.1; en pantalla solo aparece el id del socio de prueba.
 */
const SESIONES_DE_PRUEBA: readonly Sesion[] = [
  { id: 's-2001', token: 'ses_8Hk2Lm4Qp7Rt9Vx1Nb6c' },
  { id: 's-2002', token: 'ses_3Df6Gh8Jk1Lz5Xc7Wq2e' },
  { id: 's-2003', token: 'ses_9Mn2Bv4Cx6Za8Sd0Pf5r' },
]

export function InicioSimulado({ enfocarTitulo }: { enfocarTitulo: boolean }) {
  const { iniciarSesion } = useSesion()
  const titulo = useRef<HTMLHeadingElement>(null)

  useEffect(() => {
    if (enfocarTitulo) titulo.current?.focus()
  }, [enfocarTitulo])

  return (
    <section aria-labelledby="titulo-inicio" className="tarjeta">
      <h1 id="titulo-inicio" ref={titulo} tabIndex={-1}>
        Simular sesión de tableta
      </h1>
      <p>Elige un socio de prueba para abrir “Mis puntos”. Al terminar, no queda nada del socio en este dispositivo.</p>
      <ul className="lista-socios">
        {SESIONES_DE_PRUEBA.map((s) => (
          <li key={s.id}>
            <button type="button" className="boton" onClick={() => iniciarSesion(s)}>
              Socio de prueba {s.id}
            </button>
          </li>
        ))}
      </ul>
    </section>
  )
}
