# Registro de decisiones — DS-FS-20261215-ukdv
Inicio: 19:57 (trabajo de construcción desde las 22:28) · Fin de la Parte 1: 23:24 (push 087e472) · Fin: 00:12 (16-dic-2026)

> Uso de IA: la planeación se hizo con Claude (chat) y la implementación con Claude Code en VS Code. Revisé y tomé cada decisión de este registro.

## Supuestos
| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|
| S-01 | "Vence 12 meses después" = `fecha.AddMonths(12)` | El glosario habla de meses, no de 365 días | Cambia una línea en `CalculadoraSaldo`; las pruebas de borde lo detectan |
| S-02 | Los canjes históricos se reproducen FIFO sobre los lotes vigentes en la fecha de cada canje | Es la regla del glosario aplicada al pasado; explica la pregunta de la SIC | Si el sistema anterior guardaba el lote consumido, se usaría ese dato |
| S-03 | El emisor de sesión entrega `{id, token}` al abrir la pantalla | Emitir tokens está fuera de la prueba y no se pueden agregar endpoints | Con solo el token haría falta un endpoint `/sesion` |
| S-04 | Cualquier token que no corresponda al id pedido responde 403, y el 404 no se emite: el token vive en la fila del socio, así que "token válido de un socio inexistente" no puede ocurrir | Así no se puede averiguar qué ids existen | Con un emisor de sesión externo (token válido de un socio borrado) se emitiría 404 después de validar el token |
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
- **Consecuencias y trade-offs:** un solo escritor a la vez. Al pico del enunciado (20 canjes/s) el POST mide p97.5 de 94 ms. Bajo saturación, la espera de SQLite atendía a los escritores en desorden, lo que se corrigió con una cola ordenada (D-24). Para varias instancias habría que migrar a Postgres (R-01).
- **Dónde se ve:** `Datos/`, `Datos/ColaEscritura.cs`, `Endpoints/RedencionesEndpoints.cs`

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
- **Decisión:** encabezado obligatorio y UNIQUE `(socio_id, key)`; el reintento con la misma clave devuelve la respuesta original, que se reconstruye desde la fila del canje (D-15); 409 si cambia el cuerpo.
- **Por qué:** garantiza el "un canje, un bono" del glosario aunque la red reintente.
- **Consecuencias y trade-offs:** el contrato cambia (encabezado y 409). Las claves no expiran en esta versión.
- **Dónde se ve:** `Endpoints/RedencionesEndpoints.cs`, `frontend/.../useCanje.ts`

### D-05 Bono como columnas del movimiento de canje, sin entidad nueva
- **Tema:** datos
- **Contexto:** el enunciado limita la prueba a 2 entidades (socio y movimiento) y pide que cada canje descuente una sola vez y emita un solo bono.
- **Alternativas consideradas:** una tabla `bonos` aparte con FK al canje (modelo más limpio si el bono tuviera su propio ciclo de vida, como redimido o anulado, pero suma una entidad no pedida y una segunda escritura que debe ser atómica); guardar el bono en un servicio externo (fuera de alcance).
- **Decisión:** el movimiento de tipo canje guarda `codigo_bono` (UNIQUE), `valor_bono`, `idempotency_key` y `request_hash`.
- **Por qué:** "un canje = un bono" queda garantizado por construcción, en una sola fila y una sola escritura, y la restricción UNIQUE impide códigos repetidos.
- **Consecuencias y trade-offs:** si mañana el bono tiene estados (usado en caja, anulado), habrá que extraerlo a su propia tabla con una migración. Hay columnas nulas en las acumulaciones.
- **Dónde se ve:** `Datos/` (esquema), `Endpoints/RedencionesEndpoints.cs`

### D-06 Token guardado como hash SHA-256 y 404/403 sin enumeración de ids
- **Tema:** seguridad
- **Contexto:** el token identifica al socio y las tabletas son compartidas. El contrato define 401, 403 y 404, pero responder 404 a cualquiera permitiría averiguar qué ids existen.
- **Alternativas consideradas:** guardar el token en claro (simple, pero una fuga de la BD expone sesiones); JWT firmado (exige un emisor, que está fuera de la prueba); responder 404 antes que 403 (permite enumerar socios).
- **Decisión:** en la BD solo se guarda el SHA-256 del token y la búsqueda se hace por hash. Orden de validación: sin token o token desconocido → 401; token de otro id → 403. El 404 no se emite en este corte: el token vive en la fila del socio, así que un token válido siempre apunta a un socio que existe (S-04).
- **Por qué:** con un token de alta entropía, SHA-256 sin sal basta (no es una contraseña). El orden 401 → 403 → 404 no revela si existen otros socios.
- **Consecuencias y trade-offs:** en la práctica el 404 casi nunca ocurre (un token válido apunta a un socio que existe). Los tokens no expiran porque emitirlos no hace parte de la prueba.
- **Dónde se ve:** `Endpoints/FiltroAutenticacion.cs`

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

### D-09 Timeout del cliente de 12 s con un reintento automático usando la misma clave
- **Tema:** rendimiento | diseño
- **Contexto:** la red de tienda tiene latencias de hasta 6 s y cortes de hasta 15 s, y el gateway corta a los 10 s. En el incidente, el cliente se rindió a los 5 s cuando el canje ya estaba en curso (L82–L83).
- **Alternativas consideradas:** timeout de 5 s como en la 1.4.2 (es la causa del doble envío); sin timeout (la pantalla se queda colgada indefinidamente); varios reintentos automáticos con backoff (más espera y más carga en un pico de 1.200/min).
- **Decisión:** timeout de 12 s, mayor que los 10 s del gateway, de modo que el gateway responda antes. Ante un timeout o un fallo de red, **un** reintento automático tras 1 s con la misma `Idempotency-Key`, y después el botón "Reintentar" (misma clave). Un 5xx no se reintenta solo. Un 409 descarta la clave.
- **Por qué:** con la idempotencia del servidor (D-04), reintentar es seguro, y el usuario no tiene que volver a presionar Canjear.
- **Consecuencias y trade-offs:** la espera máxima sube a unos 25 s. Se muestra "Seguimos intentando con el mismo canje".
- **Dónde se ve:** `api.ts`, `useCanje.ts`, `UI_AC_03_envio_seguro.test.tsx`

### D-10 Validación duplicada con un archivo de casos espejo compartido
- **Tema:** pruebas | diseño
- **Contexto:** se pide validación coherente en el cliente y el servidor, que están en lenguajes distintos (D-01).
- **Alternativas consideradas:** generar el esquema del cliente desde OpenAPI (más herramientas y tiempo); validar solo en el servidor (mala experiencia en una red lenta); duplicar sin pruebas (las reglas divergen con el tiempo).
- **Decisión:** zod en `esquema.ts` y `ValidadorCanje` en C#. `contrato/casos-validacion.json` (20 casos con `http` y `mensaje`) se prueba en Vitest y en un `[Theory]` de xUnit contra el POST real. "Más que el saldo" responde 400 en el cliente y 422 en el servidor, y el campo `http` del archivo lo hace explícito.
- **Por qué:** si un lado cambia una regla o un texto, la suite falla.
- **Consecuencias y trade-offs:** las reglas siguen escritas dos veces. Los tipos JSON raros (`"1500"` como texto) solo se prueban en el servidor, porque el formulario siempre envía números.
- **Dónde se ve:** `contrato/casos-validacion.json`, `esquema.test.ts`, `ContratoValidacionTests`

### D-11 Estrategia de pruebas
- **Tema:** pruebas
- **Contexto:** pruebas automáticas con un solo comando, más una medición de rendimiento y una revisión de accesibilidad, en 120 minutos.
- **Alternativas consideradas:** e2e con Playwright (cubre el navegador real, pero cuesta instalación y tiempo); k6 o NBomber para rendimiento (k6 es un binario aparte en Windows; NBomber exige más código); pruebas solo unitarias (no prueban el contrato HTTP ni la concurrencia real).
- **Decisión:** xUnit con `WebApplicationFactory` y una BD por prueba (102 pruebas, incluida la concurrencia real). Vitest + RTL con fetch simulado y reloj falso (75 pruebas). vitest-axe en 5 estados de la pantalla. autocannon (`npx`, ya está Node) para el GET. Todo con `npm test`.
- **Por qué:** cubre cada criterio P1 con la herramienta más barata que lo prueba de verdad.
- **Consecuencias y trade-offs:** jsdom no calcula contraste ni layout, así que el contraste y los 360 px quedan como verificación manual (README, P2). Sin e2e en navegador. autocannon no da el p95 exacto, así que lo acoto con el p90 y el p97.5. Resultados (50 conexiones, 20 s):
  - GET con 5 movimientos: p97.5 de 7 ms.
  - GET con 150 movimientos: p97.5 de 22 ms.
  - POST al pico del enunciado (20/s): p97.5 de 94 ms.
  - POST saturado (~230/s, 11 veces el pico): p90 de 275 ms y p97.5 de 323 ms, así que el p95 ≤ 300 ms **no queda demostrado** en esa condición (D-25).
  - **Verificación manual en navegador:** la app levanta contra la API real y el canje funciona de punta a punta (saldo, bono y saldo actualizado).
  - **No probé de forma automática:** navegadores reales, 360 px ni contraste (jsdom no los calcula), ni carga con varias instancias.
- **Dónde se ve:** `package.json` (raíz), `backend/tests/`, `frontend/src/features/mis-puntos/pruebas/`, `docs/perf/`

### D-12 Lo que decidí no hacer
- **Tema:** proceso
- **Contexto:** la prueba dura 120 minutos y el enunciado dice explícitamente que no se esperan despliegue, autenticación real ni más endpoints.
- **Alternativas consideradas:** replicar completo mi flujo SDD anterior (5 subagentes, hook `spec-gate`, ADRs MADR separados); Docker Compose con Postgres.
- **Decisión:** SDD liviano: `CLAUDE.md` + una sola `SPEC.md` con criterios Gherkin + prompts por fase versionados en `docs/prompts/` + este registro en lugar de ADRs. Sin Docker, Postgres ni Playwright.
- **Por qué:** el enunciado evalúa la solución y DECISIONES.md. Los ADRs duplicarían este registro, y el hook y los subagentes consumen tiempo sin mejorar lo evaluado.
- **Consecuencias y trade-offs:** hay menos controles automáticos del proceso (nada impide escribir código sin spec), lo que se compensa con commits trazables a los criterios. Postgres queda como recomendación en RIESGOS.md (R-01).
- **Dónde se ve:** `CLAUDE.md`, `docs/SPEC.md`, `docs/prompts/`


### D-13 oxlint con jsx-a11y en lugar de ESLint
- **Tema:** pruebas | stack
- **Contexto:** la plantilla de Vite 2026 trae oxlint. Se necesita revisión estática de accesibilidad.
- **Alternativas consideradas:** ESLint con eslint-plugin-jsx-a11y (más maduro y con más reglas, pero exige migrar la configuración y cuesta tiempo); no tener linter de accesibilidad (solo axe, que únicamente revisa lo que se renderiza).
- **Decisión:** oxlint con el plugin `jsx-a11y` activado en `.oxlintrc.json`. Quité el paquete de ESLint que había quedado sin usar.
- **Por qué:** viene en la plantilla y es mucho más rápido. Junto con axe en las pruebas cubre accesibilidad estática y en ejecución.
- **Consecuencias y trade-offs:** algunas reglas de jsx-a11y aún no existen en oxlint.
- **Dónde se ve:** `frontend/.oxlintrc.json`, commit aa410da

### D-14 La autenticación va antes que la validación, y forma del 400
- **Tema:** seguridad | diseño
- **Contexto:** hay que definir qué responder cuando una solicitud tiene a la vez token inválido y cuerpo inválido, y cómo devolver varios errores.
- **Alternativas consideradas:** validar primero (le da a un anónimo información sobre las reglas del contrato); devolver solo el primer error (el formulario tendría que reintentar campo por campo).
- **Decisión:** 401 y 403 se responden antes que el 400. El 400 trae `codigo: "validacion"`, `mensaje` y `errores[]` con todos los campos a la vez. Un JSON mal formado se reporta con el campo `cuerpo`. Un cuerpo de más de 4 KB es inválido. El 401 lleva `WWW-Authenticate: Bearer` y el token admite como máximo 256 caracteres.
- **Por qué:** no se procesa nada de quien no está autenticado, y el cuerpo sigue el formato general `{codigo, mensaje}` que exige el contrato.
- **Consecuencias y trade-offs:** el 400 agrega `codigo` y `mensaje` a lo que pide el contrato. Es compatible.
- **Dónde se ve:** `Endpoints/`, pruebas `API_AC_02_*`, `API_AC_04_*`

### D-15 El reintento idempotente reconstruye la respuesta en lugar de guardarla
- **Tema:** datos | diseño
- **Contexto:** con la misma `Idempotency-Key`, el reintento debe devolver exactamente lo mismo que la primera vez.
- **Alternativas consideradas:** guardar el JSON de la respuesta en una columna (simple, pero duplica datos y agrega otra columna al movimiento); una tabla de claves de idempotencia con TTL (una entidad más, fuera de alcance).
- **Decisión:** el código, el valor y la fecha salen de la fila del canje. El saldo de ese momento se recalcula con los movimientos hasta ese canje. Un 422 no consume la clave.
- **Por qué:** todo se deriva de la fuente de verdad (los movimientos), en coherencia con D-03, y no hay columnas nuevas.
- **Consecuencias y trade-offs:** el reintento cuesta un recálculo. Las claves no expiran.
- **Dónde se ve:** `Endpoints/RedencionesEndpoints.cs`, pruebas `API_AC_06_*`

### D-16 Reglas de borde de la calculadora y formato de fechas
- **Tema:** datos
- **Contexto:** el glosario no define los casos límite, y la SIC pide explicar cómo se calcula el saldo.
- **Alternativas consideradas:** usar `ahora <= vence` como vigente (da un día más de gracia); dejar deuda cuando un canje histórico supera el saldo (saldo negativo, que el enunciado prohíbe); guardar las fechas como enteros epoch (se ordenan bien, pero no se pueden leer al auditar).
- **Decisión:**
  - Vigente si `ahora < vence`.
  - Si una acumulación y un canje tienen el mismo instante, primero va la acumulación y luego se desempata por id.
  - Un canje histórico mayor que el saldo de su fecha no deja deuda.
  - Las fechas futuras se ignoran.
  - Las fechas se guardan como texto ISO UTC de ancho fijo (7 decimales), para que el orden del texto coincida con el cronológico y el índice `(socio_id, fecha)` sirva.
- **Por qué:** son reglas deterministas, cada una con su prueba unitaria. Así la explicación ante la SIC es la suite de pruebas.
- **Consecuencias y trade-offs:** si negocio define otro borde, cambia una comparación y su prueba.
- **Dónde se ve:** `Dominio/CalculadoraSaldo.cs` y sus 12 pruebas

### D-17 Generación del código de bono
- **Tema:** seguridad
- **Contexto:** quien tenga el código puede usar el bono, así que no debe ser predecible.
- **Alternativas consideradas:** GUID recortado (sesgado y con caracteres ambiguos); un consecutivo (predecible).
- **Decisión:** `RandomNumberGenerator` sobre un alfabeto de 32 símbolos sin ambiguos, sin sesgo de módulo: 50 bits por código. UNIQUE en la BD y hasta 3 reintentos ante una colisión, dentro de la misma transacción.
- **Por qué:** es impredecible y fácil de dictar en caja.
- **Consecuencias y trade-offs:** con 50 bits, la probabilidad de colisión es despreciable a esta escala.
- **Dónde se ve:** generador de bonos y sus pruebas (10.000 códigos sin repetir)

### D-18 Niveles de log y datos semilla
- **Tema:** operación | seguridad
- **Contexto:** el log de entrada de ASP.NET incluye la ruta real con el id del socio.
- **Alternativas consideradas:** dejarlo en Information (filtra el id en claro); un middleware que reescriba las rutas (más código).
- **Decisión:** `Microsoft.AspNetCore` en Warning. Un log propio por solicitud con la plantilla de la ruta y `soc=#xxxx`. En la semilla, `origen="compra"` con `tienda` separada, `sistema-anterior` para los canjes históricos y `api-v1` para los nuevos. La BD se ubica con `Datos__RutaBd`.
- **Por qué:** cumple la sección 6 y se puede rastrear el origen de cada movimiento.
- **Consecuencias y trade-offs:** se pierden los logs informativos del framework.
- **Dónde se ve:** `appsettings.json`, `Datos/`

### D-19 Después de un 201 o un 422, el cliente vuelve a pedir el saldo
- **Tema:** diseño
- **Contexto:** el 201 trae `saldo_disponible` pero no el nuevo `proximo_vencimiento`. Además, otro dispositivo (web o tableta) pudo haber cambiado el saldo.
- **Alternativas consideradas:** calcular el próximo vencimiento en el cliente (repite el error de la 1.4.2); agregar `proximo_vencimiento` al 201 (cambia el contrato).
- **Decisión:** `setQueryData` aplica de inmediato el saldo del 201 y además se vuelve a pedir el GET. Ante un 422, también se vuelve a pedir el GET.
- **Por qué:** el servidor es la única fuente del saldo y del vencimiento.
- **Consecuencias y trade-offs:** un GET más por canje, que es barato (p97.5 de 7 ms).
- **Dónde se ve:** `useCanje.ts`, `UI_AC_04`, `UI_AC_05`

### D-20 Las respuestas de la API también se validan con zod
- **Tema:** diseño | seguridad
- **Contexto:** un cambio del servidor o un proxy intermedio podría devolver una forma inesperada, como el `undefined.vence_en` del incidente (L77).
- **Alternativas consideradas:** confiar en los tipos de TypeScript (no existen en ejecución); validar a mano (más código y menos claro).
- **Decisión:** toda respuesta se valida con zod. Una que no cumple el contrato se trata como error del servidor, con "Reintentar".
- **Por qué:** la pantalla nunca muestra un saldo armado a partir de datos incompletos.
- **Consecuencias y trade-offs:** un cambio legítimo del contrato exige actualizar el esquema.
- **Dónde se ve:** `api.ts`, `UI_AC_01` (respuesta que no cumple el contrato)

### D-21 Accesibilidad y foco
- **Tema:** diseño
- **Contexto:** WCAG 2.2 AA, tabletas táctiles y pantallas desde 360 px.
- **Alternativas consideradas:** una librería de componentes accesibles (más peso y otro estilo que aprender); dejar el foco en el lugar por defecto (el lector de pantalla no anuncia los cambios).
- **Decisión:** HTML semántico. Una región `role="status"` para la carga y la confirmación, `role="alert"` para los errores, `aria-invalid` + `aria-describedby` en los campos. El foco va al h2 de la confirmación, al primer campo inválido, al campo de puntos tras "Hacer otro canje" y al título del inicio tras cerrar la sesión. Botones de 44 px.
- **Por qué:** cada cambio de estado se anuncia y se puede manejar con teclado o lector de pantalla.
- **Consecuencias y trade-offs:** oxlint sugiere `<output>` en lugar de `role="status"`. Mantengo `role="status"` porque es más compatible con los lectores de pantalla.
- **Dónde se ve:** componentes de `mis-puntos/`, `UI_AC_07_accesibilidad.test.tsx`

### D-22 CSP en el build y fetch sin caché ni credenciales
- **Tema:** seguridad
- **Contexto:** sin scripts de terceros y sin datos del socio en el dispositivo.
- **Alternativas consideradas:** CSP como encabezado HTTP (lo correcto, pero no hay servidor de producción en el corte); no tener CSP.
- **Decisión:** CSP en un `<meta>` inyectado solo en el build (`csp.ts`, `apply: 'build'`), para no romper el HMR de desarrollo. El `fetch` va con `cache: 'no-store'` y `credentials: 'omit'`, y se aborta si la pantalla se desmonta.
- **Por qué:** bloquea scripts externos y evita respuestas guardadas en la caché del navegador.
- **Consecuencias y trade-offs:** `frame-ancestors` no tiene efecto en un `<meta>`. En producción debe ir también como encabezado (R-09).
- **Dónde se ve:** `frontend/csp.ts`, `api.ts`, `UI_AC_07` (prueba de la CSP)

### D-23 Sesión simulada con tokens en InicioSimulado y sin botón de copiar el bono
- **Tema:** seguridad | diseño
- **Contexto:** emitir sesiones está fuera de alcance (S-03), y el bono es al portador en una tableta compartida.
- **Alternativas consideradas:** un campo para pegar el token (incómodo y deja el token en el portapapeles); un botón "Copiar código" (cómodo, pero el código queda en el portapapeles de un dispositivo compartido).
- **Decisión:** `InicioSimulado.tsx` simula al emisor con 3 botones que solo muestran el id. La confirmación muestra el código en grande sin opción de copiar.
- **Por qué:** en pantalla no aparecen nombres ni tokens antes de abrir la sesión, y el bono no queda en el dispositivo.
- **Consecuencias y trade-offs:** el socio debe anotar el código o mostrarlo en caja.
- **Dónde se ve:** `InicioSimulado.tsx`, `ConfirmacionBono.tsx`

### D-24 Cola de escritura ordenada antes de BEGIN IMMEDIATE
- **Tema:** rendimiento
- **Contexto:** al medir el POST, la espera de SQLite (`busy_timeout`) despertaba a los escritores en desorden: algunos canjes esperaban varios segundos y el p97.5 llegaba a 935 ms aun al pico del enunciado (20/s). Con la red de tienda, eso provoca timeouts y reintentos.
- **Alternativas consideradas:** subir `busy_timeout` (no cambia el desorden); `synchronous=NORMAL` (más rápido, pero sacrifica durabilidad, ver D-25); migrar ya a Postgres (fuera del tiempo).
- **Decisión:** `Datos/ColaEscritura.cs`, una cola en memoria (FIFO) que hace pasar a los canjes de uno en uno, en orden de llegada, antes de `BEGIN IMMEDIATE`. La transacción sigue siendo la garantía de consistencia. La cola solo ordena la espera.
- **Por qué:** al pico pasó de 935 ms a 94 ms de p97.5, sin tocar la lógica de negocio, y API-AC-07 sigue en verde.
- **Consecuencias y trade-offs:** la cola vale dentro de un proceso, igual que SQLite. Con varias instancias desaparece junto con SQLite (R-01).
- **Dónde se ve:** `Datos/ColaEscritura.cs`, commit ae66144, `docs/perf/post-redenciones-pico.txt`

### D-25 Mantener synchronous=FULL aunque el POST saturado no demuestre los 300 ms
- **Tema:** rendimiento | datos
- **Contexto:** con 50 conexiones sin pausa (~230 canjes/s, 11 veces el pico del enunciado), el p95 del POST queda entre 275 ms (p90) y 323 ms (p97.5). Con `PRAGMA synchronous=NORMAL` baja a 191 ms de p97.5.
- **Alternativas consideradas:** adoptar `synchronous=NORMAL` (cumple la medición, pero ante un corte de luz se pueden perder canjes ya confirmados al socio con su código de bono); aceptar el resultado y planear la escala con Postgres.
- **Decisión:** mantener la durabilidad completa. Documento que la meta no queda demostrada en saturación y que sí se cumple al pico real.
- **Por qué:** un bono confirmado que desaparece es justo el tipo de inconsistencia que provocó el incidente y las quejas. La durabilidad pesa más que unos ms en una carga 11 veces mayor que el pico.
- **Consecuencias y trade-offs:** el NFR del POST con 50 concurrentes sin pausa queda abierto. El plan es Postgres con bloqueo por fila (R-01, R-15).
- **Dónde se ve:** `docs/perf/post-redenciones.txt`, README (sección de rendimiento)

## Lo que dejé fuera y por qué
- **Tiempo:** abrí el enunciado a las 19:57 y empecé a construir a las 22:28, así que el total superó los 120 minutos. Registro las horas reales en lugar de ajustarlas. Para ganar tiempo, recorté el proceso (D-12) y no el alcance funcional.
- **POST p95 ≤ 300 ms en saturación:** no queda demostrado con 50 conexiones sin pausa (p97.5 de 323 ms). Sí se cumple al pico del enunciado (94 ms). Elegí no sacrificar durabilidad (D-25).
- **PostgreSQL y varias instancias:** SQLite con `BEGIN IMMEDIATE` garantiza el invariante en una instancia y no necesita infraestructura (D-02). Para producción con varias réplicas, el camino es Postgres con `SELECT … FOR UPDATE` (R-01).
- **Pruebas e2e en navegador real (Playwright):** el costo de instalación y tiempo no cabía. Lo cubren las pruebas de componente con RTL más axe, y una verificación manual en el navegador (README, P2).
- **Prueba automática de contraste y de 360 px:** jsdom no calcula estilos ni layout. La paleta se diseñó para 4,5:1 y queda la verificación manual con axe DevTools o Lighthouse (R-10).
- **Expiración de tokens y de claves de idempotencia:** emitir sesiones está fuera de la prueba (S-03). Las claves se guardan sin TTL (R-03, R-04).
- **Ciclo de vida del bono (usado o anulado en caja):** no se pide. Por eso el bono vive en el movimiento de canje (D-05) y no en su propia entidad.
- **CSP como encabezado HTTP:** no hay servidor de producción en el corte, así que va en un `<meta>` del build (D-22, R-09).
- **Configuración por cadena:** las reglas de Kalia (12 meses, $10 por punto, múltiplos de 500, tiendas T-001 a T-046) están en el código. El enunciado pide un solo corte vertical y no la plataforma multi-cadena (R-13).
- **Hash de logs con HMAC:** uso SHA-256 corto, con el mismo formato que ya usa el agregador (D-07, R-11).

## Si tuviera más tiempo
1. **Postgres + Docker Compose** con un bloqueo por socio, y la prueba API-AC-07 ejecutada también contra Postgres (R-01, R-15).
2. **Vencimiento al final del día en hora de Bogotá,** validado con negocio y con la SIC (R-05). Es un cambio en `CalculadoraSaldo.Vencimiento` más su prueba de borde.
3. **Conciliación previa a la migración:** saldos nuevos contra los de caja para los 310.000 socios, con movimientos de ajuste trazables (R-06).
4. **Pruebas de carga con un historial realista** (socios Oro y Platino con 50 a 500 movimientos) y con el pico de 1.200 canjes/min. Si hiciera falta, una instantánea de lotes por socio (R-02).
5. **Playwright + `@axe-core/playwright`** en Chrome, Edge y Firefox a 360 px, para cubrir el contraste y el layout de forma automática (R-10).
6. **Configuración por cadena y `cadena_id`** en datos, tokens y consultas, con pruebas de aislamiento entre cadenas (R-13, R-14).
7. **Timeout más corto en la pantalla de confirmación** del bono en las tabletas (R-07), y TTL de 24 h para las claves de idempotencia (R-03).
8. **CSP como encabezado,** HMAC en los logs y retiro del endpoint `/movimientos` que consultaba la 1.4.2 (R-09, R-11, R-17).
