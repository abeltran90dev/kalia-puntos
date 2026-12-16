using System.Net;
using KaliaPuntos.Api.Tests.Infraestructura;
using static KaliaPuntos.Api.Tests.Infraestructura.DatosSemilla;

namespace KaliaPuntos.Api.Tests.Integracion;

public sealed class ConcurrenciaTests : IDisposable
{
    private readonly FabricaApi _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task API_AC_07_diez_canjes_simultaneos_de_1000_dejan_5_aceptados_5_rechazados_y_saldo_500()
    {
        var web = _api.Cliente(TokenS2001);
        var tableta = _api.Cliente(TokenS2001);
        await web.SaldoAsync(); // arranca la API antes de disparar

        using var salida = new ManualResetEventSlim(false);
        var tareas = Enumerable.Range(0, 10).Select(i => Task.Run(async () =>
        {
            salida.Wait();
            return await (i % 2 == 0 ? web : tableta).CanjearAsync(1000, i % 2 == 0 ? "web" : "T-031");
        })).ToArray();
        salida.Set();
        var respuestas = await Task.WhenAll(tareas);

        Assert.Equal(5, respuestas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(5, respuestas.Count(r => r.StatusCode == (HttpStatusCode)422));
        Assert.Equal(500, await web.SaldoAsync());
    }

    [Fact]
    public async Task API_AC_07_los_saldos_devueltos_son_todos_distintos_y_consecutivos()
    {
        var cliente = _api.Cliente(TokenS2001);
        await cliente.SaldoAsync();

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => cliente.CanjearAsync(1000, "web")));

        var saldos = new List<int>();
        foreach (var r in respuestas)
        {
            using var json = await r.JsonAsync();
            saldos.Add(json.RootElement.GetProperty("saldo_disponible").GetInt32());
        }
        Assert.Equal([500, 1500, 2500, 3500, 4500], saldos.Order());
    }

    [Fact]
    public async Task API_AC_06_diez_reintentos_simultaneos_con_la_misma_clave_emiten_un_solo_bono()
    {
        // El caso del 27-nov: el cliente reintenta mientras la primera solicitud sigue en curso.
        var cliente = _api.Cliente(TokenS2001);
        await cliente.SaldoAsync();

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => cliente.CanjearAsync(1000, "T-031", "una-sola-clave")));

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var codigos = new HashSet<string>();
        foreach (var r in respuestas)
        {
            using var json = await r.JsonAsync();
            codigos.Add(json.RootElement.GetProperty("codigo_bono").GetString()!);
        }
        Assert.Single(codigos);
        Assert.Equal(4500, await cliente.SaldoAsync());
    }
}
