// Medición con historial realista (RIESGOS R-02, NFR-01, NFR-02).
//
// 1. Compila la API en Release y la levanta en 127.0.0.1:5081 sobre una BD TEMPORAL
//    (Datos__RutaBd en la carpeta temporal del sistema). La semilla del enunciado no se toca.
// 2. Inserta en esa BD temporal 50 socios sintéticos (s-9001…s-9050) con 150 movimientos cada uno
//    (100 acumulaciones repartidas en 500 días, ~30 % vencidas, y 50 canjes) y saldo grande.
// 3. GET de s-9001: 50 conexiones, 20 s.
// 4. POST /redenciones: 50 conexiones, 20 s, Idempotency-Key distinta por solicitud y socio
//    sintético al azar en cada solicitud (canjes de 1.000 puntos).
//    Además, el mismo POST limitado a 20 solicitudes/s (pico de 1.200 canjes/min de la sección 6).
// 5. Guarda las salidas en docs/perf/ y borra la BD temporal.
//
// Uso: npm run perf:historial
import autocannon from 'autocannon'
import { spawn, spawnSync } from 'node:child_process'
import { createHash, randomUUID } from 'node:crypto'
import { rmSync, writeFileSync } from 'node:fs'
import { tmpdir, cpus, totalmem } from 'node:os'
import { join, resolve } from 'node:path'
import { DatabaseSync } from 'node:sqlite'

const RAIZ = resolve(import.meta.dirname, '..')
const PROYECTO = join(RAIZ, 'backend', 'src', 'KaliaPuntos.Api')
const BIN = join(PROYECTO, 'bin', 'Release', 'net10.0')
const PUERTO = 5081
const BASE = `http://127.0.0.1:${PUERTO}`
const RUTA_BD = join(tmpdir(), `kalia-perf-${Date.now()}.db`)
const SOCIOS = 50
const ACUMULACIONES = 100
const CANJES = 50
const CONEXIONES = 50
const DURACION_S = 20

const sha256 = (texto) => createHash('sha256').update(texto, 'utf8').digest('hex')
const token = (id) => `perf_${id}_token`
// Mismo formato que FormatoFecha.cs: ISO UTC con 7 decimales.
const fecha = (haceDias) => new Date(Date.now() - haceDias * 86_400_000).toISOString().replace('Z', '0000Z')

function compilar() {
  console.log('Compilando la API en Release…')
  const r = spawnSync('dotnet', ['build', PROYECTO, '-c', 'Release', '--nologo', '-v', 'q'], { stdio: 'inherit', shell: true })
  if (r.status !== 0) throw new Error('Falló la compilación')
}

function levantarApi() {
  // cwd = carpeta de salida para que la API lea su appsettings.json (niveles de log de D-18).
  return spawn('dotnet', ['KaliaPuntos.Api.dll'], {
    cwd: BIN,
    env: { ...process.env, Datos__RutaBd: RUTA_BD, ASPNETCORE_URLS: BASE, ASPNETCORE_ENVIRONMENT: 'Production' },
    stdio: 'ignore',
  })
}

async function esperarApi() {
  for (let i = 0; i < 60; i++) {
    try {
      const r = await fetch(`${BASE}/api/v1/socios/s-2001/puntos`, {
        headers: { Authorization: 'Bearer ses_8Hk2Lm4Qp7Rt9Vx1Nb6c' },
      })
      if (r.ok) return
    } catch {
      /* todavía arrancando */
    }
    await new Promise((r) => setTimeout(r, 500))
  }
  throw new Error('La API no arrancó')
}

function sembrarSintéticos() {
  const bd = new DatabaseSync(RUTA_BD)
  bd.exec('PRAGMA busy_timeout=5000;')
  const socio = bd.prepare(
    'INSERT INTO socios (id, nombre, cedula, celular, nivel, token_hash) VALUES (?, ?, ?, ?, ?, ?)',
  )
  const mov = bd.prepare(
    'INSERT INTO movimientos (socio_id, tipo, puntos, fecha, origen, tienda) VALUES (?, ?, ?, ?, ?, ?)',
  )
  bd.exec('BEGIN IMMEDIATE')
  for (let n = 1; n <= SOCIOS; n++) {
    const id = `s-${9000 + n}`
    socio.run(id, `Socio Sintetico ${n}`, '0', '0', 'Oro', sha256(token(id)))
    for (let i = 0; i < ACUMULACIONES; i++) mov.run(id, 'acumulacion', 200_000, fecha(500 - i * 5), 'compra', 'T-012')
    for (let i = 0; i < CANJES; i++) mov.run(id, 'canje', 1000, fecha(400 - i * 8 + 1), 'sistema-anterior', 'web')
  }
  bd.exec('COMMIT')
  const total = bd.prepare("SELECT COUNT(*) AS n FROM movimientos WHERE socio_id = 's-9001'").get().n
  bd.close()
  return total
}

function medir(opciones) {
  return new Promise((resolver, rechazar) => {
    const instancia = autocannon(
      { connections: CONEXIONES, duration: DURACION_S, ...opciones },
      (error, resultado) => (error ? rechazar(error) : resolver(resultado)),
    )
    autocannon.track(instancia, { renderProgressBar: false, renderResultsTable: false })
  })
}

function informe({ titulo, comando, resultado, meta, extra }) {
  const l = resultado.latency
  const tabla = autocannon.printResult(resultado, { renderLatencyTable: true, outputStream: null })
  const cumple = l.p97_5 <= meta ? 'CUMPLE' : 'NO CUMPLE'
  return [
    `# ${titulo}`,
    `# Fecha: ${new Date().toISOString()} · API en Release (dll), ASPNETCORE_ENVIRONMENT=Production · SQLite WAL en BD temporal`,
    `# Equipo: ${cpus()[0].model.trim()}, ${Math.round(totalmem() / 2 ** 30)} GB RAM, ${process.platform} · autocannon y API en la misma máquina`,
    `# Comando: ${comando}`,
    `# Datos: ${extra}`,
    `# Resultado: p50 = ${l.p50} ms · p97.5 = ${l.p97_5} ms · p99 = ${l.p99} ms · máx = ${l.max} ms → ${cumple} la meta p95 ≤ ${meta} ms (p95 ≤ p97.5)`,
    `# Respuestas: 2xx = ${resultado['2xx']} · no-2xx = ${resultado.non2xx} · errores = ${resultado.errors} · timeouts = ${resultado.timeouts}`,
    '',
    tabla,
  ].join('\n')
}

let api
try {
  compilar()
  api = levantarApi()
  await esperarApi()
  const movimientos = sembrarSintéticos()
  console.log(`BD temporal: ${RUTA_BD} · ${SOCIOS} socios sintéticos con ${movimientos} movimientos cada uno`)

  console.log('Midiendo GET (historial de 150 movimientos)…')
  const get = await medir({
    url: `${BASE}/api/v1/socios/s-9001/puntos`,
    headers: { Authorization: `Bearer ${token('s-9001')}` },
  })
  const textoGet = informe({
    titulo: 'NFR-01 / R-02 — GET /api/v1/socios/{id}/puntos con historial de 150 movimientos',
    comando: `npm run perf:historial (${CONEXIONES} conexiones, ${DURACION_S} s)`,
    resultado: get,
    meta: 200,
    extra: `socio sintético s-9001 con ${movimientos} movimientos (100 acumulaciones en 500 días, ~30 % vencidas; 50 canjes)`,
  })
  writeFileSync(join(RAIZ, 'docs', 'perf', 'get-puntos-historial-150.txt'), textoGet)
  console.log(textoGet)

  console.log('Midiendo POST (Idempotency-Key distinta por solicitud)…')
  const opcionesPost = {
    url: BASE,
    requests: [
      {
        method: 'POST',
        setupRequest: (req) => {
          const id = `s-${9001 + Math.floor(Math.random() * SOCIOS)}`
          return {
            ...req,
            path: `/api/v1/socios/${id}/redenciones`,
            headers: {
              Authorization: `Bearer ${token(id)}`,
              'Content-Type': 'application/json',
              'Idempotency-Key': randomUUID(),
            },
            body: JSON.stringify({ puntos: 1000, tienda: 'T-031' }),
          }
        },
      },
    ],
  }
  const post = await medir(opcionesPost)
  const textoPost = informe({
    titulo: 'NFR-02 — POST /api/v1/socios/{id}/redenciones con Idempotency-Key distinta por solicitud',
    comando: `npm run perf:historial (${CONEXIONES} conexiones, ${DURACION_S} s)`,
    resultado: post,
    meta: 300,
    extra: `canjes de 1.000 puntos repartidos al azar entre ${SOCIOS} socios sintéticos (150 movimientos iniciales y ~14,5 M de saldo cada uno); cada canje exitoso agrega un movimiento, así que el historial crece durante la prueba. Todas las escrituras se serializan con BEGIN IMMEDIATE`,
  })
  writeFileSync(join(RAIZ, 'docs', 'perf', 'post-redenciones.txt'), textoPost)
  console.log(textoPost)

  console.log('Midiendo POST al ritmo de pico del enunciado (1.200 canjes/min = 20/s)…')
  const pico = await medir({ ...opcionesPost, overallRate: 20 })
  const textoPico = informe({
    titulo: 'NFR-02 — POST /redenciones al ritmo de pico de campaña (1.200 canjes/min)',
    comando: `npm run perf:historial (${CONEXIONES} conexiones, ${DURACION_S} s, overallRate 20 req/s)`,
    resultado: pico,
    meta: 300,
    extra: `mismo escenario que post-redenciones.txt pero limitado a 20 solicitudes/s, el pico de la sección 6 del enunciado`,
  })
  writeFileSync(join(RAIZ, 'docs', 'perf', 'post-redenciones-pico.txt'), textoPico)
  console.log(textoPico)
} finally {
  api?.kill()
  await new Promise((r) => setTimeout(r, 1000))
  for (const sufijo of ['', '-wal', '-shm']) rmSync(RUTA_BD + sufijo, { force: true })
}
