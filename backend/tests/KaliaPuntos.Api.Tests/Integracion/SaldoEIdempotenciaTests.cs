using System.Net;
using KaliaPuntos.Api.Tests.Infraestructura;
using static KaliaPuntos.Api.Tests.Infraestructura.DatosSemilla;

namespace KaliaPuntos.Api.Tests.Integracion;

public sealed class SaldoEIdempotenciaTests : IDisposable
{
    private readonly FabricaApi _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task API_AC_05_puntos_mayores_que_el_saldo_responde_422_y_no_cambia_el_saldo()
    {
        var cliente = _api.Cliente(TokenS2001);

        var r = await cliente.CanjearAsync(6000, "T-031");

        Assert.Equal((HttpStatusCode)422, r.StatusCode);
        using var json = await r.JsonAsync();
        Assert.Equal(["codigo", "mensaje"], json.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal("saldo_insuficiente", json.RootElement.GetProperty("codigo").GetString());
        Assert.Contains("5.500", json.RootElement.GetProperty("mensaje").GetString());
        Assert.Equal(5500, await cliente.SaldoAsync());
    }

    [Fact]
    public async Task API_AC_05_canjear_exactamente_todo_el_saldo_se_permite()
    {
        var cliente = _api.Cliente(TokenS2001);

        var r = await cliente.CanjearAsync(5500, "web");

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal(0, await cliente.SaldoAsync());
    }

    [Fact]
    public async Task API_AC_05_los_puntos_vencidos_no_cuentan_para_el_canje()
    {
        // s-2003 tiene 3.700 acumulados pero 1.200 vencieron: solo puede canjear 2.500.
        var cliente = _api.Cliente(TokenS2003);

        var r = await cliente.CanjearAsync(3000, "T-007", ruta: "/api/v1/socios/s-2003/redenciones");

        Assert.Equal((HttpStatusCode)422, r.StatusCode);
    }

    [Fact]
    public async Task API_AC_06_misma_clave_y_mismo_cuerpo_devuelve_el_mismo_bono_y_descuenta_una_vez()
    {
        var cliente = _api.Cliente(TokenS2001);
        const string clave = "canje-27nov-reintento";

        var primera = await cliente.CanjearAsync(1500, "T-031", clave);
        var cuerpoPrimera = await primera.Content.ReadAsStringAsync();
        _api.Reloj.Advance(TimeSpan.FromSeconds(8)); // reintento tras timeout del cliente
        var segunda = await cliente.CanjearAsync(1500, "T-031", clave);

        Assert.Equal(HttpStatusCode.Created, primera.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        Assert.Equal(cuerpoPrimera, await segunda.Content.ReadAsStringAsync()); // mismo codigo_bono, saldo y emitido_en
        Assert.Equal(4000, await cliente.SaldoAsync());
    }

    [Fact]
    public async Task API_AC_06_el_reintento_devuelve_lo_mismo_aunque_despues_haya_otros_canjes()
    {
        var cliente = _api.Cliente(TokenS2001);

        var primera = await (await cliente.CanjearAsync(1000, "web", "clave-a")).Content.ReadAsStringAsync();
        await cliente.CanjearAsync(2000, "web", "clave-b");
        var repetida = await (await cliente.CanjearAsync(1000, "web", "clave-a")).Content.ReadAsStringAsync();

        Assert.Equal(primera, repetida);
        Assert.Equal(2500, await cliente.SaldoAsync());
    }

    [Fact]
    public async Task API_AC_06_misma_clave_con_otro_cuerpo_responde_409()
    {
        var cliente = _api.Cliente(TokenS2001);
        await cliente.CanjearAsync(1500, "T-031", "clave-1");

        var r = await cliente.CanjearAsync(2000, "T-031", "clave-1");

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        using var json = await r.JsonAsync();
        Assert.Equal("idempotencia_conflicto", json.RootElement.GetProperty("codigo").GetString());
        Assert.Equal(4000, await cliente.SaldoAsync());
    }

    [Fact]
    public async Task API_AC_06_misma_clave_con_otra_tienda_responde_409()
    {
        var cliente = _api.Cliente(TokenS2001);
        await cliente.CanjearAsync(1500, "T-031", "clave-1");

        var r = await cliente.CanjearAsync(1500, "web", "clave-1");

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
    }

    [Fact]
    public async Task API_AC_06_la_clave_es_por_socio()
    {
        var s2001 = _api.Cliente(TokenS2001);
        var s2003 = _api.Cliente(TokenS2003);

        var a = await s2001.CanjearAsync(1000, "web", "misma-clave");
        var b = await s2003.CanjearAsync(1000, "web", "misma-clave", "/api/v1/socios/s-2003/redenciones");

        Assert.Equal(HttpStatusCode.Created, a.StatusCode);
        Assert.Equal(HttpStatusCode.Created, b.StatusCode);
        Assert.Equal(1500, await s2003.SaldoAsync("/api/v1/socios/s-2003/puntos"));
    }

    [Fact]
    public async Task API_AC_06_un_422_no_consume_la_clave()
    {
        var cliente = _api.Cliente(TokenS2001);
        await cliente.CanjearAsync(9000, "web", "clave-x");   // 422: no se guarda nada

        var r = await cliente.CanjearAsync(1000, "web", "clave-x");

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }
}
