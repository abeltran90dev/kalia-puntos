using System.Net;
using System.Text.Json;
using KaliaPuntos.Api.Tests.Infraestructura;
using static KaliaPuntos.Api.Tests.Infraestructura.DatosSemilla;

namespace KaliaPuntos.Api.Tests.Integracion;

public sealed class CanjeTests : IDisposable
{
    private readonly FabricaApi _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task API_AC_03_canje_valido_emite_bono()
    {
        var cliente = _api.Cliente(TokenS2001);

        var r = await cliente.CanjearAsync(1500, "T-031");

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.True(r.Headers.CacheControl?.NoStore);
        using var json = await r.JsonAsync();
        var raiz = json.RootElement;
        Assert.Equal(
            ["codigo_bono", "emitido_en", "puntos_canjeados", "saldo_disponible", "valor_bono"],
            raiz.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Matches("^[2-9A-HJ-NP-Z]{10}$", raiz.GetProperty("codigo_bono").GetString());
        Assert.Equal(15000, raiz.GetProperty("valor_bono").GetInt64());
        Assert.Equal(1500, raiz.GetProperty("puntos_canjeados").GetInt32());
        Assert.Equal(4000, raiz.GetProperty("saldo_disponible").GetInt32());
        Assert.Equal(FabricaApi.AhoraInicial, raiz.GetProperty("emitido_en").GetDateTimeOffset());
    }

    [Fact]
    public async Task API_AC_03_canje_consume_primero_los_1000_que_vencen_en_10_dias()
    {
        var cliente = _api.Cliente(TokenS2001);

        await cliente.CanjearAsync(1500, "T-031");

        using var json = await (await cliente.GetAsync(RutaPuntosS2001)).JsonAsync();
        var proximo = json.RootElement.GetProperty("proximo_vencimiento");
        Assert.Equal(4000, json.RootElement.GetProperty("saldo_disponible").GetInt32());
        // Del lote de 1.000 (vence en ~10 días) no queda nada: el próximo es lo que queda del de 4.500.
        Assert.Equal(4000, proximo.GetProperty("puntos").GetInt32());
        Assert.Equal(FabricaApi.AhoraInicial.AddDays(-60).AddMonths(12), proximo.GetProperty("fecha").GetDateTimeOffset());
    }

    [Fact]
    public async Task API_AC_03_cada_canje_emite_un_codigo_distinto()
    {
        var cliente = _api.Cliente(TokenS2001);

        using var a = await (await cliente.CanjearAsync(1000, "web")).JsonAsync();
        using var b = await (await cliente.CanjearAsync(1000, "web")).JsonAsync();

        Assert.NotEqual(a.RootElement.GetProperty("codigo_bono").GetString(), b.RootElement.GetProperty("codigo_bono").GetString());
        Assert.Equal(3500, await cliente.SaldoAsync());
    }

    [Theory]
    [InlineData("T-001")]
    [InlineData("T-046")]
    [InlineData("web")]
    public async Task API_AC_04_tiendas_validas_se_aceptan(string tienda)
    {
        var r = await _api.Cliente(TokenS2001).CanjearAsync(1000, tienda);

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }

    [Theory]
    [InlineData("""{"puntos":1200,"tienda":"T-031"}""", "puntos")]       // no múltiplo de 500
    [InlineData("""{"puntos":500,"tienda":"T-031"}""", "puntos")]        // menor que 1.000
    [InlineData("""{"puntos":0,"tienda":"T-031"}""", "puntos")]
    [InlineData("""{"puntos":-1000,"tienda":"T-031"}""", "puntos")]
    [InlineData("""{"puntos":1500.5,"tienda":"T-031"}""", "puntos")]     // no entero
    [InlineData("""{"puntos":1500.0,"tienda":"T-031"}""", "puntos")]     // no entero en JSON
    [InlineData("""{"puntos":"1500","tienda":"T-031"}""", "puntos")]     // texto
    [InlineData("""{"puntos":null,"tienda":"T-031"}""", "puntos")]
    [InlineData("""{"tienda":"T-031"}""", "puntos")]                     // ausente
    [InlineData("""{"puntos":99999999999,"tienda":"T-031"}""", "puntos")] // fuera de rango
    [InlineData("""{"puntos":1500,"tienda":"T-047"}""", "tienda")]
    [InlineData("""{"puntos":1500,"tienda":"T-000"}""", "tienda")]
    [InlineData("""{"puntos":1500,"tienda":"T-31"}""", "tienda")]
    [InlineData("""{"puntos":1500,"tienda":"WEB"}""", "tienda")]
    [InlineData("""{"puntos":1500,"tienda":" web"}""", "tienda")]
    [InlineData("""{"puntos":1500,"tienda":31}""", "tienda")]
    [InlineData("""{"puntos":1500}""", "tienda")]
    [InlineData("{\"puntos\":1500,\"tienda\":\"T-031\"", "cuerpo")]   // JSON mal formado
    [InlineData("""[1500,"T-031"]""", "cuerpo")]
    [InlineData("", "cuerpo")]
    public async Task API_AC_04_cuerpo_invalido_responde_400_con_errores_por_campo(string cuerpo, string campo)
    {
        var cliente = _api.Cliente(TokenS2001);

        var r = await cliente.CanjearCrudoAsync(cuerpo, Guid.NewGuid().ToString());

        await AssertValidacion(r, campo);
        Assert.Equal(5500, await cliente.SaldoAsync());
    }

    [Fact]
    public async Task API_AC_04_reporta_todos_los_campos_invalidos_a_la_vez()
    {
        var r = await _api.Cliente(TokenS2001).CanjearCrudoAsync("""{"puntos":700,"tienda":"T-999"}""", null);

        using var json = await r.JsonAsync();
        var campos = json.RootElement.GetProperty("errores").EnumerateArray()
            .Select(e => e.GetProperty("campo").GetString()).Order(StringComparer.Ordinal);
        Assert.Equal(["Idempotency-Key", "puntos", "tienda"], campos);
    }

    [Fact]
    public async Task API_AC_04_sin_idempotency_key_responde_400()
    {
        var cliente = _api.Cliente(TokenS2001);

        var r = await cliente.CanjearCrudoAsync("""{"puntos":1500,"tienda":"T-031"}""", null);

        await AssertValidacion(r, "Idempotency-Key");
        Assert.Equal(5500, await cliente.SaldoAsync());
    }

    [Fact]
    public async Task API_AC_04_idempotency_key_de_mas_de_64_caracteres_responde_400()
    {
        var r = await _api.Cliente(TokenS2001).CanjearAsync(1500, "T-031", new string('k', 65));

        await AssertValidacion(r, "Idempotency-Key");
    }

    [Fact]
    public async Task API_AC_04_idempotency_key_de_64_caracteres_se_acepta()
    {
        var r = await _api.Cliente(TokenS2001).CanjearAsync(1500, "T-031", new string('k', 64));

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }

    private static async Task AssertValidacion(HttpResponseMessage r, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        using var json = await r.JsonAsync();
        var raiz = json.RootElement;
        Assert.Equal("validacion", raiz.GetProperty("codigo").GetString());
        Assert.False(string.IsNullOrWhiteSpace(raiz.GetProperty("mensaje").GetString()));
        var errores = raiz.GetProperty("errores").EnumerateArray().ToList();
        Assert.Contains(errores, e => e.GetProperty("campo").GetString() == campo
                                      && !string.IsNullOrWhiteSpace(e.GetProperty("mensaje").GetString()));
        Assert.All(errores, e => Assert.Equal(["campo", "mensaje"],
            e.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)));
    }
}
