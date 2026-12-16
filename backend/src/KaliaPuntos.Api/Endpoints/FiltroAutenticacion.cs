using KaliaPuntos.Api.Datos;
using KaliaPuntos.Api.Dominio;

namespace KaliaPuntos.Api.Endpoints;

/// <summary>
/// Lee <c>Authorization: Bearer</c>, busca el socio por el SHA-256 del token y lo deja en el contexto.
/// 401 si falta o no existe; 403 si el token es de otro socio, exista o no el id pedido (D-06, S-04).
/// El token nunca se loguea ni se compara en claro.
/// </summary>
public sealed class FiltroAutenticacion(FabricaConexiones fabrica, ILogger<FiltroAutenticacion> log) : IEndpointFilter
{
    private const string ClaveSocio = "kalia.socio";
    private const int LongitudMaximaToken = 256;

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate siguiente)
    {
        var http = contexto.HttpContext;
        var idRuta = http.Request.RouteValues["id"] as string;
        var token = LeerToken(http.Request.Headers.Authorization.ToString());

        Socio? socio = null;
        if (token is not null)
        {
            await using var conexion = await fabrica.AbrirAsync(http.RequestAborted);
            socio = await RepositorioPuntos.BuscarSocioPorTokenHashAsync(conexion, Hashing.Sha256Hex(token));
        }

        if (socio is null)
        {
            log.LogInformation("auth_rechazada estado=401 soc={Soc}", Hashing.SocioCorto(idRuta));
            http.Response.Headers.WWWAuthenticate = "Bearer";
            return Errores.NoAutenticado();
        }

        if (!string.Equals(socio.Id, idRuta, StringComparison.Ordinal))
        {
            log.LogWarning("auth_rechazada estado=403 soc={Soc} soc_token={SocToken}",
                Hashing.SocioCorto(idRuta), Hashing.SocioCorto(socio.Id));
            return Errores.Prohibido();
        }

        http.Items[ClaveSocio] = socio;
        return await siguiente(contexto);
    }

    private static string? LeerToken(string encabezado)
    {
        const string esquema = "Bearer ";
        if (!encabezado.StartsWith(esquema, StringComparison.OrdinalIgnoreCase)) return null;
        var token = encabezado[esquema.Length..].Trim();
        return token.Length is > 0 and <= LongitudMaximaToken ? token : null;
    }

    /// <summary>Socio autenticado por el filtro. Solo válido dentro del grupo protegido.</summary>
    public static Socio SocioDe(HttpContext http) =>
        http.Items[ClaveSocio] as Socio ?? throw new InvalidOperationException("Endpoint sin FiltroAutenticacion.");
}
