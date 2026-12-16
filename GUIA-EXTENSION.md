# Guía de extensión: canje por donación (sin bono)

Para alguien recién llegado al proyecto. Objetivo: que un socio pueda donar puntos a una fundación. Se descuentan los puntos igual que en un canje, pero **no se emite bono**. Todo lo que hoy existe debe seguir funcionando igual, y `npm test` debe quedar en verde en cada paso.

## 0. Antes de empezar
1. Lee `CLAUDE.md` (reglas que no se negocian), `docs/SPEC.md` y `DECISIONES.md` (en especial D-02, D-03, D-04, D-05 y D-15).
2. Desde la raíz del repo, comprueba que todo está en verde:
   ```powershell
   npm test
   ```
3. Crea una rama: `git checkout -b feat/donaciones`.

## 1. Decide y deja escrito (antes del código)
- **Endpoint nuevo `POST /api/v1/socios/{id}/donaciones`** con cuerpo `{ puntos, fundacion }` y respuesta 201 `{ puntos_donados, saldo_disponible, donado_en, fundacion }`.
  - ¿Por qué no reutilizar `/redenciones`? Su 201 promete `codigo_bono` y `valor_bono`, y los clientes actuales dependen de eso. Un endpoint aparte no rompe a nadie.
- **Fundaciones válidas:** una lista cerrada de códigos (p. ej. `F-001`…), nunca texto libre.
- **Las mismas reglas de puntos** que el canje (múltiplos de 500, mínimo 1.000), salvo que negocio diga otra cosa.
- Escríbelo en `docs/SPEC.md` como `DON-AC-01…` (Gherkin, P1/P2) y en `DECISIONES.md` como una nueva `D-NN`, con las alternativas que descartaste.

## 2. La trampa: el mapeo del tipo de movimiento
En `backend/src/KaliaPuntos.Api/Datos/RepositorioPuntos.cs`, `CargarMovimientosAsync` hace:
```csharp
f.Tipo == "canje" ? TipoMovimiento.Canje : TipoMovimiento.Acumulacion
```
**Cualquier tipo desconocido se lee como ACUMULACIÓN.** Si agregas filas `'donacion'` sin cambiar esto, cada donación **sumaría** puntos en lugar de restarlos. Por eso este paso va primero y con prueba.

## 3. Pasos en orden (prueba que falla → código → verde → commit)

| # | Qué | Archivo | Prueba primero |
|---|---|---|---|
| 1 | Agrega `Donacion` al enum `TipoMovimiento` | `Dominio/Movimiento.cs` | — |
| 2 | La calculadora trata `Donacion` como un débito, igual que `Canje`. Hoy todo lo que no es `Acumulacion` ya consume FIFO (`if (m.Tipo == TipoMovimiento.Acumulacion) … continue;`), así que **no cambies el algoritmo**. Solo agrega la prueba que lo fija | `Dominio/CalculadoraSaldo.cs` (sin cambios de lógica) | Prueba unitaria: s-2001 dona 1.000 → saldo 4.500 y se consume primero el lote que vence en ~10 días |
| 3 | Mapeo explícito de los 3 tipos, con excepción si llega un tipo desconocido (nunca el valor por defecto `Acumulacion`) | `Datos/RepositorioPuntos.cs` | Prueba: una fila `'donacion'` resta. Un tipo desconocido lanza un error y no se trata como acumulación |
| 4 | Esquema: `CHECK (tipo IN ('acumulacion','canje','donacion'))` y una columna `fundacion TEXT NULL`. ⚠️ `CREATE TABLE IF NOT EXISTS` **no modifica** una tabla existente y SQLite no permite alterar un `CHECK`. En desarrollo, borra `kalia-puntos.db`; en un entorno con datos hace falta una migración que reconstruya la tabla | `Datos/Esquema.cs` | Las pruebas ya crean una BD nueva por prueba |
| 5 | `InsertarDonacionAsync` (sin `codigo_bono` ni `valor_bono`) y una búsqueda por clave que devuelva también el `tipo` | `Datos/RepositorioPuntos.cs` | — |
| 6 | `ValidadorDonacion`: reutiliza las reglas de `puntos` y de `Idempotency-Key` de `ValidadorCanje` (extráelas a un método común, **sin cambiar** su comportamiento ni sus mensajes) y valida `fundacion` | `Endpoints/ValidadorDonacion.cs` (y refactor de `ValidadorCanje.cs`) | Las 102 pruebas actuales siguen en verde **antes** de agregar las nuevas |
| 7 | Endpoint `DonacionesEndpoints.MapDonaciones()`, registrado en `Program.cs` dentro del grupo `socios` (para heredar `FiltroAutenticacion`). Copia la estructura de `RedencionesEndpoints.CanjearAsync`: validar → `BeginTransaction(deferred: false)` → idempotencia → saldo → insertar → commit → 201. **El hash del cuerpo debe incluir el tipo de operación**, para que la misma clave usada en un canje y en una donación responda 409 | `Endpoints/DonacionesEndpoints.cs`, `Program.cs` | DON-AC: 201, 400, 401/403, 422, idempotencia (misma clave → misma respuesta; clave de un canje usada en una donación → 409) |
| 8 | Concurrencia mixta | pruebas | 5 canjes + 5 donaciones de 1.000 simultáneos sobre un saldo de 5.500 → 5 aceptados, saldo 500 |
| 9 | Logs | pruebas | Amplía la prueba de API-AC-08 a las donaciones: el log usa `soc=#xxxx` y nunca el token ni el nombre |
| 10 | Casos espejo: crea `contrato/casos-validacion-donacion.json` y pruébalo en xUnit y en Vitest, igual que el archivo actual | `contrato/`, pruebas de ambos lados | — |
| 11 | Frontend: en `api.ts` agrega `donar()` reutilizando el manejo de timeout, errores e `Idempotency-Key`; en `esquema.ts`, el esquema de donación; crea `FormularioDonacion.tsx` y una confirmación **sin código**. Reutiliza `useCanje` como modelo (clave en `useRef`, `setQueryData` con el saldo devuelto) | `frontend/src/features/mis-puntos/` | Copias de UI_AC_02 a UI_AC_07 para la donación, incluido axe |
| 12 | README (cómo probar la donación), SPEC y DECISIONES | raíz, `docs/` | `npm test` en verde |

Haz un commit por fila, con el formato `feat(donaciones): … Refs: DON-AC-03, D-NN`.

## 4. Qué NO cambiar
- El **contrato** de `GET /puntos` y de `POST /redenciones` (campos, códigos y mensajes). Si los cambias, se rompe la pantalla actual y la prueba espejo.
- El **algoritmo FIFO y las reglas de borde** de `CalculadoraSaldo` (D-16). Si negocio decide algo distinto para las donaciones, va en una spec y una decisión nuevas, no como un ajuste silencioso.
- La transacción **`BEGIN IMMEDIATE`** (`BeginTransaction(deferred: false)`). Con una transacción diferida, la prueba de concurrencia falla y el saldo puede quedar negativo.
- El índice UNIQUE `(socio_id, idempotency_key)` y la regla "un 422 no consume la clave".
- `terminarSesion()` como **única** función de limpieza en el frontend (D-08), y la regla de no usar storage.
- Las reglas de logs (D-07). Si un log nuevo necesita un dato del socio, usa `Hashing.SocioCorto`.
- `contrato/casos-validacion.json` del canje: no edites sus casos para que pase tu cambio.

## 5. Lista de verificación final
- [ ] `npm test` en verde desde la raíz.
- [ ] Una donación resta puntos (no los suma) y consume primero el lote que vence antes.
- [ ] La misma `Idempotency-Key` no descuenta dos veces. Una clave de canje usada en una donación responde 409.
- [ ] Ningún log contiene token, nombre, cédula ni celular.
- [ ] axe sin violaciones en el formulario y en la confirmación de la donación.
- [ ] La SPEC y DECISIONES están actualizadas.
