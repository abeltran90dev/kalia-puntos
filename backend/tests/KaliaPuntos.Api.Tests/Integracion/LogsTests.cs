using KaliaPuntos.Api.Dominio;
using KaliaPuntos.Api.Tests.Infraestructura;
using static KaliaPuntos.Api.Tests.Infraestructura.DatosSemilla;

namespace KaliaPuntos.Api.Tests.Integracion;

public sealed class LogsTests : IDisposable
{
    private readonly FabricaApi _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task API_AC_08_logs_sin_token_codigo_bono_nombre_cedula_ni_celular()
    {
        var cliente = _api.Cliente(TokenS2001);

        await cliente.GetAsync(RutaPuntosS2001);
        var canje = await cliente.CanjearAsync(1500, "T-031", "clave-log");
        using var json = await canje.JsonAsync();
        var codigoBono = json.RootElement.GetProperty("codigo_bono").GetString()!;
        await cliente.CanjearAsync(1500, "T-031", "clave-log");      // repetido
        await cliente.CanjearAsync(2000, "T-031", "clave-log");      // 409
        await cliente.CanjearAsync(90000, "web");                     // 422
        await cliente.CanjearCrudoAsync("{}", null);                  // 400
        await _api.Cliente("ses_token_falso").GetAsync(RutaPuntosS2001);       // 401
        await _api.Cliente(TokenS2002).GetAsync(RutaPuntosS2001);              // 403

        var logs = _api.Logs.Todo;

        Assert.NotEmpty(_api.Logs.Entradas);
        foreach (var sensible in DatosSensiblesS2001.Append(codigoBono).Append(TokenS2002).Append("ses_token_falso"))
            Assert.DoesNotContain(sensible, logs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Julián", logs);
        Assert.DoesNotContain("clave-log", logs);
    }

    [Fact]
    public async Task API_AC_08_los_logs_identifican_al_socio_solo_con_hash_corto()
    {
        var cliente = _api.Cliente(TokenS2001);

        await cliente.GetAsync(RutaPuntosS2001);
        await cliente.CanjearAsync(1000, "web");

        var logs = _api.Logs.Todo;
        var hash = Hashing.SocioCorto("s-2001");
        Assert.Matches("^#[0-9a-f]{4}$", hash);
        Assert.Contains($"soc={hash}", logs);
        Assert.Contains("canje_emitido", logs);
        Assert.DoesNotContain("s-2001", logs);
    }

    [Fact]
    public async Task API_AC_08_un_error_interno_responde_500_sin_detalles_ni_stack_trace()
    {
        var reloj = new RelojQueFalla(FabricaApi.AhoraInicial);
        using var api = new FabricaApi(reloj: reloj);
        var cliente = api.Cliente(TokenS2001);
        await cliente.SaldoAsync(); // arranca y siembra con el reloj sano

        reloj.Fallar = true;
        var r = await cliente.GetAsync(RutaPuntosS2001);
        var cuerpo = await r.Content.ReadAsStringAsync();

        Assert.Equal(System.Net.HttpStatusCode.InternalServerError, r.StatusCode);
        Assert.True(r.Headers.CacheControl?.NoStore);
        using var json = System.Text.Json.JsonDocument.Parse(cuerpo);
        Assert.Equal("error_interno", json.RootElement.GetProperty("codigo").GetString());
        Assert.DoesNotContain(RelojQueFalla.DetalleInterno, cuerpo);
        Assert.DoesNotContain("Exception", cuerpo);
        Assert.DoesNotContain(" at ", cuerpo);
        Assert.Contains("error_no_controlado", api.Logs.Todo);
    }

    private sealed class RelojQueFalla(DateTimeOffset ahora) : TimeProvider
    {
        public const string DetalleInterno = "detalle-interno-que-no-debe-salir";
        public bool Fallar { get; set; }

        public override DateTimeOffset GetUtcNow() =>
            Fallar ? throw new InvalidOperationException(DetalleInterno) : ahora;
    }
}
