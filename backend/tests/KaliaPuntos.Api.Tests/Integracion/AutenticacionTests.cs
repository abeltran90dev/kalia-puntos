using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KaliaPuntos.Api.Tests.Infraestructura;
using static KaliaPuntos.Api.Tests.Infraestructura.DatosSemilla;

namespace KaliaPuntos.Api.Tests.Integracion;

public sealed class AutenticacionTests : IDisposable
{
    private readonly FabricaApi _api = new();

    public void Dispose() => _api.Dispose();

    public static TheoryData<string> Metodos => new() { "GET", "POST" };

    private async Task<HttpResponseMessage> Enviar(string metodo, string idSocio, AuthenticationHeaderValue? auth)
    {
        var ruta = metodo == "GET" ? $"/api/v1/socios/{idSocio}/puntos" : $"/api/v1/socios/{idSocio}/redenciones";
        var solicitud = new HttpRequestMessage(new HttpMethod(metodo), ruta);
        solicitud.Headers.Authorization = auth;
        if (metodo == "POST")
        {
            solicitud.Content = JsonContent.Create(new { puntos = 1000, tienda = "web" });
            solicitud.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        }
        return await _api.CreateClient().SendAsync(solicitud);
    }

    private static async Task AssertError(HttpResponseMessage r, HttpStatusCode estado, string codigo)
    {
        Assert.Equal(estado, r.StatusCode);
        using var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        Assert.Equal(["codigo", "mensaje"], json.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(codigo, json.RootElement.GetProperty("codigo").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("mensaje").GetString()));
    }

    [Theory, MemberData(nameof(Metodos))]
    public async Task API_AC_02_sin_token_responde_401(string metodo)
    {
        var r = await Enviar(metodo, "s-2001", null);

        await AssertError(r, HttpStatusCode.Unauthorized, "no_autenticado");
        Assert.Contains(r.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
    }

    [Theory, MemberData(nameof(Metodos))]
    public async Task API_AC_02_token_invalido_responde_401(string metodo)
    {
        var r = await Enviar(metodo, "s-2001", new AuthenticationHeaderValue("Bearer", "ses_inventado"));

        await AssertError(r, HttpStatusCode.Unauthorized, "no_autenticado");
    }

    [Theory, MemberData(nameof(Metodos))]
    public async Task API_AC_02_esquema_distinto_de_bearer_responde_401(string metodo)
    {
        var r = await Enviar(metodo, "s-2001", new AuthenticationHeaderValue("Basic", TokenS2001));

        await AssertError(r, HttpStatusCode.Unauthorized, "no_autenticado");
    }

    [Theory, MemberData(nameof(Metodos))]
    public async Task API_AC_02_token_de_otro_socio_responde_403(string metodo)
    {
        var r = await Enviar(metodo, "s-2001", new AuthenticationHeaderValue("Bearer", TokenS2002));

        await AssertError(r, HttpStatusCode.Forbidden, "prohibido");
    }

    [Theory, MemberData(nameof(Metodos))]
    public async Task API_AC_02_socio_inexistente_con_token_de_otro_id_responde_403_sin_revelar_si_existe(string metodo)
    {
        var r = await Enviar(metodo, "s-9999", new AuthenticationHeaderValue("Bearer", TokenS2002));

        await AssertError(r, HttpStatusCode.Forbidden, "prohibido");
    }

    [Fact]
    public async Task API_AC_02_el_403_no_descuenta_puntos_del_socio_ajeno()
    {
        await Enviar("POST", "s-2001", new AuthenticationHeaderValue("Bearer", TokenS2002));

        var r = await _api.Cliente(TokenS2001).GetAsync(RutaPuntosS2001);
        using var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        Assert.Equal(5500, json.RootElement.GetProperty("saldo_disponible").GetInt32());
    }

    [Fact]
    public async Task API_AC_02_ruta_inexistente_responde_404_con_codigo_y_mensaje()
    {
        var r = await _api.Cliente(TokenS2001).GetAsync("/api/v1/no-existe");

        await AssertError(r, HttpStatusCode.NotFound, "no_encontrado");
    }
}
