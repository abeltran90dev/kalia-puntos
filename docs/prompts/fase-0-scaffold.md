# Fase 0 — Andamiaje (máx. 10 min)

Lee `CLAUDE.md` y `docs/SPEC.md`. No escribas lógica de negocio en esta fase.

1. Verifica las herramientas: `dotnet --version` (debe ser 10.x) y `node --version`. Si falta .NET 10, detente y avísame.
2. Crea la estructura de `CLAUDE.md`:
   - `dotnet new sln -n KaliaPuntos` en `backend/`
   - `dotnet new web -n KaliaPuntos.Api -o src/KaliaPuntos.Api`
   - `dotnet new xunit -n KaliaPuntos.Api.Tests -o tests/KaliaPuntos.Api.Tests`, con la referencia al proyecto de la API y a `Microsoft.AspNetCore.Mvc.Testing`
   - Paquetes de la API: `Microsoft.Data.Sqlite`, `Dapper`
   - Frontend: `npm create vite@latest frontend -- --template react-ts`; agrega `@tanstack/react-query`, `zod`, y como dev `vitest`, `@testing-library/react`, `@testing-library/user-event`, `@testing-library/jest-dom`, `jsdom`, `vitest-axe`, `eslint-plugin-jsx-a11y`
   - Proxy de Vite `/api` → `http://127.0.0.1:5080`; puerto 5173 en host 127.0.0.1
3. Crea el `package.json` de la raíz con los scripts:
   - `test`: `dotnet test backend && npm --prefix frontend run test -- --run`
   - `dev:api`, `dev:web`, `perf` (autocannon sobre el GET con el token de s-2001)
4. Crea `.gitignore` (bin, obj, node_modules, *.db, dist, .vs, *.jsonl).
5. Deja en `/api/v1/health` un endpoint temporal que no se commitea, solo para comprobar que todo arranca, y bórralo antes del commit.
6. Verifica que `npm test` corre (aunque haya 0 pruebas reales) y que `npm run dev:web` levanta.
7. Commits, en orden:
   - `chore: estructura inicial backend .NET 10 y frontend React+Vite`
   - `docs: CLAUDE.md, SPEC.md, enunciado y prompts`

Respóndeme con: los comandos ejecutados, el árbol de carpetas (2 niveles) y la salida de `npm test`.
