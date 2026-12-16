import { useEffect, useId, useRef, useState, type FormEvent } from 'react'
import { crearEsquemaCanje, puntosDesdeTexto, TIENDAS } from './esquema'
import type { EstadoCanje } from './useCanje'

type Campo = 'puntos' | 'tienda'
type Errores = Partial<Record<Campo, string>>

const REINTENTABLES = ['timeout', 'red', 'servidor']

type Props = { saldo: number; canje: EstadoCanje; enfocarAlMontar: boolean }

export function FormularioCanje({ saldo, canje, enfocarAlMontar }: Props) {
  const id = useId()
  const [puntosTexto, setPuntosTexto] = useState('')
  const [tienda, setTienda] = useState('')
  const [erroresCliente, setErroresCliente] = useState<Errores>({})
  /** Campos editados después del último envío: su error del servidor ya no aplica. */
  const [editados, setEditados] = useState<ReadonlySet<Campo>>(new Set())
  const refs = { puntos: useRef<HTMLInputElement>(null), tienda: useRef<HTMLSelectElement>(null) }

  useEffect(() => {
    if (enfocarAlMontar) refs.puntos.current?.focus()
    // eslint-disable-next-line react-hooks/exhaustive-deps -- solo al montar
  }, [])

  // Los 400 del servidor se muestran junto a su campo, igual que los del cliente.
  const errorServidor = canje.error?.error
  const errores: Errores = { ...erroresCliente }
  if (errorServidor?.tipo === 'validacion') {
    for (const e of errorServidor.errores)
      if ((e.campo === 'puntos' || e.campo === 'tienda') && !editados.has(e.campo)) errores[e.campo] ??= e.mensaje
  }

  const enfocarPrimerError = (e: Errores) => {
    if (e.puntos) refs.puntos.current?.focus()
    else if (e.tienda) refs.tienda.current?.focus()
  }

  const alEnviar = (evento: FormEvent) => {
    evento.preventDefault()
    if (canje.enviando) return

    const resultado = crearEsquemaCanje(saldo).safeParse({ puntos: puntosDesdeTexto(puntosTexto), tienda })
    if (!resultado.success) {
      const nuevos: Errores = {}
      for (const issue of resultado.error.issues) {
        const campo = issue.path[0] as Campo
        nuevos[campo] ??= issue.message
      }
      setErroresCliente(nuevos)
      enfocarPrimerError(nuevos)
      return
    }
    setErroresCliente({})
    setEditados(new Set())
    canje.enviar(resultado.data)
  }

  const limpiarError = (campo: Campo) => {
    setErroresCliente((previos) => {
      const copia = { ...previos }
      delete copia[campo]
      return copia
    })
    setEditados((previos) => new Set(previos).add(campo))
  }

  const ids = {
    puntos: `${id}-puntos`,
    ayudaPuntos: `${id}-ayuda-puntos`,
    errorPuntos: `${id}-error-puntos`,
    tienda: `${id}-tienda`,
    errorTienda: `${id}-error-tienda`,
  }

  const aviso = errorServidor && errorServidor.tipo !== 'validacion' ? errorServidor : null

  return (
    <section aria-labelledby={`${id}-titulo`} className="tarjeta">
      <h2 id={`${id}-titulo`}>Canjear puntos por un bono</h2>

      {aviso && (
        <div role="alert" className="aviso aviso-error">
          <p>{aviso.mensaje}</p>
          {REINTENTABLES.includes(aviso.tipo) && (
            <button type="button" className="boton boton-secundario" onClick={canje.reintentar} disabled={canje.enviando}>
              Reintentar
            </button>
          )}
        </div>
      )}

      <form noValidate onSubmit={alEnviar}>
        <div className="campo">
          <label htmlFor={ids.puntos}>Puntos a canjear</label>
          <p id={ids.ayudaPuntos} className="ayuda">
            Mínimo 1.000, en múltiplos de 500.
          </p>
          <input
            ref={refs.puntos}
            id={ids.puntos}
            name="puntos"
            type="text"
            inputMode="numeric"
            autoComplete="off"
            value={puntosTexto}
            onChange={(e) => {
              setPuntosTexto(e.target.value)
              limpiarError('puntos')
            }}
            aria-invalid={Boolean(errores.puntos)}
            aria-describedby={errores.puntos ? `${ids.ayudaPuntos} ${ids.errorPuntos}` : ids.ayudaPuntos}
          />
          {errores.puntos && (
            <p id={ids.errorPuntos} className="error-campo">
              {errores.puntos}
            </p>
          )}
        </div>

        <div className="campo">
          <label htmlFor={ids.tienda}>Tienda donde usarás el bono</label>
          <select
            ref={refs.tienda}
            id={ids.tienda}
            name="tienda"
            value={tienda}
            onChange={(e) => {
              setTienda(e.target.value)
              limpiarError('tienda')
            }}
            aria-invalid={Boolean(errores.tienda)}
            aria-describedby={errores.tienda ? ids.errorTienda : undefined}
          >
            <option value="">Elige una opción</option>
            {TIENDAS.map((t) => (
              <option key={t} value={t}>
                {t === 'web' ? 'Compra web' : `Tienda ${t}`}
              </option>
            ))}
          </select>
          {errores.tienda && (
            <p id={ids.errorTienda} className="error-campo">
              {errores.tienda}
            </p>
          )}
        </div>

        <button type="submit" className="boton boton-bloque" disabled={canje.enviando} aria-busy={canje.enviando}>
          {canje.enviando ? 'Canjeando…' : 'Canjear'}
        </button>
        {canje.reintentando && (
          <p className="ayuda">La conexión está lenta. Seguimos intentando con el mismo canje; no lo envíes de nuevo.</p>
        )}
      </form>
    </section>
  )
}
