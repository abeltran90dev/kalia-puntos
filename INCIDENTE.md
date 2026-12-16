# Incidente 27-nov-2026 (Black Friday): saldos que la caja no acepta y canjes descontados dos veces

Fuente única: las 30 líneas de registros de la sección 4.1 del enunciado. No hay más logs ni el código de la v1.4.2, así que lo que no se puede probar con esas líneas se marca como **inferencia**. Las referencias `L60`, `L64`… son los números de línea de `docs/ENUNCIADO.md`.

## 1. Resumen
Fueron **dos fallas distintas** el mismo día:
1. **Saldo mostrado incorrecto (capa cliente, portal-web 1.4.2).** La pantalla Mis puntos calculaba el saldo en el navegador a partir de la primera página de `GET /movimientos` (`limite=50`). Los socios con más de 50 movimientos, o con puntos vencidos, veían un saldo que no existía. El servidor tenía el saldo correcto y la caja lo usaba.
2. **Canje descontado dos veces (cliente + servidor).** El cliente se rinde a los 5 s, por debajo de la latencia de las tiendas (hasta 6 s) y del corte del gateway (10 s), y el canje se reenvía. El servidor no tiene idempotencia y emite un segundo bono.

## 2. Cronología
| Hora | Línea | Evento | Lectura |
|---|---|---|---|
| 00:00–00:07 | L59–L60 | Job de vencimientos: 41.210 acumulaciones vencidas, `errores=0` | Corre bien. Desde ese momento muchos socios tienen puntos vencidos |
| 07:40 | L61 | Deploy portal-web 1.4.2: "banner black friday y estilos" | Cambio cosmético |
| 07:55 | L62 | Deploy api-puntos 3.8.0: índice `(socio_id, fecha)` | Cambio de rendimiento |
| 09:00 | L63 | Campaña a 310.000 socios | Pico de tráfico |
| 09:12 | L64–L66 | #4e1a: `total=12 items=12`, muestra 3.200, canjea 3.000 → 201 | Con ≤ 50 movimientos y sin vencidos, el saldo cuadra |
| 09:20 | L67–L71 | #91c3: `total=143 items=50`, **muestra 21.700**; pide 20.000 → 422, el servidor dice **disponibles=8650**; el cliente muestra "Intenta más tarde" | El servidor tiene el saldo correcto; el cliente calculó otro con 50 de 143 movimientos y además mostró un mensaje engañoso |
| 09:24 | L72 | `db_pool activos=9/30 p95_consulta_ms=18` | La BD está holgada |
| 09:31 | L73–L74 | #07bd: `total=48 items=48`, muestra 6.500 | Sin evidencia de error |
| 09:38 | L75–L77 | #c8f0: `total=61 items=50`, **muestra −1.500** y `TypeError ... 'vence_en'` | La página 1 trae canjes cuyas acumulaciones quedaron en la página 2: el cliente resta sin tener los lotes y busca `vence_en` en un lote que no está en la lista |
| 09:45 | L78 | CDN `cache_hit=97% p95_ttfb_ms=140` | El portal se sirve bien |
| 09:52:30–31 | L79–L80 | #5a77 en T-031: `total=37 items=37`, muestra **12.000** | Saldo de partida del caso: 12.000 − 5.000 − 5.000 = 2.000 (L85) |
| 09:52:40 | L81 | #5a77 en T-031: `canje_enviado puntos=5000` | |
| 09:52:45 | L82 | `timeout_cliente espera_ms=5000` | El cliente se rinde a los 5 s |
| 09:52:48 | L83 | 1.er POST → **201 en 7.820 ms** | El canje **sí** se hizo (llegó tarde, dentro del corte de 10 s del gateway) |
| 09:52:51 | L84 | 2.º POST idéntico → 201 en 104 ms | Reenvío (reintento del cliente o nuevo clic del asesor; los logs no distinguen cuál) |
| 09:52:51 | L85 | `bono_emitido bonos_socio_hoy=2 saldo_resultante=2000` | 12.000 − 5.000 − 5.000: **doble descuento y dos bonos** |
| 11:00 | L86 | Caja: 5.140 canjes en la última hora, **1.312 rechazados** por saldo insuficiente | Socios que llegan a caja con el saldo inflado de la pantalla |
| 12:40–12:41 | L87–L88 | 212 tickets "no coinciden con caja" y 9 "me descontaron dos veces" | Impacto en soporte |

## 3. Hipótesis descartadas
| Hipótesis | Por qué se descarta | Línea |
|---|---|---|
| El job de vencimientos falló y dejó saldos mal | Terminó con `errores=0`, y el servidor da saldos coherentes con la caja (`disponibles=8650`) | L60, L70 |
| El deploy de la API 3.8.0 (índice) degradó o corrompió las consultas | GET en 47–55 ms, p95 de consulta 18 ms, pool 9/30. El índice no cambia datos | L64, L67, L72 |
| La BD saturada por la campaña | Pool en 9/30 y p95 de 18 ms en plena campaña | L72 |
| El CDN o la carga del portal | 97 % de cache hit y TTFB p95 de 140 ms | L78 |
| El servidor calcula mal el saldo | El servidor rechaza con el saldo real (8.650), la caja usa el mismo servidor y rechaza lo mismo | L70, L86 |
| Los cambios de estilos de la 1.4.2 causaron el error | El error aparece solo si `total > items` o con puntos vencidos (L64 vs L67/L75): depende de datos, no de estilos. **Inferencia:** la lógica de cálculo ya venía de antes de la 1.4.2; sin su código no se puede confirmar | L61, L64, L67, L75 |
| El doble canje fue un doble clic | Entre los dos POST pasan unos 11 s (L81 → L84), con un timeout de por medio (L82). Es un reenvío tras un timeout, no un doble clic | L81–L84 |

## 4. Causa raíz y capa
- **Saldo incorrecto → capa cliente (portal-web 1.4.2).** El cliente derivaba un dato de negocio (el saldo) de una lista paginada e incompleta, sin aplicar vencimientos ni FIFO. La evidencia: el error ocurre exactamente cuando `total > items` (L67, L75), el saldo puede salir negativo (L76) y el `TypeError` sobre `vence_en` (L77) muestra que el cliente busca lotes que no tiene.
- **Doble descuento → capa servidor (api-puntos), disparada por el cliente.** El disparador es el cliente: timeout de 5 s, menor que la latencia real y que el corte del gateway, más el reenvío. Pero la causa raíz es que **el servidor no garantiza "un canje = un bono"** (glosario 4.3): acepta dos POST idénticos y descuenta dos veces (L83–L85). Ningún cliente puede garantizar esa regla en una red con cortes de 15 s. Tiene que garantizarla el servidor.

## 5. Impacto
- 1.312 de 5.140 canjes rechazados en caja en una hora (25 %) (L86).
- 212 tickets por saldos que no coinciden y 9 por doble descuento al mediodía (L87–L88). Ese conteo lo reportaron los socios; los dobles reales pueden ser más.
- Cada doble canje deja dos bonos al portador en circulación: en el caso de L85, 5.000 puntos = $50.000 de más.
- Riesgo regulatorio: suma a las 640 quejas por vencimientos y a la solicitud de la SIC.

## 6. Remediación
**Inmediata:**
1. Hotfix del portal: mostrar el saldo que entrega el servidor y no calcularlo. Mientras tanto, quitar el saldo de la pantalla antes que mostrar uno falso.
2. Subir el timeout del cliente por encima de 10 s y desactivar el reenvío del canje.
3. Mensaje correcto en el 422 ("saldo insuficiente, tu saldo es X") en lugar de "Intenta más tarde" (L71).

**Corrección de datos:** buscar pares de canjes del mismo socio, monto y tienda separados por menos de 60 s (`bonos_socio_hoy ≥ 2`). Anular el segundo bono si no se usó y devolver los puntos con un movimiento de ajuste trazable. Si ya se usó, va a revisión manual. Contactar a los socios afectados.

**Estructural:** el corte nuevo (sección 7).

## 7. Cómo este corte evita que se repita
| Falla | Control en el corte | Evidencia |
|---|---|---|
| El cliente calcula el saldo | `GET /puntos` entrega `saldo_disponible` y `proximo_vencimiento` calculados en el servidor con FIFO y vencimientos (D-03). El cliente lo muestra tal cual (regla 4 de CLAUDE.md) y valida la forma de la respuesta con zod | API-AC-01, `UI_AC_01_carga` ("el saldo se muestra tal como viene") |
| Lista paginada incompleta | El contrato nuevo no expone movimientos: el cliente no tiene con qué equivocarse | Contrato 4.2 |
| Vencimientos inesperados (640 quejas) | Próximo vencimiento visible con puntos y fecha; reglas de borde con prueba unitaria (respuesta a la SIC) | D-16, pruebas de `CalculadoraSaldo` |
| Doble descuento | `Idempotency-Key` obligatoria + UNIQUE `(socio_id, clave)` + transacción `BEGIN IMMEDIATE` | API-AC-06 (10 reintentos simultáneos → 1 bono), API-AC-07 |
| Timeout del cliente menor que la red | Timeout de 12 s (mayor que el corte de 10 s del gateway); el reintento automático y el manual reutilizan la misma clave | UI-AC-03, D-09 |
| Doble clic o doble envío | Botón deshabilitado y un solo POST en curso | `UI_AC_03_envio_seguro` |
| Mensaje genérico ante el 422 | Mensaje específico con el saldo real | API-AC-05, `UI_AC_05_errores` |
| Logs sin poder correlacionar | `soc=#xxxx` (mismo formato del agregador), sin datos sensibles | API-AC-08 |
