# CLAUDE.md — Kalia Puntos (prueba DS-FS-20261215-ukdv)

Reglas comunes para cualquier sesión o agente que trabaje en este repositorio. Todo en **español**.

## Contexto
Corte vertical del módulo de puntos de Kalia Puntos: API de saldo y canje por bonos + pantalla "Mis puntos" (web y tabletas compartidas de tienda). Enunciado: `docs/ENUNCIADO.md`. Fuente de verdad funcional: `docs/SPEC.md`. Registro de decisiones: `DECISIONES.md`.

## Stack (no cambiar sin una entrada nueva en DECISIONES.md)
- Backend: .NET 10 (LTS), ASP.NET Core Minimal APIs, SQLite con `Microsoft.Data.Sqlite` + Dapper. `TimeProvider` inyectado para el reloj.
- Pruebas backend: xUnit + `WebApplicationFactory` (Microsoft.AspNetCore.Mvc.Testing).
- Frontend: React + TypeScript estricto + Vite. TanStack Query para el GET, zod para validación.
- Pruebas frontend: Vitest + React Testing Library + vitest-axe (o jest-axe).
- Rendimiento: `npx autocannon`.
- Orquestación: `package.json` en la raíz con `npm test` que ejecuta backend y frontend.

## Estructura
```
backend/src/KaliaPuntos.Api/        # Program.cs, Endpoints/, Dominio/, Datos/
backend/tests/KaliaPuntos.Api.Tests/
frontend/src/features/mis-puntos/
docs/SPEC.md  docs/ENUNCIADO.md  docs/prompts/  docs/perf/
```

## Prohibiciones (no negociables)
1. Nada de tokens, códigos de bono, cédula, celular ni nombre en logs. Loguear solo id de socio con hash corto, códigos de error y tiempos.
2. Cada respuesta entrega solo lo que pide el contrato (Ley 1581). Nunca devolver cédula ni celular.
3. Errores siempre `{ codigo, mensaje }` (400 además `errores[]`), sin stack traces ni detalles internos.
4. El cliente **no** calcula el saldo: lo muestra tal como viene del GET.
5. Frontend: nada en localStorage, sessionStorage, cookies ni IndexedDB. Estado del socio solo en memoria. Sin scripts de terceros.
6. No agregar endpoints, pantallas ni entidades fuera de la spec. Entidades: `Socio` y `Movimiento`, nada más.
7. El saldo se calcula y se descuenta dentro de **una transacción de escritura** (`BEGIN IMMEDIATE`).

## Convenciones
- IDs de criterios: `API-AC-NN`, `UI-AC-NN`, `NFR-NN`. Decisiones: `D-NN`.
- Los nombres de las pruebas empiezan con el ID del criterio: `API_AC_03_canje_valido_emite_bono`.
- Commits: Conventional Commits pequeños, con trailer `Refs: API-AC-03, D-04`.
- Flujo por criterio: prueba que falla → código → prueba en verde → commit.

## Definition of Done
- `npm test` desde la raíz pasa en verde.
- Cada criterio P1 de la spec tiene al menos una prueba automática.
- Cualquier decisión nueva queda registrada en `DECISIONES.md` (alternativas incluidas).
- Ningún log contiene datos sensibles (hay una prueba que lo verifica).

## Entorno
Windows + PowerShell. Usar `127.0.0.1` en lugar de `localhost`. Backend en `http://127.0.0.1:5080`, frontend en `http://127.0.0.1:5173` con proxy `/api` → backend.
