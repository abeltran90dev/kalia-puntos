import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { useState } from 'react'
import { InicioSimulado } from './InicioSimulado'
import { PantallaMisPuntos } from './PantallaMisPuntos'
import { SesionProvider, useSesion } from './sesion'
import './mis-puntos.css'

function Raiz() {
  const { sesion, sesionesCerradas, terminarSesion } = useSesion()

  return (
    <div className="app">
      <header className="barra">
        <span className="marca">Kalia Puntos</span>
        {sesion && (
          <button type="button" className="boton boton-secundario" onClick={terminarSesion}>
            Terminar
          </button>
        )}
      </header>
      <main className="contenido">
        {sesion ? <PantallaMisPuntos /> : <InicioSimulado enfocarTitulo={sesionesCerradas > 0} />}
      </main>
    </div>
  )
}

export function AppMisPuntos() {
  // Un QueryClient por montaje de la app: nada compartido entre pestañas ni persistido.
  const [queryClient] = useState(() => new QueryClient())
  return (
    <QueryClientProvider client={queryClient}>
      <SesionProvider>
        <Raiz />
      </SesionProvider>
    </QueryClientProvider>
  )
}
