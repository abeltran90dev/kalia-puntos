# Prueba técnica — Desarrollador de Software (Full-Stack) — DS-FS-20261215-ukdv

## 1. Antes de empezar

- Tienes 120 minutos desde que abres este documento. Registra en DECISIONES.md la hora de inicio, la hora en que terminaste la Parte 1 y la hora de fin.
- Lee todo el enunciado antes de empezar. Las tres partes son obligatorias.
- Tiempo sugerido: Parte 1 30 min · Parte 2 25 min · Parte 3 20 min · DECISIONES.md 12 min.
- Si el tiempo no alcanza, trabaja en este orden: Parte 1, Parte 2, Parte 3. Entrega lo que tengas y explica en DECISIONES.md qué faltó y cómo lo resolverías.
- No se espera: más de un corte vertical; diseño visual propio de alta fidelidad; despliegue en la nube; integración con proveedores reales de autenticación; más endpoints, pantallas o entidades de los indicados.
- Si algo es ambiguo, no preguntes: decide, documenta el supuesto en DECISIONES.md y sigue.
- Se valora la solución más adecuada para el contexto descrito: rendimiento, seguridad, mantenibilidad y buenas prácticas. Que funcione no basta.

## 2. Contexto de negocio

Brújula Lealtad, agencia de marketing relacional de Bogotá, opera la fidelización de 9 cadenas. Para Kalia Moda (46 tiendas, 310.000 socios) opera Kalia Puntos: cada compra acumula puntos que los socios canjean por bonos de compra en la web o en las tabletas de las tiendas.

El 40 % de los canjes se hace en esas tabletas, que los socios comparten y que usan el Wi-Fi de cada tienda. Si la pantalla tarda, el socio o el asesor vuelve a presionar Canjear.

Unos 27.900 socios (el 9 %, de los niveles Oro y Platino) tienen más de 50 movimientos en los últimos 12 meses y hacen el 60 % de los canjes.

En el trimestre, Kalia recibió 640 quejas por puntos vencidos que los socios no esperaban perder, y la Superintendencia de Industria y Comercio le pidió explicar cómo calcula el saldo.

El 27 de noviembre, Black Friday, el portal actual (versión 1.4.2) mostró saldos que la caja no aceptaba y a algunos socios les descontó un canje dos veces.

## 3. Objetivo

Construir un corte vertical del nuevo módulo de puntos: el servicio y la pantalla Mis puntos con el canje por bonos. Será la base para las otras 8 cadenas y otra persona del equipo debe poder extenderlo.

## 4. Datos iniciales y glosario

Estos son los únicos insumos de la prueba. No necesitas buscar información externa.

### 4.1 Datos de ejemplo

Socios de Kalia para cargar al iniciar el servicio:

| id | nombre | cédula | celular | nivel | token de sesión |
|---|---|---|---|---|---|
| s-2001 | Valentina Rojas Cárdenas | 1020456789 | 3112345678 | Oro | ses_8Hk2Lm4Qp7Rt9Vx1Nb6c |
| s-2002 | Julián Pardo Mejía | 79845112 | 3209876543 | Clásico | ses_3Df6Gh8Jk1Lz5Xc7Wq2e |
| s-2003 | Paola Suárez Ríos | 52987334 | 3015557788 | Plata | ses_9Mn2Bv4Cx6Za8Sd0Pf5r |

Movimientos de esos socios. Las fechas son relativas al momento de la carga. Las acumulaciones vienen de compras y los canjes, del sistema actual.

| socio | tipo | puntos | fecha | origen |
|---|---|---|---|---|
| s-2001 | acumulación | 2.000 | hace 425 días | compra en T-012 |
| s-2001 | acumulación | 3.000 | hace 355 días | compra en T-012 |
| s-2001 | canje | 1.500 | hace 335 días | T-012 |
| s-2001 | acumulación | 4.500 | hace 60 días | compra web |
| s-2001 | canje | 2.000 | hace 30 días | web |
| s-2002 | acumulación | 800 | hace 100 días | compra en T-031 |
| s-2003 | acumulación | 1.200 | hace 370 días | compra en T-007 |
| s-2003 | acumulación | 2.500 | hace 20 días | compra web |

Registros del 27 de noviembre, tal como quedaron en el agregador. En los registros, soc es un resumen del identificador del socio, no el identificador. La versión 1.4.2 del portal consulta GET /api/v1/socios/{id}/movimientos, que no hace parte del contrato nuevo.

```text
2026-11-27 00:00:04 [job-vencimientos] inicio acumulaciones_evaluadas=1204331
2026-11-27 00:07:52 [job-vencimientos] fin acumulaciones_vencidas=41210 puntos_vencidos=18904500 errores=0
2026-11-27 07:40:12 [deploy] portal-web version=1.4.2 cambios="banner black friday y estilos"
2026-11-27 07:55:10 [deploy] api-puntos version=3.8.0 cambios="indice movimientos (socio_id, fecha)"
2026-11-27 09:00:00 [campanas] envio_iniciado campana=black-friday-2026 canales=push,correo destinatarios=310000
2026-11-27 09:12:31 [gateway] GET /api/v1/socios/{id}/movimientos?pagina=1&limite=50 200 48ms soc=#4e1a total=12 items=12
2026-11-27 09:12:32 [web-rum] vista=mis_puntos version=1.4.2 soc=#4e1a saldo_mostrado=3200
2026-11-27 09:13:05 [gateway] POST /api/v1/socios/{id}/redenciones 201 95ms soc=#4e1a puntos=3000 tienda=web
2026-11-27 09:20:44 [gateway] GET /api/v1/socios/{id}/movimientos?pagina=1&limite=50 200 51ms soc=#91c3 total=143 items=50
2026-11-27 09:20:45 [web-rum] vista=mis_puntos version=1.4.2 soc=#91c3 saldo_mostrado=21700
2026-11-27 09:21:10 [gateway] POST /api/v1/socios/{id}/redenciones 422 22ms soc=#91c3 puntos=20000 tienda=T-031
2026-11-27 09:21:10 [api] redencion_rechazada soc=#91c3 solicitados=20000 disponibles=8650 motivo=saldo_insuficiente
2026-11-27 09:21:11 [web-rum] error_mostrado="No pudimos completar el canje. Intenta más tarde" soc=#91c3
2026-11-27 09:24:02 [api] db_pool activos=9/30 p95_consulta_ms=18
2026-11-27 09:31:17 [gateway] GET /api/v1/socios/{id}/movimientos?pagina=1&limite=50 200 47ms soc=#07bd total=48 items=48
2026-11-27 09:31:18 [web-rum] vista=mis_puntos version=1.4.2 soc=#07bd saldo_mostrado=6500
2026-11-27 09:38:40 [gateway] GET /api/v1/socios/{id}/movimientos?pagina=1&limite=50 200 55ms soc=#c8f0 total=61 items=50
2026-11-27 09:38:41 [web-rum] vista=mis_puntos version=1.4.2 soc=#c8f0 saldo_mostrado=-1500
2026-11-27 09:38:41 [web-rum] error_consola="TypeError: Cannot read properties of undefined (reading 'vence_en')" soc=#c8f0
2026-11-27 09:45:00 [cdn] portal-web cache_hit=97% p95_ttfb_ms=140
2026-11-27 09:52:30 [gateway] GET /api/v1/socios/{id}/movimientos?pagina=1&limite=50 200 52ms soc=#5a77 total=37 items=37
2026-11-27 09:52:31 [web-rum] vista=mis_puntos version=1.4.2 soc=#5a77 saldo_mostrado=12000 tienda=T-031
2026-11-27 09:52:40 [web-rum] evento=canje_enviado soc=#5a77 puntos=5000 tienda=T-031
2026-11-27 09:52:45 [web-rum] evento=timeout_cliente espera_ms=5000 soc=#5a77 tienda=T-031
2026-11-27 09:52:48 [gateway] POST /api/v1/socios/{id}/redenciones 201 7820ms soc=#5a77 puntos=5000 tienda=T-031
2026-11-27 09:52:51 [gateway] POST /api/v1/socios/{id}/redenciones 201 104ms soc=#5a77 puntos=5000 tienda=T-031
2026-11-27 09:52:51 [api] bono_emitido soc=#5a77 tienda=T-031 bonos_socio_hoy=2 saldo_resultante=2000
2026-11-27 11:00:00 [caja] canjes_ultima_hora=5140 rechazados=1312 motivo=saldo_insuficiente
2026-11-27 12:40:00 [soporte] tickets_abiertos motivo="los puntos de la pantalla no coinciden con caja" total=212
2026-11-27 12:41:00 [soporte] tickets_abiertos motivo="me descontaron dos veces el canje" total=9
```

### 4.2 Contrato de API o sistema bajo prueba

Todas las solicitudes llevan el encabezado Authorization: Bearer {token}. El token de sesión identifica a un socio; los de ejemplo están en la sección 4.1 y emitirlos no hace parte de la prueba. Si tu diseño necesita un campo o un encabezado que el contrato no tiene, agrégalo y regístralo en DECISIONES.md.

GET /api/v1/socios/{id}/puntos

- 200: { socio: { nombre, nivel }, saldo_disponible, proximo_vencimiento: { puntos, fecha } }
  - saldo_disponible: puntos que el socio puede canjear hoy.
  - proximo_vencimiento: puntos del saldo disponible que vencerán primero y la fecha en que vencen; null si el saldo es 0.
- 401: falta el token o no es válido. 403: el token es de otro socio. 404: el socio no existe.

POST /api/v1/socios/{id}/redenciones

- Cuerpo: { puntos, tienda }
  - puntos: puntos a canjear, en múltiplos de 500 y mínimo 1.000.
  - tienda: código de la tienda donde se usará el bono (T-001 a T-046) o web.
- 201: { codigo_bono, valor_bono, puntos_canjeados, saldo_disponible, emitido_en }
- 400: { errores: [ { campo, mensaje } ] }. 422: { codigo: saldo_insuficiente, mensaje }. 401, 403 y 404: igual que en el GET.

Los errores llevan el cuerpo { codigo, mensaje }, sin detalles internos.

### 4.3 Glosario del dominio

- Socio: persona inscrita en Kalia Puntos. Es titular de sus datos personales (Ley 1581 de 2012).
- Nivel: Clásico, Plata, Oro o Platino, según las compras del año. No cambia las reglas de esta prueba.
- Movimiento: registro de una acumulación o de un canje de puntos de un socio.
- Acumulación: puntos que genera una compra, 1 por cada $1.000. Cada acumulación vence 12 meses después de la compra que la generó; los puntos de esa acumulación que no se hayan canjeado para entonces se pierden.
- Saldo disponible: puntos de acumulaciones vigentes que todavía no se han canjeado.
- Canje: cambio de puntos por un bono. Consume primero los puntos de las acumulaciones que vencen antes. Cada canje descuenta los puntos una sola vez y emite un solo bono.
- Bono: código único de 10 caracteres con un valor en pesos (1 punto = $10) que se usa una vez, en caja o en la web. Quien tenga el código puede usarlo.
- Tableta de tienda: dispositivo de la tienda en el que cualquier socio consulta y canjea sus puntos.
- Asesor: empleado de la tienda que acompaña al socio en la tableta o en la caja.


## 5. Lo que debes resolver

### 5.1 Parte 1: Corte vertical: API y persistencia (30 min)

Construir desde cero los 2 endpoints y las 2 entidades descritos, con sus reglas de negocio y pruebas.

Contrato en la sección 4.2; entidades: el socio y su movimiento de puntos. Reglas:

- Un canje no puede superar el saldo disponible del socio.
- Cada canje emite un bono como el que describe la sección 4.3.
- Un socio puede canjear a la vez desde la web y desde una tableta; su saldo nunca puede quedar negativo.
- Las acumulaciones las registra otro proceso, no este servicio.

Carga los datos de 4.1 al iniciar. La persistencia es libre.

Entregables de esta parte: código del servidor, pruebas del servidor, README.md.

### 5.2 Parte 2: Corte vertical: interfaz (25 min)

Construir la pantalla y el formulario que consumen tu API, con validación coherente en cliente y servidor, accesibilidad WCAG 2.2 AA y protección de los datos sensibles en ambas capas.

La pantalla Mis puntos es la misma en la web y en las tabletas, y se abre con el token de sesión del socio (simúlalo con los de 4.1). Muestra nombre, nivel, saldo disponible y próximo vencimiento. Su formulario canjea puntos por un bono (puntos y tienda donde se usará, o web) y muestra el código y el valor del bono. Incluye estados de carga, error, saldo insuficiente y confirmación, y una acción para terminar.

Entregables de esta parte: código del cliente, pruebas del cliente.

### 5.3 Parte 3: Incidente, riesgos y extensión (20 min)

Analizar el incidente descrito, que cruza cliente y servidor, registrar los riesgos técnicos y dejar una guía para que un desarrollador junior extienda el corte.

El incidente son las 30 líneas del final de la sección 4.1. No hay otros registros ni el código de la versión 1.4.2.

- INCIDENTE.md: cronología, hipótesis descartadas con su línea, causa raíz y su capa, impacto, remediación y cómo tu corte evita que se repita.
- RIESGOS.md: riesgos de tu corte y de llevarlo a otras cadenas, con probabilidad, impacto y mitigación.
- GUIA-EXTENSION.md: cómo alguien recién llegado agrega un canje por donación (sin bono) sin romper lo existente: archivos, orden, pruebas y qué no cambiar.

Entregables de esta parte: INCIDENTE.md, RIESGOS.md, GUIA-EXTENSION.md.


## 6. Requisitos no funcionales y restricciones

- Rendimiento: con 50 solicitudes concurrentes, p95 del GET ≤ 200 ms y del POST ≤ 300 ms.
- Picos de hasta 1.200 canjes por minuto en campañas.
- Red de las tiendas: latencias de hasta 6 s en horas pico y cortes de hasta 15 s; el gateway corta a los 10 s las solicitudes sin respuesta.
- WCAG 2.2 AA; Chrome, Edge y Firefox; pantallas desde 360 px.
- Ley 1581 de 2012: nombre, cédula, celular e historial de compras son datos personales; cada respuesta entrega solo lo necesario.
- Tabletas compartidas: al terminar o tras 2 minutos sin uso, no queda en el dispositivo nada del socio (sesión, saldo ni bono).
- Sin tokens, códigos de bono ni datos personales en los registros, y sin scripts de terceros en la pantalla.

## 7. Verificación y calidad

Tu entrega debe incluir pruebas automatizadas que se ejecuten con un solo comando documentado en el README, y al menos una verificación no funcional: una medición de rendimiento del endpoint más exigido y una revisión automática de accesibilidad de la pantalla. Indica en DECISIONES.md qué probaste, qué no y por qué.

## 8. Registro de decisiones

DECISIONES.md es obligatorio y se evalúa tanto como la solución. Registra cada decisión que tomes, no solo las grandes: tecnología, arquitectura, patrones, diseño, datos, seguridad, rendimiento, pruebas y lo que decidiste no hacer. Para cada una explica qué alternativas consideraste y por qué elegiste la tuya en este contexto. En la sustentación tendrás que defender cada decisión registrada.

```markdown
# Registro de decisiones — DS-FS-20261215-ukdv
Inicio: <hora> · Fin de la Parte 1: <hora> · Fin: <hora>

## Supuestos
| # | Supuesto | Por qué lo asumí | Qué cambiaría si es falso |
|---|---|---|---|

## Decisiones
### D-01 <Título corto>
- **Tema:** stack | arquitectura | patrón | diseño | datos | seguridad | rendimiento | pruebas | operación | proceso | otro
- **Contexto:** qué problema o restricción obliga a decidir.
- **Alternativas consideradas:** al menos dos, con pros y contras en este contexto.
- **Decisión:** qué elegí.
- **Por qué:** la razón determinante, con datos del enunciado si aplica.
- **Consecuencias y trade-offs:** qué gano, qué sacrifico, qué deuda acepto.
- **Dónde se ve:** archivo, componente, commit o artefacto.

(Una entrada por cada decisión: no solo las grandes. Incluye lo que decidiste no hacer.)

## Lo que dejé fuera y por qué

## Si tuviera más tiempo
```

## 9. Uso de IA

Puedes usar asistentes de IA durante la prueba. No necesitas entregar tus conversaciones con la IA.
Ten presente que la evaluación no termina con la entrega. En una sustentación de 30 minutos, sin asistencia de IA, tendrás que:
- explicar tu solución de memoria y recorrerla sin ayuda;
- defender cada decisión de DECISIONES.md y las alternativas que descartaste;
- adaptar tu solución en vivo a un cambio que se te planteará;
- responder por cualquier parte de lo que entregaste.

Lo que no puedas explicar o defender en la sustentación no cuenta como evidencia, aunque esté en la entrega. Usa la IA como apoyo, pero toma tú cada decisión y asegúrate de entender todo lo que entregas.

## 10. Criterio de completitud

Tu prueba está completa cuando se cumple todo lo siguiente:
- Parte 1: Los endpoints responden según las reglas de negocio y sus pruebas pasan con un solo comando.
- Parte 2: La pantalla y el formulario funcionan contra tu API, la validación es coherente en ambas capas y las pruebas pasan.
- Parte 3: INCIDENTE.md ubica la causa raíz en la capa correcta con evidencia y GUIA-EXTENSION.md permite extender el corte sin ayuda.
- DECISIONES.md registra cada decisión con sus alternativas y las tres horas.

Una parte incompleta se evalúa por lo que muestra; lo que no alcanzaste a hacer se explorará en la sustentación.

## 11. Entrega

Entrega un repositorio Git con commits pequeños y descriptivos (la historia de commits se revisa) y un README con los comandos para instalar, ejecutar y probar.

Archivos obligatorios:
- `README.md`
- `DECISIONES.md`
- `INCIDENTE.md`
- `RIESGOS.md`
- `GUIA-EXTENSION.md`
