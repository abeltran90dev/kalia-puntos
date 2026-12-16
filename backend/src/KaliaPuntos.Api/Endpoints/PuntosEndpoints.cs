using KaliaPuntos.Api.Datos;
using KaliaPuntos.Api.Dominio;

namespace KaliaPuntos.Api.Endpoints;

public sealed record SocioRespuesta(string Nombre, string Nivel);

public sealed record ProximoVencimientoRespuesta(int Puntos, DateTimeOffset Fecha);

/// <summary>Contrato del GET: solo socio{nombre,nivel}, saldo_disponible y proximo_vencimiento.</summary>
public sealed record PuntosRespuesta(SocioRespuesta Socio, int SaldoDisponible, ProximoVencimientoRespuesta? ProximoVencimiento);

public static class PuntosEndpoints
{
    public static RouteGroupBuilder MapPuntos(this RouteGroupBuilder grupo)
    {
        grupo.MapGet("/puntos", ObtenerAsync);
        return grupo;
    }

    private static async Task<IResult> ObtenerAsync(HttpContext http, FabricaConexiones fabrica, TimeProvider reloj)
    {
        var socio = FiltroAutenticacion.SocioDe(http);

        await using var conexion = await fabrica.AbrirAsync(http.RequestAborted);
        var movimientos = await RepositorioPuntos.CargarMovimientosAsync(conexion, null, socio.Id);
        var estado = CalculadoraSaldo.Calcular(movimientos, reloj.GetUtcNow());

        return Results.Ok(new PuntosRespuesta(
            new SocioRespuesta(socio.Nombre, socio.Nivel),
            estado.SaldoDisponible,
            estado.ProximoVencimiento is { } p ? new ProximoVencimientoRespuesta(p.Puntos, p.Fecha) : null));
    }
}
