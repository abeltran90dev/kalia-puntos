# Riesgos técnicos

Escala: Probabilidad (P) e Impacto (I) en Alta / Media / Baja.

## A. Riesgos del corte actual
| # | Riesgo | P | I | Mitigación |
|---|---|---|---|---|
| R-01 | **SQLite tiene un solo escritor y no admite varias instancias.** `BEGIN IMMEDIATE` serializa bien en un proceso, pero con dos réplicas de la API sobre archivos distintos no hay garantía | Alta (al escalar) | Alta | Para producción: PostgreSQL con `SELECT … FOR UPDATE` sobre la fila del socio (o un advisory lock por socio) y la misma prueba API-AC-07 contra Postgres. 1.200 canjes/min = 20/s; una instancia SQLite lo soporta, pero no da alta disponibilidad |
| R-02 | **El recálculo del saldo crece con el historial.** Medido: el GET con 150 movimientos da p97.5 de 22 ms (frente a 7 ms con 5 movimientos), así que hay margen amplio frente a los 200 ms | Baja | Media | Volver a medir con 500 o más movimientos antes de llevarlo a otras cadenas. Si se acerca a la meta: instantánea de lotes por socio actualizada en la misma transacción del canje, sin perder la reproducción completa para auditoría |
| R-19 | **POST en saturación:** con 50 conexiones sin pausa (~230/s), el p95 queda entre 275 y 323 ms; no se demuestra la meta de 300 ms (D-25) | Baja (11 veces el pico) | Media | Al pico real mide 94 ms. Para escalar: Postgres (R-01) y límite de tasa por socio en el gateway |
| R-03 | **Las claves de idempotencia no expiran** y quedan para siempre en `movimientos` | Baja | Baja | Política de retención: la clave se ignora después de 24 h. El índice UNIQUE se mantiene, porque la clave es por socio |
| R-04 | **Los tokens no expiran ni rotan** (los emite otro sistema, fuera de la prueba) | Media | Alta | Integrar el emisor real: expiración corta (≤ 15 min en tabletas), revocación y vínculo con la cadena |
| R-05 | **Vencimiento a la hora exacta de la compra.** `AddMonths(12)` conserva la hora exacta de la compra: el lote vence a esa hora 12 meses después, no al final del día. Un socio que mira su saldo la mañana del día de vencimiento puede perder los puntos esa misma tarde. Además, una compra del 29 de febrero vence el 28 de febrero. | Media | Media | Definir con negocio y con la SIC si se vence al final del día local. Implementarlo en `CalculadoraSaldo.Vencimiento` con zona `America/Bogota` y su prueba de borde |
| R-06 | **Reproducir FIFO sobre los canjes históricos puede no coincidir con lo que descontó el sistema anterior** (S-02). Al migrar, algunos saldos cambiarían | Alta | Alta | Antes del corte, conciliar los saldos nuevos contra los de caja para todos los socios. Las diferencias se resuelven con movimientos de ajuste trazables, nunca editando el historial |
| R-07 | **El bono queda visible en la pantalla de una tableta compartida** hasta Terminar o 2 min sin uso. Es al portador | Media | Media | Timeout más corto en la pantalla de confirmación (p. ej. 45 s). Instrucción al asesor de presionar Terminar. No hay botón de copiar, para que no quede en el portapapeles |
| R-08 | **Espera máxima de unos 25 s** (timeout de 12 s + reintento automático) en la red de tienda | Media | Baja | Mensaje "Seguimos intentando con el mismo canje". El servidor es idempotente, así que un reenvío del asesor no descuenta dos veces |
| R-09 | **La CSP va en un `<meta>`**: `frame-ancestors` no tiene efecto ahí | Alta | Media | En producción, la CSP también como encabezado HTTP en el servidor web o CDN, con `frame-ancestors 'none'` |
| R-10 | **El contraste y los 360 px no tienen prueba automática** (jsdom no calcula estilos) | Media | Media | Verificación manual con axe DevTools o Lighthouse (tabla P2 del README). A futuro, Playwright + `@axe-core/playwright` en un navegador real |
| R-11 | **El hash de 4 caracteres en los logs** colisiona (65.536 valores para 310.000 socios) y, sin clave, se puede revertir con un diccionario de ids | Media | Baja | HMAC-SHA256 con una clave secreta y 8 caracteres. Correlacionar siempre dentro de una ventana de tiempo |
| R-12 | **La validación se duplica en C# y TypeScript** y puede divergir | Media | Media | Ya mitigado: `contrato/casos-validacion.json` se prueba en ambos lados. Toda regla nueva entra primero en ese archivo |

## B. Riesgos de llevarlo a las otras 8 cadenas
| # | Riesgo | P | I | Mitigación |
|---|---|---|---|---|
| R-13 | **Reglas fijas en el código para Kalia:** 12 meses, 1 punto = $10, múltiplos de 500, mínimo 1.000, tiendas T-001 a T-046 | Alta | Alta | Una configuración por cadena (tabla o archivo versionado) que lean `CalculadoraSaldo`, `ValidadorCanje` y `esquema.ts`. Los casos espejo se parametrizan por cadena |
| R-14 | **Aislamiento entre cadenas:** un token de la cadena A no debe poder leer socios de la B, y los ids pueden repetirse | Media | Alta | `cadena_id` en socios y movimientos, en el índice y en todas las consultas. El token incluye la cadena. Pruebas de autorización entre cadenas (403) |
| R-15 | **Carga combinada:** 9 cadenas con campañas simultáneas superan lo que soporta una instancia SQLite | Alta | Alta | Postgres (R-01) + pruebas de carga con el pico combinado + límite de tasa por socio en el gateway |
| R-16 | **Integración con distintas cajas:** cada cadena valida los bonos con su propio sistema | Media | Alta | Contrato de bono estable (10 caracteres, valor en pesos). Definir el ciclo de vida (emitido → usado → anulado) antes de la segunda cadena: requiere sacar el bono a su propia entidad (D-05) |
| R-17 | **Clientes viejos (como la 1.4.2) siguen consultando `/movimientos`** durante la transición | Media | Alta | Retirar ese endpoint o restringirlo a uso interno. Monitorear `vista=mis_puntos version=` en RUM hasta que no queden versiones viejas |
| R-18 | **Distinto marco legal o de datos por cadena** (Ley 1581, autorizaciones de tratamiento) | Baja | Media | Revisar con legal por cadena. El corte ya entrega solo lo mínimo y no expone cédula ni celular |
