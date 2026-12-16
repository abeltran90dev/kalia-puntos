# Fase 2 — Interfaz "Mis puntos" (máx. 25 min)

Lee `CLAUDE.md`, `docs/SPEC.md` (UI-AC-01 a UI-AC-08) y las decisiones D-04, D-08, D-09 y D-10 de `DECISIONES.md`. Flujo: prueba → código → commit, por criterio. Push al terminar.

## Diseño (ya decidido)
Todo en `frontend/src/features/mis-puntos/`:
- `api.ts`: `fetch` con `AbortController` y timeout de **12 s**. Mapea 400, 401, 403, 409, 422, 5xx y errores de red a un tipo `ErrorApi` discriminado. Nunca loguea el token ni el bono en la consola.
- `esquema.ts`: zod. `puntos` entero, múltiplo de 500, mínimo 1000 y ≤ saldo (el esquema se construye con el saldo como parámetro). `tienda` ∈ `["web", "T-001" … "T-046"]`, con la lista generada en código. Los mensajes son los mismos textos del servidor cuando aplica.
- `SesionContext` + `useSesion`: `{ id, token }` solo en memoria. `terminarSesion()` es la **única** función de limpieza: `queryClient.clear()`, borra la sesión, el bono y el formulario, y vuelve a la pantalla de inicio.
- `useInactividad(120_000, terminarSesion)`: se reinicia con pointerdown, keydown y touchstart. Limpia sus listeners al desmontar.
- `usePuntos`: `useQuery` con `gcTime: 0`, `staleTime: 0` y `retry` solo ante errores de red.
- `useCanje`: `useMutation`. La `Idempotency-Key` (`crypto.randomUUID()`) se crea **al confirmar un intento** y se guarda en un `useRef`. "Reintentar" tras un timeout o un error de red reutiliza la misma clave. Se genera una nueva solo cuando el usuario cambia los valores o tras un 201. Tras un 201, `setQueryData` aplica el `saldo_disponible` devuelto (el cliente nunca calcula el saldo). Ante un 401 o 403, llama a `terminarSesion()`.
- **Componentes:**
  - `InicioSimulado`: "Simular sesión de tableta" con 3 botones "Socio de prueba s-2001/2/3". No muestra nombres ni tokens.
  - `MisPuntos`: h1, nombre, nivel, saldo con formato `es-CO` y próximo vencimiento con su fecha, o "No tienes puntos por vencer".
  - `FormularioCanje`: input de texto con `inputMode="numeric"` y un `select` de tienda. El botón queda deshabilitado y con `aria-busy` mientras envía.
  - `ConfirmacionBono`: código grande y legible, valor en pesos, "Muéstralo en caja". **Sin botón de copiar**: el portapapeles queda en una tableta compartida.
  - Botón "Terminar" siempre visible.
- **Accesibilidad (WCAG 2.2 AA):**
  - `label` asociado a cada campo; errores junto al campo con `aria-describedby` y `aria-invalid`.
  - Una región `role="status"` / `aria-live="polite"` para la carga y la confirmación; `role="alert"` para los errores.
  - Al confirmar, el foco pasa al h2 de la confirmación (`tabIndex=-1`).
  - Foco visible, objetivos táctiles de al menos 24×24 px (24 es el mínimo de 2.5.8; usa 44 en botones) y contraste ≥ 4,5:1.
  - Desde 360 px sin scroll horizontal. `lang="es"`.
- **Seguridad:**
  - Cero localStorage, sessionStorage y cookies.
  - CSP solo en el build, con un plugin de Vite (`transformIndexHtml`, `apply: 'build'`): `default-src 'self'; script-src 'self'; connect-src 'self'; style-src 'self'; frame-ancestors 'none'`.
  - Sin dependencias que inyecten scripts de terceros.
- **Validación espejo (D-10):** crea `contrato/casos-validacion.json` en la raíz con unos 15 casos `{ puntos, tienda, saldo, valido, campo? }`. Pruébalo **en ambos lados**: un test de Vitest contra `esquema.ts` y un `[Theory]` de xUnit que lea el mismo archivo y lo envíe al POST. Si un lado diverge, falla.

## Pruebas (Vitest + RTL, fetch simulado con `vi.stubGlobal`, timers falsos donde haga falta)
- `UI_AC_01`: carga con estado accesible y luego los datos; caso sin vencimiento.
- `UI_AC_02`: cada regla bloquea el envío y muestra el mensaje junto al campo (no se llama a fetch).
- `UI_AC_03`: doble clic → un solo fetch. Tras un timeout, Reintentar envía la **misma** Idempotency-Key. Si se cambian los valores, la clave es nueva.
- `UI_AC_04`: 201 → código, valor y saldo nuevo; el foco queda en la confirmación.
- `UI_AC_05`: 422 con mensaje específico; 401 → vuelve al inicio; red caída → Reintentar.
- `UI_AC_06`: Terminar e inactividad de 120 s → inicio, y el saldo ni el código siguen en el DOM. Un spy sobre `Storage.prototype.setItem` comprueba que nunca se llama y `document.cookie` queda vacío.
- `UI_AC_07`: axe (vitest-axe) sin violaciones en la pantalla principal, con errores de formulario y en la confirmación.

## Al terminar
- `npm test` en verde desde la raíz.
- Prueba manual contra la API real (`npm run dev:api` + `npm run dev:web`) con s-2001: canjea 1500 en T-031 y comprueba que el saldo pasa a 4000.
- Actualiza el README con la sección "Interfaz" y las verificaciones manuales P2 (UI-AC-08 a 360 px).
- Respóndeme con: los criterios y sus pruebas, la salida de `npm test` y las decisiones que hayas tomado fuera de este prompt.
