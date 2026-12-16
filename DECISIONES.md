# Registro de decisiones — DS-FS-20261215-ukdv
Inicio: 19:57 (trabajo de construcción desde las 22:28) · Fin de la Parte 1: <hora> · Fin: <hora>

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
- **Tema:** datos
- **Contexto:** el enunciado limita la prueba a 2 entidades (socio y movimiento) y pide que cada canje descuente una sola vez y emita un solo bono.
- **Alternativas consideradas:** una tabla `bonos` aparte con FK al canje (modelo más limpio si el bono tuviera su propio ciclo de vida, como redimido o anulado, pero suma una entidad no pedida y una segunda escritura que debe ser atómica); guardar el bono en un servicio externo (fuera de alcance).
- **Decisión:** el movimiento de tipo canje guarda `codigo_bono` (UNIQUE), `valor_bono`, `idempotency_key` y `request_hash`.
- **Por qué:** "un canje = un bono" queda garantizado por construcción, en una sola fila y una sola escritura, y la restricción UNIQUE impide códigos repetidos.
- **Consecuencias y trade-offs:** si mañana el bono tiene estados (usado en caja, anulado), habrá que extraerlo a su propia tabla con una migración. Hay columnas nulas en las acumulaciones.
- **Dónde se ve:** `Datos/` (esquema), `Endpoints/Redenciones.cs`

### D-06 Token guardado como hash SHA-256 y 404/403 sin enumeración de ids
- **Tema:** seguridad
- **Contexto:** el token identifica al socio y las tabletas son compartidas. El contrato define 401, 403 y 404, pero responder 404 a cualquiera permitiría averiguar qué ids existen.
- **Alternativas consideradas:** guardar el token en claro (simple, pero una fuga de la BD expone sesiones); JWT firmado (exige un emisor, que está fuera de la prueba); responder 404 antes que 403 (permite enumerar socios).
- **Decisión:** en la BD solo se guarda el SHA-256 del token y la búsqueda se hace por hash. Orden de validación: sin token o token desconocido → 401; token de otro id → 403; 404 solo cuando el id del token no existe.
- **Por qué:** con un token de alta entropía, SHA-256 sin sal basta (no es una contraseña). El orden 401 → 403 → 404 no revela si existen otros socios.
- **Consecuencias y trade-offs:** en la práctica el 404 casi nunca ocurre (un token válido apunta a un socio que existe). Los tokens no expiran porque emitirlos no hace parte de la prueba.
- **Dónde se ve:** filtro o middleware de autenticación en `KaliaPuntos.Api`

### D-07 Logs con hash corto del id y sin datos sensibles (prueba que lo verifica)
- **Tema:** seguridad | operación
- **Contexto:** la sección 6 prohíbe tokens, códigos de bono y datos personales en los registros (Ley 1581). Al mismo tiempo, para analizar un incidente hay que poder correlacionar eventos de un mismo socio, como hace `soc=#4e1a` en los logs del 27-nov.
- **Alternativas consideradas:** loguear el id en claro (correlación fácil, pero es un identificador personal); no loguear nada del socio (no se puede reconstruir un incidente); revisar manualmente (no escala y se olvida).
- **Decisión:** se loguea `soc=#xxxx` (4 caracteres hex del SHA-256 del id), más códigos de resultado y tiempos. Nunca token, bono, nombre, cédula ni celular. API-AC-08 captura los logs con un `ILoggerProvider` de prueba y falla si aparece alguno.
- **Por qué:** es el mismo formato que ya usa el agregador y la prueba convierte la regla en algo verificable, no en una buena intención.
- **Consecuencias y trade-offs:** 4 hex son 65.536 valores, así que hay colisiones entre 310.000 socios. Sirve para correlacionar dentro de una ventana de tiempo, no como identificador. Con más tiempo usaría un HMAC con clave para que el hash no se pueda revertir con un diccionario de ids.
- **Dónde se ve:** endpoints, prueba `API_AC_08_*`

### D-08 Frontend: estado solo en memoria, timeout de inactividad de 2 min y limpieza de la caché de Query
- **Tema:** seguridad | diseño
- **Contexto:** las tabletas son compartidas. Al terminar, o tras 2 minutos sin uso, no debe quedar nada del socio en el dispositivo (sesión, saldo ni bono).
- **Alternativas consideradas:** sessionStorage (sobrevive a recargas, pero queda en el dispositivo y otro socio podría verlo en la misma pestaña); una cookie httpOnly con expiración (requiere un emisor de sesión y cambia el contrato Bearer); confiar en que el socio cierre la pestaña (es justo lo que no pasa en tienda).
- **Decisión:** el token, el saldo y el bono viven solo en el estado de React y en la caché de TanStack Query. "Terminar" y el temporizador de inactividad (eventos pointer y teclado, 120 s) llaman a una única función `terminarSesion()`, que hace `queryClient.clear()`, borra el estado y vuelve al inicio. El GET se pide con `gcTime: 0` y las respuestas traen `Cache-Control: no-store` para que el navegador tampoco guarde nada.
- **Por qué:** lo que nunca se escribe en almacenamiento persistente no hay que borrarlo. Una sola función de limpieza evita que algún camino olvide un dato.
- **Consecuencias y trade-offs:** si la página se recarga, el socio debe volver a abrir la sesión. Es aceptable, y hasta deseable, en una tableta compartida.
- **Dónde se ve:** `frontend/src/features/mis-puntos/` (`useSesion`, `useInactividad`)

### D-09 Timeout del cliente de 12 s con reintento usando la misma clave
### D-10 Validación duplicada: zod en el cliente y validador en el servidor con pruebas espejo
### D-11 Pruebas: xUnit + WebApplicationFactory, Vitest + RTL + axe, autocannon
### D-12 No hacer: Docker, Postgres, e2e con Playwright, ADRs separados, hook spec-gate

## Lo que dejé fuera y por qué

## Si tuviera más tiempo
