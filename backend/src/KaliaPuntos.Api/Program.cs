using System.Text.Json;
using KaliaPuntos.Api.Datos;
using KaliaPuntos.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddSingleton<ColaEscritura>();
builder.Services.AddSingleton(sp =>
    new FabricaConexiones(sp.GetRequiredService<IConfiguration>()["Datos:RutaBd"] ?? "kalia-puntos.db"));
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);

var app = builder.Build();

// Esquema y semilla (API-AC-09) antes de aceptar solicitudes.
{
    var fabrica = app.Services.GetRequiredService<FabricaConexiones>();
    var reloj = app.Services.GetRequiredService<TimeProvider>();
    await using var conexion = await fabrica.AbrirAsync();
    await Esquema.CrearAsync(conexion);
    if (await Semilla.CargarSiVaciaAsync(conexion, reloj.GetUtcNow()))
        app.Logger.LogInformation("semilla_cargada socios=3 movimientos=8");
}

app.UseSinCache();
app.UseRegistroSolicitudes();
app.UseErroresJson();

var socios = app.MapGroup("/api/v1/socios/{id}")
    .AddEndpointFilter<FiltroAutenticacion>();
socios.MapPuntos();
socios.MapRedenciones();

app.Run();

// Expuesto para WebApplicationFactory en las pruebas.
public partial class Program;
