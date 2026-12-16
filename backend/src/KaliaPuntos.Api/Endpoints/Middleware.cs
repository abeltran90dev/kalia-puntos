using System.Diagnostics;
using KaliaPuntos.Api.Dominio;
using Microsoft.AspNetCore.Diagnostics;

namespace KaliaPuntos.Api.Endpoints;

public static class Middleware
{
    /// <summary><c>Cache-Control: no-store</c> en todas las respuestas, también en las de error.</summary>
    public static IApplicationBuilder UseSinCache(this IApplicationBuilder app) =>
        app.Use(async (http, siguiente) =>
        {
            http.Response.OnStarting(() =>
            {
                http.Response.Headers.CacheControl = "no-store";
                return Task.CompletedTask;
            });
            await siguiente(http);
        });

    /// <summary>
    /// Una línea por solicitud con la plantilla de ruta (nunca la ruta real, que trae el id),
    /// el estado, el tiempo y el socio resumido como <c>soc=#xxxx</c> (D-07).
    /// </summary>
    public static IApplicationBuilder UseRegistroSolicitudes(this IApplicationBuilder app)
    {
        var log = app.ApplicationServices.GetRequiredService<ILoggerFactory>().CreateLogger("KaliaPuntos.Solicitudes");
        return app.Use(async (http, siguiente) =>
        {
            var inicio = Stopwatch.GetTimestamp();
            try
            {
                await siguiente(http);
            }
            finally
            {
                var ruta = (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(sin ruta)";
                log.LogInformation("{Metodo} {Ruta} {Estado} {Ms}ms soc={Soc}",
                    http.Request.Method, ruta, http.Response.StatusCode,
                    (int)Stopwatch.GetElapsedTime(inicio).TotalMilliseconds,
                    Hashing.SocioCorto(http.Request.RouteValues["id"] as string));
            }
        });
    }

    /// <summary>Handler global: 500 con <c>{ codigo, mensaje }</c>, sin stack trace ni detalles internos.</summary>
    public static IApplicationBuilder UseErroresJson(this IApplicationBuilder app)
    {
        app.UseExceptionHandler(manejador => manejador.Run(async http =>
        {
            var tipo = http.Features.Get<IExceptionHandlerFeature>()?.Error.GetType().Name ?? "desconocido";
            http.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("KaliaPuntos.Errores")
                .LogError("error_no_controlado tipo={Tipo}", tipo);

            var (codigo, mensaje) = Errores.PorEstado(StatusCodes.Status500InternalServerError);
            http.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await http.Response.WriteAsJsonAsync(new { codigo, mensaje });
        }));

        // Rutas inexistentes, 405, etc.: también con { codigo, mensaje }.
        app.UseStatusCodePages(async contexto =>
        {
            var (codigo, mensaje) = Errores.PorEstado(contexto.HttpContext.Response.StatusCode);
            await contexto.HttpContext.Response.WriteAsJsonAsync(new { codigo, mensaje });
        });

        return app;
    }
}
