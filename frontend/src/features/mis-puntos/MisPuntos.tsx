import type { UseQueryResult } from '@tanstack/react-query'
import { esSesionInvalida, tipoDeFallo, type Puntos } from './api'
import { formatoFecha, formatoPuntos } from './formato'

export function MisPuntos({ consulta }: { consulta: UseQueryResult<Puntos, Error> }) {
  const { data, error, isPending, refetch, isFetching } = consulta
  const mostrarError = error && !data && !esSesionInvalida(error)

  return (
    <section aria-labelledby="titulo-mis-puntos" aria-busy={isPending} className="tarjeta">
      <h1 id="titulo-mis-puntos">Mis puntos</h1>

      {data && (
        <>
          <p className="socio-nombre">{data.socio.nombre}</p>
          <p className="socio-nivel">Nivel {data.socio.nivel}</p>
          <dl className="resumen">
            <div>
              <dt>Saldo disponible</dt>
              <dd className="saldo">{formatoPuntos(data.saldo_disponible)} puntos</dd>
            </div>
            <div>
              <dt>Próximo vencimiento</dt>
              <dd>
                {data.proximo_vencimiento
                  ? `${formatoPuntos(data.proximo_vencimiento.puntos)} puntos vencen el ${formatoFecha(data.proximo_vencimiento.fecha)}`
                  : 'No tienes puntos por vencer'}
              </dd>
            </div>
          </dl>
        </>
      )}

      {mostrarError && (
        <div role="alert" className="aviso aviso-error">
          <p>
            No pudimos cargar tus puntos.{' '}
            {tipoDeFallo(error) === 'timeout' || tipoDeFallo(error) === 'red'
              ? 'Revisa la conexión e intenta de nuevo.'
              : 'Intenta de nuevo en unos segundos.'}
          </p>
          <button type="button" className="boton boton-secundario" onClick={() => void refetch()} disabled={isFetching}>
            Reintentar
          </button>
        </div>
      )}
    </section>
  )
}
