using System.Net;
using System.Text.Json;
using KaliaPuntos.Api.Tests.Infraestructura;

namespace KaliaPuntos.Api.Tests.Integracion;

/// <summary>
/// Validación espejo (D-10): los mismos casos de <c>contrato/casos-validacion.json</c> se prueban
/// contra <c>esquema.ts</c> en Vitest. Si el servidor y el cliente divergen, falla uno de los dos lados.
/// </summary>
public sealed class ContratoValidacionTests : IDisposable
{
    private static readonly Dictionary<int, (string Id, string Token)> SocioPorSaldo = new()
    {
        [5500] = ("s-2001", DatosSemilla.TokenS2001),
        [2500] = ("s-2003", DatosSemilla.TokenS2003),
        [800] = ("s-2002", DatosSemilla.TokenS2002),
    };

    private readonly FabricaApi _api = new();

    public void Dispose() => _api.Dispose();

    public static TheoryData<int, string> Casos()
    {
        var datos = new TheoryData<int, string>();
        var casos = LeerCasos();
        for (var i = 0; i < casos.Count; i++)
            datos.Add(i, casos[i].GetProperty("nombre").GetString()!);
        return datos;
    }

    [Theory, MemberData(nameof(Casos))]
    public async Task API_AC_04_casos_espejo_del_contrato_coinciden_con_el_servidor(int indice, string nombre)
    {
        var caso = LeerCasos()[indice];
        var (id, token) = SocioPorSaldo[caso.GetProperty("saldo").GetInt32()];
        var cuerpo = $$"""{"puntos":{{caso.GetProperty("puntos").GetRawText()}},"tienda":{{caso.GetProperty("tienda").GetRawText()}}}""";

        var r = await _api.Cliente(token).CanjearCrudoAsync(cuerpo, Guid.NewGuid().ToString(), $"/api/v1/socios/{id}/redenciones");

        Assert.True(caso.GetProperty("http").GetInt32() == (int)r.StatusCode, $"{nombre}: HTTP {(int)r.StatusCode}");
        if (caso.GetProperty("valido").GetBoolean()) return;

        using var json = await r.JsonAsync();
        var esperado = caso.GetProperty("mensaje").GetString();
        if (r.StatusCode == HttpStatusCode.BadRequest)
        {
            var campo = caso.GetProperty("campo").GetString();
            var error = json.RootElement.GetProperty("errores").EnumerateArray()
                .Single(e => e.GetProperty("campo").GetString() == campo);
            Assert.Equal(esperado, error.GetProperty("mensaje").GetString());
        }
        else
        {
            Assert.Equal(esperado, json.RootElement.GetProperty("mensaje").GetString());
        }
    }

    private static List<JsonElement> LeerCasos()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "contrato", "casos-validacion.json")))
            dir = dir.Parent;
        if (dir is null) throw new FileNotFoundException("No se encontró contrato/casos-validacion.json");

        var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "contrato", "casos-validacion.json")));
        return json.RootElement.GetProperty("casos").EnumerateArray().Select(e => e.Clone()).ToList();
    }
}
