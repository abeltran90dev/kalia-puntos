# Registro de decisiones — DS-FS-20261215-ukdv
Inicio: <7:57 PM> (trabajo de construcción desde las 22:28) · Fin de la Parte 1: <hora> · Fin: <hora>

> Uso de IA: la planeación se hizo con Claude (chat) y la implementación con Claude Code en VS Code. Revisé y tomé cada decisión de este registro.

## Supuestos
| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|
| S-01 | "Vence 12 meses después" = `fecha.AddMonths(12)` | El glosario habla de meses, no de 365 días | Cambia una línea en `CalculadoraSaldo`; las pruebas de borde lo detectan |
| S-02 | Los canjes históricos se reproducen FIFO sobre los lotes vigentes en la fecha de cada canje | Es la regla del glosario aplicada al pasado; explica la pregunta de la SIC | Si el sistema anterior guardaba el lote consumido, se usaría ese dato |
| S-03 | El emisor de sesión entrega `{id, token}` al abrir la pantalla | Emitir tokens está fuera de la prueba y no se pueden agregar endpoints | Con solo el token haría falta un endpoint `/sesion` |
| S-04 | 404 solo cuando el token es del mismo id pero el socio no existe; si no, 403 | Así no se puede enumerar qué ids existen | Cambia el orden de las validaciones en el filtro de autenticación |
| S-05 | El cliente puede reintentar un POST si reutiliza la misma Idempotency-Key | La red de las tiendas tiene cortes de hasta 15 s | — |

## Decisiones
<!-- Completa y revisa cada una: debes poder defenderlas sin ayuda. -->

### D-01 Backend en .NET 10 Minimal APIs
- **Tema:** stack
- **Contexto:** se necesitan 2 endpoints con un p95 bajo y una persona del equipo debe poder extenderlos.
- **Alternativas consideradas:** Node/Fastify (un solo lenguaje con el front, pero mi nivel es menor y en la sustentación pesa poder defenderlo); ASP.NET con controladores (más ceremonia para 2 endpoints).
- **Decisión:** .NET 10 LTS con Minimal APIs.
- **Por qué:** es LTS, rinde bien, es el lenguaje que domino y TimeProvider y los tipos fuertes facilitan probar el dominio.
- **Consecuencias y trade-offs:** el front y el back quedan en dos lenguajes, así que el esquema de validación se duplica (se mitiga con pruebas espejo).
- **Dónde se ve:** `backend/`

### D-02 SQLite + Dapper con transacción BEGIN IMMEDIATE
- **Tema:** datos | rendimiento
- **Contexto:** la persistencia es libre, el saldo nunca puede quedar negativo con canjes concurrentes y la ejecución debe ser de un solo comando, sin infraestructura.
- **Alternativas consideradas:** PostgreSQL en Docker con `SELECT ... FOR UPDATE` (lo correcto para producción y varias instancias, pero agrega Docker en Windows y tiempo); EF Core (más abstracción y menos control explícito del bloqueo); lock en memoria (no sirve con varias instancias).
- **Decisión:** SQLite en modo WAL, `BEGIN IMMEDIATE` y Dapper.
- **Por qué:** serializa las escrituras y garantiza el invariante con cero infraestructura. El SQL explícito se puede defender línea a línea.
- **Consecuencias y trade-offs:** un solo escritor a la vez, lo que alcanza para 1.200 canjes/min (20/s) en una instancia. Para varias instancias habría que migrar a Postgres (ver RIESGOS.md).
- **Dónde se ve:** `Datos/`, `Endpoints/Redenciones.cs`

### D-03 Saldo calculado en el servidor desde los movimientos (FIFO por lotes)
- **Tema:** diseño
- **Contexto:** hubo 640 quejas por vencimientos, la SIC pide explicar el cálculo y la v1.4.2 calculaba el saldo en el cliente.
- **Alternativas consideradas:** un saldo materializado en la tabla de socios (rápido, pero se puede desincronizar y no explica el cálculo); calcularlo en el cliente (la causa del incidente).
- **Decisión:** función pura `CalculadoraSaldo` en el servidor, que se recalcula en cada consulta.
- **Por qué:** es auditable y determinista, y con un índice `(socio_id, fecha)` y menos de 200 movimientos por socio cuesta milisegundos.
- **Consecuencias y trade-offs:** el costo crece con el historial. Si hiciera falta, se agrega una instantánea por lote.
- **Dónde se ve:** `Dominio/CalculadoraSaldo.cs`

### D-04 Encabezado Idempotency-Key obligatorio en el POST
- **Tema:** seguridad | diseño
- **Contexto:** doble descuento del 27-nov (líneas 81–85 del log); la red tiene latencias de 6 s y cortes de 15 s.
- **Alternativas consideradas:** deshabilitar el botón solo en el cliente (no cubre reintentos de red); deduplicar por ventana de tiempo y monto (bloquearía canjes legítimos iguales).
- **Decisión:** encabezado obligatorio, UNIQUE `(socio_id, key)` y la respuesta guardada; 409 si cambia el cuerpo.
- **Por qué:** garantiza el "un canje, un bono" del glosario aunque la red reintente.
- **Consecuencias y trade-offs:** el contrato cambia (encabezado y 409). Las claves no expiran en esta versión.
- **Dónde se ve:** `Endpoints/Redenciones.cs`, `frontend/.../useCanje.ts`

### D-05 Bono como columnas del movimiento de canje, sin entidad nueva
### D-06 Token guardado como hash SHA-256 y 404/403 sin enumeración de ids
### D-07 Logs con hash corto del id y sin datos sensibles (prueba que lo verifica)
### D-08 Frontend: estado solo en memoria, timeout de inactividad de 2 min y limpieza de la caché de Query
### D-09 Timeout del cliente de 12 s con reintento usando la misma clave
### D-10 Validación duplicada: zod en el cliente y validador en el servidor con pruebas espejo
### D-11 Pruebas: xUnit + WebApplicationFactory, Vitest + RTL + axe, autocannon
### D-12 No hacer: Docker, Postgres, e2e con Playwright, ADRs separados, hook spec-gate

## Lo que dejé fuera y por qué

## Si tuviera más tiempo
