using System.Net;
using System.Text.Json;
using KaliaPuntos.Api.Tests.Infraestructura;
using static KaliaPuntos.Api.Tests.Infraestructura.DatosSemilla;

namespace KaliaPuntos.Api.Tests.Integracion;

public sealed class PuntosTests : IDisposable
{
    private readonly FabricaApi _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task API_AC_01_s2001_responde_5500_con_proximo_vencimiento_1000()
    {
        var respuesta = await _api.Cliente(TokenS2001).GetAsync(RutaPuntosS2001);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = json.RootElement;

        Assert.Equal(5500, raiz.GetProperty("saldo_disponible").GetInt32());
        var proximo = raiz.GetProperty("proximo_vencimiento");
        Assert.Equal(1000, proximo.GetProperty("puntos").GetInt32());
        Assert.Equal(FabricaApi.AhoraInicial.AddDays(-355).AddMonths(12), proximo.GetProperty("fecha").GetDateTimeOffset());
    }

    [Fact]
    public async Task API_AC_01_la_respuesta_solo_contiene_los_campos_del_contrato()
    {
        var respuesta = await _api.Cliente(TokenS2001).GetAsync(RutaPuntosS2001);
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(cuerpo);
        var raiz = json.RootElement;

        Assert.Equal(["proximo_vencimiento", "saldo_disponible", "socio"], Propiedades(raiz));
        Assert.Equal(["nivel", "nombre"], Propiedades(raiz.GetProperty("socio")));
        Assert.Equal(["fecha", "puntos"], Propiedades(raiz.GetProperty("proximo_vencimiento")));
        Assert.Equal("Valentina Rojas Cárdenas", raiz.GetProperty("socio").GetProperty("nombre").GetString());
        Assert.Equal("Oro", raiz.GetProperty("socio").GetProperty("nivel").GetString());

        Assert.DoesNotContain("1020456789", cuerpo);
        Assert.DoesNotContain("3112345678", cuerpo);
    }

    [Fact]
    public async Task API_AC_01_lleva_cache_control_no_store()
    {
        var respuesta = await _api.Cliente(TokenS2001).GetAsync(RutaPuntosS2001);

        Assert.True(respuesta.Headers.CacheControl?.NoStore, "Falta Cache-Control: no-store");
    }

    [Theory]
    [InlineData("s-2002", TokenS2002, 800, 800)]
    [InlineData("s-2003", TokenS2003, 2500, 2500)]
    public async Task API_AC_01_otros_socios_dan_los_saldos_esperados(string id, string token, int saldo, int vence)
    {
        var respuesta = await _api.Cliente(token).GetAsync($"/api/v1/socios/{id}/puntos");
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(saldo, json.RootElement.GetProperty("saldo_disponible").GetInt32());
        Assert.Equal(vence, json.RootElement.GetProperty("proximo_vencimiento").GetProperty("puntos").GetInt32());
    }

    [Fact]
    public async Task API_AC_01_cuando_vence_un_lote_el_saldo_baja_sin_intervencion()
    {
        var cliente = _api.Cliente(TokenS2001); // arranca la API y siembra con la fecha inicial
        _api.Reloj.Advance(TimeSpan.FromDays(11)); // vencen los 1.000 de s-2001

        var respuesta = await cliente.GetAsync(RutaPuntosS2001);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(4500, json.RootElement.GetProperty("saldo_disponible").GetInt32());
    }

    private static string[] Propiedades(JsonElement e) =>
        e.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
}
