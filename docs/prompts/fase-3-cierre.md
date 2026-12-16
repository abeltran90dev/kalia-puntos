# Fase 3 — Cierre y verificación (máx. 15 min)

Lee `CLAUDE.md`. No cambies lógica de negocio salvo para corregir un fallo que encuentres, y si lo haces, avísame.

1. **Rendimiento con un historial realista (RIESGOS R-02, NFR-02):**
   - Agrega al script `perf` una variante que use un socio sintético de 150 movimientos. Créalo **solo** en una BD temporal de medición (variable `Datos__RutaBd`) y nunca en la semilla del enunciado.
   - Mide el GET con 50 conexiones durante 20 s.
   - Mide el POST con 50 conexiones y una `Idempotency-Key` distinta por solicitud (un saldo grande para que no todo sea 422).
   - Guarda las salidas en `docs/perf/` y resume en el README el p97.5 de cada medición frente a las metas (GET ≤ 200 ms, POST ≤ 300 ms).
2. **Auditoría de entregables contra `docs/ENUNCIADO.md`** (secciones 5, 6, 7, 10 y 11): devuélveme una tabla requisito → dónde se cumple → OK/FALTA. Comprueba en particular:
   - Las referencias de línea `L59`–`L88` de `INCIDENTE.md` coinciden con `docs/ENUNCIADO.md`.
   - Las rutas de archivos citadas en `GUIA-EXTENSION.md` y en `DECISIONES.md` existen.
   - El README tiene instalar, ejecutar, probar, medir y las verificaciones manuales P2.
3. Corre `npm test` y `npx oxlint` en `frontend/`.
4. Commits:
   - `docs: incidente, riesgos y guía de extensión`
   - `docs(decisiones): D-09 a D-12 y D-19 a D-23`
   - `perf: medición con historial de 150 movimientos y POST`
   Luego haz push.

Respóndeme con: la tabla de auditoría, las mediciones, la salida de `npm test` y lo que haya quedado en FALTA.
