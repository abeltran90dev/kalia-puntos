# SPEC — Mis puntos y canje por bonos (v1.0, Approved)

P1 = prueba automática obligatoria. P2 = prueba si alcanza; si no, verificación manual en el README.

## Reglas de dominio
- R1. Cada acumulación vence `fecha + 12 meses` (`AddMonths(12)`). Lo no canjeado se pierde a esa fecha.
- R2. Canje FIFO por vencimiento: consume primero las acumulaciones que vencen antes.
- R3. Saldo disponible = suma de lo que queda de las acumulaciones vigentes después de reproducir todos los canjes en orden cronológico (FIFO sobre los lotes vigentes en la fecha de cada canje).
- R4. Próximo vencimiento = lo que queda del lote vigente que vence primero, con su fecha. `null` si el saldo es 0.
- R5. Bono: código único de 10 caracteres alfanuméricos en mayúscula sin caracteres ambiguos (sin 0/O/1/I), generado con `RandomNumberGenerator`. Valor = puntos × $10.
- R6. Un canje = un movimiento de tipo canje que guarda `codigo_bono`, `valor_bono` e `idempotency_key`. No hay una entidad Bono aparte.

Valores esperados con los datos de 4.1: s-2001 → saldo **5.500**, próximo vencimiento **1.000** en ~10 días · s-2002 → **800** · s-2003 → **2.500** (los 1.200 vencieron).

## API
```gherkin
# API-AC-01 (P1) Saldo calculado con vencimientos y FIFO
Dado el socio s-2001 cargado con los datos de 4.1
Cuando hace GET /api/v1/socios/s-2001/puntos con su token
Entonces responde 200 con saldo_disponible 5500 y proximo_vencimiento.puntos 1000
Y la respuesta solo contiene socio{nombre,nivel}, saldo_disponible y proximo_vencimiento
Y lleva el encabezado Cache-Control: no-store

# API-AC-02 (P1) Autenticación y autorización (GET y POST)
Sin token o con token inválido → 401. Token de s-2002 sobre /socios/s-2001 → 403. Socio inexistente con token válido → 404 solo si el token corresponde a ese id; si no, 403.
Todos con cuerpo { codigo, mensaje }.

# API-AC-03 (P1) Canje válido
Dado s-2001 con saldo 5500
Cuando hace POST /redenciones { puntos: 1500, tienda: "T-031" } con Idempotency-Key nueva
Entonces responde 201 con codigo_bono (10 caracteres), valor_bono 15000, puntos_canjeados 1500, saldo_disponible 4000, emitido_en
Y consume primero los 1000 que vencen en ~10 días

# API-AC-04 (P1) Validación
puntos no múltiplo de 500, menor que 1000, no entero o ausente → 400 con errores[{campo,mensaje}]
tienda distinta de T-001..T-046 o web → 400
Idempotency-Key ausente o con más de 64 caracteres → 400

# API-AC-05 (P1) Saldo insuficiente
puntos > saldo_disponible → 422 { codigo: "saldo_insuficiente", mensaje } y el saldo no cambia

# API-AC-06 (P1) Idempotencia (evita el doble descuento del 27-nov)
Misma Idempotency-Key y mismo cuerpo → responde lo mismo que la primera vez (mismo codigo_bono) y descuenta una sola vez
Misma Idempotency-Key con otro cuerpo → 409 { codigo: "idempotencia_conflicto" }

# API-AC-07 (P1) Concurrencia web + tableta
Dado s-2001 con saldo 5500
Cuando llegan 10 POST simultáneos de 1000 puntos con claves distintas
Entonces exactamente 5 responden 201, 5 responden 422 y el saldo final es 500 (nunca negativo)

# API-AC-08 (P1) Logs sin datos sensibles
Tras un GET y un POST, los logs capturados no contienen el token, el codigo_bono, el nombre, la cédula ni el celular

# API-AC-09 (P2) Datos semilla
Al iniciar, si la BD está vacía, se cargan los 3 socios y 8 movimientos de 4.1 con fechas relativas al momento de la carga
```

## Interfaz (pantalla única "Mis puntos")
Simulación de sesión: una pantalla de inicio "Simular sesión de tableta" entrega `{ id, token }` (el emisor de sesión real no hace parte de la prueba). Todo se guarda solo en memoria.

```gherkin
# UI-AC-01 (P1) Carga y datos
Muestra un estado de carga accesible (aria-busy / role=status) y luego nombre, nivel, saldo y próximo vencimiento (o "No tienes puntos por vencer")

# UI-AC-02 (P1) Validación coherente con el servidor
El mismo esquema (múltiplo de 500, mínimo 1000, ≤ saldo, tienda T-001..T-046 o web) bloquea el envío y muestra el error junto al campo (aria-describedby, aria-invalid)

# UI-AC-03 (P1) Envío seguro ante red lenta
Al canjear: el botón queda deshabilitado, se genera UNA Idempotency-Key por intento de canje y los reintentos (automático tras timeout o manual) reutilizan la misma clave. Timeout del cliente 12 s (mayor que el corte de 10 s del gateway)

# UI-AC-04 (P1) Confirmación
201 → muestra código y valor del bono en una región aria-live, mueve el foco al título de confirmación y actualiza el saldo con el que devuelve el servidor

# UI-AC-05 (P1) Saldo insuficiente y errores
422 → mensaje específico con el saldo actual. 401/403 → vuelve al inicio. Red/5xx → mensaje con opción "Reintentar" (misma clave)

# UI-AC-06 (P1) Terminar e inactividad (tabletas compartidas)
"Terminar" o 2 min sin interacción → borra token, saldo, bono y la caché de TanStack Query, y vuelve al inicio

# UI-AC-07 (P1) Accesibilidad automática
La pantalla en sus estados principal y de confirmación no tiene violaciones de axe

# UI-AC-08 (P2) Responsive
Usable desde 360 px de ancho sin scroll horizontal
```

## No funcionales
- NFR-01 (P1): autocannon, 50 conexiones, 20 s. p95 GET ≤ 200 ms. Resultado en `docs/perf/`.
- NFR-02 (P2): POST ≤ 300 ms p95 con claves distintas.
