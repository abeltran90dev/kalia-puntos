# Kalia Puntos — Mis puntos y canje por bonos

Corte vertical del módulo de puntos de Kalia Puntos: API de saldo y canje por bonos + pantalla "Mis puntos".
Prueba técnica DS-FS-20261215-ukdv.

- Enunciado: [docs/ENUNCIADO.md](docs/ENUNCIADO.md)
- Especificación y criterios de aceptación: [docs/SPEC.md](docs/SPEC.md)
- Decisiones y supuestos: [DECISIONES.md](DECISIONES.md)

## Requisitos

- .NET SDK 10 (LTS) — `dotnet --version` → `10.x`
- Node.js 24 (incluye npm)
- Windows + PowerShell (también funciona en cualquier shell con `npm`)

No hace falta base de datos ni Docker: la API usa un archivo SQLite que crea y siembra sola al arrancar.

## Instalar

```powershell
npm --prefix frontend install
dotnet restore backend
```

## Ejecutar

En dos terminales, desde la raíz:

```powershell
npm run dev:api   # API en http://127.0.0.1:5080
npm run dev:web   # Pantalla en http://127.0.0.1:5173 (proxy /api → 5080)
```

Al iniciar, si la BD está vacía, la API carga los 3 socios y 8 movimientos de la sección 4.1 del enunciado
con fechas relativas al momento de la carga. El archivo queda en `backend/src/KaliaPuntos.Api/kalia-puntos.db`;
bórralo para volver a sembrar. La ruta se cambia con la variable `Datos__RutaBd`.

## Probar

```powershell
npm test
```

Ejecuta las pruebas del backend (xUnit + WebApplicationFactory, cada prueba con su propia BD temporal y reloj falso)
y las del frontend (Vitest + Testing Library + axe). Cada prueba empieza con el ID del criterio que cubre
(`API_AC_03_...`, `UI_AC_04_...`).

## Medir rendimiento

Con la API en modo Release:

```powershell
dotnet run -c Release --project backend/src/KaliaPuntos.Api --launch-profile http
npm run perf      # autocannon, 50 conexiones, 20 s sobre el GET de s-2001
```

Medición con historial realista y del POST (todo automático, no hace falta levantar la API):

```powershell
npm run perf:historial
```

Compila la API en Release y la levanta en `127.0.0.1:5081` sobre una **BD temporal** (`Datos__RutaBd` en la carpeta
temporal del sistema, que se borra al terminar). Ahí crea 50 socios sintéticos (`s-9001`…`s-9050`) con 150 movimientos
cada uno; la semilla del enunciado no cambia. Después mide el GET de `s-9001` y el POST con una `Idempotency-Key`
distinta por solicitud, contra socios sintéticos al azar.

### Resultados (50 conexiones, 20 s; i5-10300H, Windows 11)

autocannon no reporta el p95: se compara el p97.5 (p95 ≤ p97.5) y se da el p90 como cota inferior.

| Medición | p90 | p97.5 | Meta (p95) | Resultado | Salida |
|---|---|---|---|---|---|
| GET, s-2001 (5 movimientos) | 4 ms | 7 ms | ≤ 200 ms | Cumple | [get-puntos.txt](docs/perf/get-puntos.txt) |
| GET, socio con 150 movimientos | 16 ms | 22 ms | ≤ 200 ms | Cumple | [get-puntos-historial-150.txt](docs/perf/get-puntos-historial-150.txt) |
| POST saturado (50 conexiones sin pausa, ~230 canjes/s) | 275 ms | 323 ms | ≤ 300 ms | **No demostrado**: el p95 está entre 275 y 323 ms | [post-redenciones.txt](docs/perf/post-redenciones.txt) |
| POST al pico del enunciado (1.200 canjes/min = 20/s) | 75 ms | 94 ms | ≤ 300 ms | Cumple | [post-redenciones-pico.txt](docs/perf/post-redenciones-pico.txt) |

El POST saturado es unas 11 veces el pico de la sección 6. Todas las escrituras pasan por un solo escritor de SQLite
(`BEGIN IMMEDIATE`, D-02): con 50 solicitudes en cola y unos 4,4 ms por commit, la espera ronda los 220 ms.

Mediciones exploratorias del POST saturado (no son la configuración entregada):

| Variante | p97.5 | Máx | Canjes en 20 s |
|---|---|---|---|
| Sin cola en memoria (solo `busy_timeout`) | 457–670 ms | 6,3–9,5 s | ~3.950 |
| **Con cola FIFO en memoria (entregada)** | 323 ms | 366 ms | 4.568 |
| Cola + `PRAGMA synchronous=NORMAL` | 191 ms | 279 ms | 10.241 |

`synchronous=NORMAL` en WAL cumple la meta, pero ante un corte de energía puede perder los últimos canjes ya confirmados
al socio (un 201 con un bono que luego no existe). Por eso no se adoptó sin una decisión explícita; ver RIESGOS R-02.

## Tokens de ejemplo

Emitir sesiones no hace parte de la prueba; se usan los tokens de la sección 4.1 (`Authorization: Bearer <token>`).

| Socio | Nivel | Token | Saldo esperado |
|---|---|---|---|
| s-2001 | Oro | `ses_8Hk2Lm4Qp7Rt9Vx1Nb6c` | 5.500 (vencen 1.000 en ~10 días) |
| s-2002 | Clásico | `ses_3Df6Gh8Jk1Lz5Xc7Wq2e` | 800 |
| s-2003 | Plata | `ses_9Mn2Bv4Cx6Za8Sd0Pf5r` | 2.500 (los 1.200 vencieron) |

Ejemplo:

```powershell
$h = @{ Authorization = "Bearer ses_8Hk2Lm4Qp7Rt9Vx1Nb6c" }
Invoke-RestMethod http://127.0.0.1:5080/api/v1/socios/s-2001/puntos -Headers $h

$h["Idempotency-Key"] = [guid]::NewGuid().ToString()
Invoke-RestMethod http://127.0.0.1:5080/api/v1/socios/s-2001/redenciones -Method Post -Headers $h `
  -ContentType "application/json" -Body '{"puntos":1500,"tienda":"T-031"}'
```

## API

| Método | Ruta | Respuestas |
|---|---|---|
| GET | `/api/v1/socios/{id}/puntos` | 200 `{ socio{nombre,nivel}, saldo_disponible, proximo_vencimiento{puntos,fecha} \| null }` · 401 · 403 |
| POST | `/api/v1/socios/{id}/redenciones` | 201 `{ codigo_bono, valor_bono, puntos_canjeados, saldo_disponible, emitido_en }` · 400 · 401 · 403 · 409 · 422 |

- El POST exige el encabezado `Idempotency-Key` (máx. 64 caracteres). Repetirlo con el mismo cuerpo devuelve la misma
  respuesta sin descontar de nuevo; con otro cuerpo responde 409 `idempotencia_conflicto` (ver D-04).
- Todos los errores son `{ codigo, mensaje }`; el 400 agrega `errores: [{ campo, mensaje }]`.
- Todas las respuestas llevan `Cache-Control: no-store`.

## Interfaz

Pantalla única "Mis puntos" (web y tabletas compartidas), en `frontend/src/features/mis-puntos/`.

1. `npm run dev:api` y `npm run dev:web`, y abrir http://127.0.0.1:5173.
2. **Simular sesión de tableta** → "Socio de prueba s-2001" (el emisor de sesiones real no hace parte de la prueba).
3. Se ven nombre, nivel, saldo y próximo vencimiento. El formulario canjea puntos (mínimo 1.000, múltiplos de 500)
   en una tienda (T-001 a T-046) o en la web, y muestra el código y el valor del bono.
4. **Terminar**, o 2 minutos sin tocar la pantalla, borra sesión, saldo, bono y caché, y vuelve al inicio.

| Archivo | Responsabilidad |
|---|---|
| `api.ts` | `fetch` con timeout de 12 s, errores tipados (`ErrorApi`) y respuestas validadas con zod |
| `esquema.ts` | reglas del canje en zod, con los mismos textos del servidor |
| `sesion.tsx` | `{ id, token }` solo en memoria; `terminarSesion()` es la única limpieza |
| `usePuntos.ts` / `useCanje.ts` | GET sin caché persistente; POST con una `Idempotency-Key` por intento |
| `useInactividad.ts` | cierre automático tras 120 s sin interacción |
| `InicioSimulado`, `MisPuntos`, `FormularioCanje`, `ConfirmacionBono` | componentes de la pantalla |
| `pruebas/UI_AC_0N_*.test.tsx` | una suite por criterio de la spec |

Seguridad: nada se guarda en localStorage, sessionStorage, cookies ni IndexedDB. No hay scripts de terceros, y el
build (`npm --prefix frontend run build`) inserta una CSP que solo permite recursos del mismo origen. La confirmación
no tiene botón de copiar, para no dejar el código en el portapapeles de una tableta compartida.

### Validación espejo

`contrato/casos-validacion.json` tiene los casos de validación del canje. Los prueban `esquema.test.ts` (cliente)
y `ContratoValidacionTests` (servidor, contra el POST real). Si se cambia una regla en un solo lado, falla una de las dos suites.

### Verificaciones manuales (P2)

| Criterio | Cómo verificar | Resultado esperado |
|---|---|---|
| UI-AC-08 responsive | DevTools → modo dispositivo → ancho 360 px; recorrer inicio, pantalla principal, errores y confirmación | Sin scroll horizontal; el código del bono se ve completo; botones de al menos 44 px de alto |
| Flujo contra la API real | Con s-2001, canjear 1.500 en T-031 | Bono de 10 caracteres por $ 15.000; el saldo pasa de 5.500 a 4.000 y el próximo vencimiento a 4.000 puntos |
| Red lenta | DevTools → Network → "Offline" antes de Canjear; volver a "Online" y pulsar Reintentar | Mensaje con "Reintentar"; el reintento envía la misma `Idempotency-Key` (pestaña Network) y no descuenta dos veces |
| Teclado | Recorrer todo con Tab / Shift+Tab / Enter | Foco siempre visible; al confirmar, el foco va a "Tu bono está listo" |
| Contraste | axe DevTools o Lighthouse sobre la página | Contraste ≥ 4,5:1 (jsdom no calcula contraste, por eso no lo cubre la prueba automática) |

## Estructura

```
backend/src/KaliaPuntos.Api/
  Program.cs           arranque, esquema y semilla, middleware
  Dominio/             CalculadoraSaldo (saldo FIFO por lotes), GeneradorBono, Hashing
  Datos/               SQLite + Dapper: conexiones, esquema, semilla, repositorio
  Endpoints/           GET puntos, POST redenciones, filtro de autenticación, validación, errores
backend/tests/KaliaPuntos.Api.Tests/
  Dominio/             pruebas unitarias del cálculo y del bono
  Integracion/         pruebas HTTP por criterio (API-AC-01 … 09)
frontend/src/features/mis-puntos/   pantalla, hooks, esquema y pruebas por criterio (UI-AC-01 … 07)
contrato/              casos de validación compartidos por cliente y servidor
docs/                  enunciado, spec, prompts, mediciones
```
