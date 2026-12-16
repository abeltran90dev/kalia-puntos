using KaliaPuntos.Api.Datos;
using KaliaPuntos.Api.Dominio;
using Microsoft.Data.Sqlite;

namespace KaliaPuntos.Api.Endpoints;

public sealed record CanjeRespuesta(
    string CodigoBono, long ValorBono, int PuntosCanjeados, int SaldoDisponible, DateTimeOffset EmitidoEn);

public static class RedencionesEndpoints
{
    private const int TamanoMaximoCuerpo = 4 * 1024;
    private const int IntentosCodigo = 3;

    public static RouteGroupBuilder MapRedenciones(this RouteGroupBuilder grupo)
    {
        grupo.MapPost("/redenciones", CanjearAsync);
        return grupo;
    }

    private static async Task<IResult> CanjearAsync(
        HttpContext http, FabricaConexiones fabrica, ColaEscritura cola, TimeProvider reloj, ILoggerFactory logs)
    {
        var log = logs.CreateLogger("KaliaPuntos.Redenciones");
        var socio = FiltroAutenticacion.SocioDe(http);
        var soc = Hashing.SocioCorto(socio.Id);
        var ct = http.RequestAborted;

        // 1. Validar (400).
        var cuerpo = await LeerCuerpoAsync(http.Request, ct);
        var (solicitud, errores) = ValidadorCanje.Validar(cuerpo, http.Request.Headers["Idempotency-Key"].FirstOrDefault());
        if (solicitud is null)
        {
            log.LogInformation("canje_invalido soc={Soc} campos={Campos}", soc, string.Join(",", errores.Select(e => e.Campo)));
            return Errores.Validacion(errores);
        }

        // 2. Turno FIFO en memoria y transacción de escritura: BEGIN IMMEDIATE serializa los canjes (D-02).
        using var turno = await cola.EntrarAsync(ct);
        await using var conexion = await fabrica.AbrirAsync(ct);
        using var tx = conexion.BeginTransaction(deferred: false);
        var ahora = reloj.GetUtcNow();

        // 3. Idempotencia (D-04): la clave ya usada devuelve la misma respuesta o 409 si cambió el cuerpo.
        var previo = await RepositorioPuntos.BuscarCanjePorClaveAsync(conexion, tx, socio.Id, solicitud.IdempotencyKey);
        if (previo is not null)
        {
            if (!string.Equals(previo.RequestHash, solicitud.HashCuerpo, StringComparison.Ordinal))
            {
                log.LogWarning("idempotencia_conflicto soc={Soc}", soc);
                return Errores.Respuesta(StatusCodes.Status409Conflict, "idempotencia_conflicto",
                    "Esta solicitud de canje ya se usó con otros datos. Inicia un canje nuevo.");
            }

            log.LogInformation("canje_repetido soc={Soc} puntos={Puntos}", soc, previo.Puntos);
            return Results.Json(await ReconstruirRespuestaAsync(conexion, tx, socio.Id, previo),
                statusCode: StatusCodes.Status201Created);
        }

        // 4. Saldo calculado dentro de la transacción: si no alcanza, 422 sin escribir nada.
        var movimientos = await RepositorioPuntos.CargarMovimientosAsync(conexion, tx, socio.Id);
        var saldo = CalculadoraSaldo.Calcular(movimientos, ahora).SaldoDisponible;
        if (solicitud.Puntos > saldo)
        {
            log.LogInformation("canje_rechazado soc={Soc} solicitados={Solicitados} disponibles={Disponibles} motivo=saldo_insuficiente",
                soc, solicitud.Puntos, saldo);
            return Errores.Respuesta(StatusCodes.Status422UnprocessableEntity, "saldo_insuficiente",
                $"No tienes puntos suficientes. Tu saldo disponible es {saldo.ToString("N0", Formato.Colombia)} puntos.");
        }

        // 5. Insertar el canje con su bono (R6).
        var valor = GeneradorBono.Valor(solicitud.Puntos);
        var (id, codigo) = await InsertarConCodigoUnicoAsync(conexion, tx, socio.Id, solicitud, ahora, valor);

        movimientos.Add(new Movimiento(id, TipoMovimiento.Canje, solicitud.Puntos, ahora));
        var saldoFinal = CalculadoraSaldo.Calcular(movimientos, ahora).SaldoDisponible;
        tx.Commit();

        log.LogInformation("canje_emitido soc={Soc} puntos={Puntos} tienda={Tienda} saldo_resultante={Saldo}",
            soc, solicitud.Puntos, solicitud.Tienda, saldoFinal);

        // 6. 201.
        return Results.Json(new CanjeRespuesta(codigo, valor, solicitud.Puntos, saldoFinal, ahora),
            statusCode: StatusCodes.Status201Created);
    }

    /// <summary>
    /// Reconstruye la respuesta original sin guardarla aparte: el saldo de entonces es el que da la
    /// calculadora con los movimientos hasta ese canje (id ≤ previo.Id) y su misma fecha.
    /// </summary>
    private static async Task<CanjeRespuesta> ReconstruirRespuestaAsync(
        SqliteConnection conexion, SqliteTransaction tx, string socioId, FilaCanje previo)
    {
        var emitido = FormatoFecha.DesdeTexto(previo.Fecha);
        var hastaEntonces = await RepositorioPuntos.CargarMovimientosAsync(conexion, tx, socioId, previo.Id);
        var saldoEntonces = CalculadoraSaldo.Calcular(hastaEntonces, emitido).SaldoDisponible;
        return new CanjeRespuesta(previo.CodigoBono, previo.ValorBono, checked((int)previo.Puntos), saldoEntonces, emitido);
    }

    private static async Task<(long Id, string Codigo)> InsertarConCodigoUnicoAsync(
        SqliteConnection conexion, SqliteTransaction tx, string socioId, SolicitudCanje s, DateTimeOffset ahora, long valor)
    {
        for (var intento = 1; ; intento++)
        {
            var codigo = GeneradorBono.NuevoCodigo();
            try
            {
                var id = await RepositorioPuntos.InsertarCanjeAsync(
                    conexion, tx, socioId, s.Puntos, ahora, s.Tienda, codigo, valor, s.IdempotencyKey, s.HashCuerpo);
                return (id, codigo);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19 && ex.Message.Contains("codigo_bono") && intento < IntentosCodigo)
            {
                // Colisión de código (probabilidad ~n/2^50): se genera otro dentro de la misma transacción.
            }
        }
    }

    private static async Task<string> LeerCuerpoAsync(HttpRequest request, CancellationToken ct)
    {
        if (request.ContentLength > TamanoMaximoCuerpo) return "";
        using var lector = new StreamReader(request.Body);
        var buffer = new char[TamanoMaximoCuerpo + 1];
        var leidos = await lector.ReadBlockAsync(buffer.AsMemory(), ct);
        return leidos > TamanoMaximoCuerpo ? "" : new string(buffer, 0, leidos);
    }
}
