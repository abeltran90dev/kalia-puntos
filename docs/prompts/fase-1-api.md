# Fase 1 — API y persistencia (máx. 30 min)

Lee `CLAUDE.md` y `docs/SPEC.md`. Implementa API-AC-01 a API-AC-09 con el flujo prueba → código → commit, un commit por criterio o por un par de criterios relacionados.

## Diseño (ya decidido: no lo cambies sin avisarme)
- **Tablas:**
  - `socios(id, nombre, cedula, celular, nivel, token_hash)`, donde el token se guarda como SHA-256, nunca en claro.
  - `movimientos(id, socio_id, tipo, puntos, fecha, origen, tienda, codigo_bono UNIQUE NULL, valor_bono NULL, idempotency_key NULL, request_hash NULL)`.
  - Índices: `(socio_id, fecha)` y UNIQUE `(socio_id, idempotency_key)`.
- **Dominio puro y testeable** (`Dominio/CalculadoraSaldo.cs`): recibe los movimientos y `ahora`, y devuelve los lotes con lo que les queda. Reproduce los canjes en orden cronológico consumiendo FIFO los lotes vigentes en la fecha de cada canje. Calcula el saldo y el próximo vencimiento. Agrega pruebas unitarias propias además de las de integración. Con los datos de 4.1, s-2001 debe dar 5500 y 1000.
- **Autenticación:** un middleware o filtro lee `Authorization: Bearer`, busca por hash y deja el socio en el contexto. Responde 401 o 403 según la SPEC. La comparación se hace por hash, sin loguear el token.
- **POST /redenciones:**
  1. Validar (400).
  2. Abrir una conexión con una transacción `BEGIN IMMEDIATE` (en Microsoft.Data.Sqlite, `BeginTransaction(deferred: false)`).
  3. Si ya existe la idempotency_key: con el mismo `request_hash`, devolver la respuesta guardada; con otro, responder 409.
  4. Cargar los movimientos, calcular el saldo y responder 422 si no alcanza.
  5. Insertar el movimiento canje con el bono y hacer commit.
  6. Responder 201.
  - Connection string sin `Cache=Shared`, con `Pooling=True`; al abrir, `PRAGMA journal_mode=WAL; PRAGMA busy_timeout=5000;`.
- **Reloj:** `TimeProvider` inyectado. Las pruebas usan `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`).
- **Semilla:** si la BD está vacía, se cargan los datos de 4.1 con fechas relativas a `TimeProvider.GetUtcNow()`. Cada prueba usa una BD temporal propia.
- **Respuestas:** `Cache-Control: no-store` en todas. Los errores se manejan con un handler global que responde `{codigo, mensaje}`.
- **Logs:** con la plantilla `soc=#xxxx` (los 4 primeros caracteres hex del SHA-256 del id), tiempos y códigos. La prueba API-AC-08 captura los logs con un `ILoggerProvider` de prueba.
- **JSON:** en snake_case (`JsonNamingPolicy.SnakeCaseLower`).

## Al terminar
- `npm test` en verde.
- README.md con: requisitos (.NET 10, Node 24), instalar, ejecutar (`npm run dev:api`, `npm run dev:web`), probar (`npm test`), medir (`npm run perf`) y los tokens de ejemplo.
- Ejecuta `npm run perf` con la API en modo Release y guarda la salida en `docs/perf/get-puntos.txt`.
- Respóndeme con: la lista de criterios y sus pruebas, la salida de `npm test`, el p95 medido y cualquier decisión que hayas tenido que tomar fuera de este prompt (para registrarla en DECISIONES.md).
