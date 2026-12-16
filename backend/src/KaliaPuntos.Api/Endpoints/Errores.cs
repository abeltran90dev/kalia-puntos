namespace KaliaPuntos.Api.Endpoints;

public sealed record ErrorCampo(string Campo, string Mensaje);

/// <summary>Todas las respuestas de error tienen la forma <c>{ codigo, mensaje }</c> (400 además <c>errores[]</c>).</summary>
public static class Errores
{
    public static IResult Respuesta(int estado, string codigo, string mensaje) =>
        Results.Json(new { codigo, mensaje }, statusCode: estado);

    public static IResult Validacion(IReadOnlyList<ErrorCampo> errores) =>
        Results.Json(
            new { codigo = "validacion", mensaje = "Revisa los datos del canje.", errores },
            statusCode: StatusCodes.Status400BadRequest);

    public static IResult NoAutenticado() =>
        Respuesta(StatusCodes.Status401Unauthorized, "no_autenticado", "Tu sesión no es válida. Vuelve a iniciarla.");

    public static IResult Prohibido() =>
        Respuesta(StatusCodes.Status403Forbidden, "prohibido", "No tienes permiso para consultar este socio.");

    /// <summary>Código y mensaje genéricos por estado HTTP (rutas inexistentes, 405, 500...).</summary>
    public static (string Codigo, string Mensaje) PorEstado(int estado) => estado switch
    {
        StatusCodes.Status404NotFound => ("no_encontrado", "El recurso solicitado no existe."),
        StatusCodes.Status405MethodNotAllowed => ("metodo_no_permitido", "Método no permitido para este recurso."),
        StatusCodes.Status415UnsupportedMediaType => ("tipo_no_soportado", "El cuerpo debe enviarse como JSON."),
        >= 500 => ("error_interno", "Ocurrió un error inesperado. Intenta de nuevo en unos segundos."),
        _ => ("error", "No pudimos procesar la solicitud."),
    };
}
