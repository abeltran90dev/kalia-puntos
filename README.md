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

Último resultado: [docs/perf/get-puntos.txt](docs/perf/get-puntos.txt).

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
frontend/src/features/mis-puntos/
docs/                  enunciado, spec, prompts, mediciones
```
