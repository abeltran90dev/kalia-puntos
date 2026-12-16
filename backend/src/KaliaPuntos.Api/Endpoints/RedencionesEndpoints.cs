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
        HttpContext http, FabricaConexiones fabrica, TimeProvider reloj, ILoggerFactory logs)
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

        // 2. Transacción de escritura: BEGIN IMMEDIATE serializa los canjes (D-02).
        await using var conexion = await fabrica.AbrirAsync(ct);
        using var tx = conexion.BeginTransaction(deferred: false);
        var ahora = reloj.GetUtcNow();

        // 4. Saldo calculado dentro de la transacción.
        var movimientos = await RepositorioPuntos.CargarMovimientosAsync(conexion, tx, socio.Id);
        var saldo = CalculadoraSaldo.Calcular(movimientos, ahora).SaldoDisponible;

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
