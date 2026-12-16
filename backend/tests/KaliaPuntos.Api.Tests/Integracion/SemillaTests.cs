using Dapper;
using KaliaPuntos.Api.Tests.Infraestructura;

namespace KaliaPuntos.Api.Tests.Integracion;

public class SemillaTests
{
    [Fact]
    public async Task API_AC_09_bd_vacia_carga_3_socios_y_8_movimientos_con_fechas_relativas()
    {
        using var api = new FabricaApi();
        _ = api.Server; // arranca la aplicación (y la semilla)

        using var bd = api.AbrirBd();
        Assert.Equal(3, await bd.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM socios"));
        Assert.Equal(8, await bd.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM movimientos"));

        var masAntigua = await bd.ExecuteScalarAsync<string>("SELECT MIN(fecha) FROM movimientos");
        Assert.Equal(FabricaApi.AhoraInicial.AddDays(-425), DateTimeOffset.Parse(masAntigua!));
    }

    [Fact]
    public async Task API_AC_09_el_token_se_guarda_como_hash_y_no_en_claro()
    {
        using var api = new FabricaApi();
        _ = api.Server;

        using var bd = api.AbrirBd();
        var hashes = (await bd.QueryAsync<string>("SELECT token_hash FROM socios")).ToList();

        Assert.DoesNotContain(hashes, h => h.StartsWith("ses_"));
        Assert.All(hashes, h => Assert.Matches("^[0-9a-f]{64}$", h));
    }

    [Fact]
    public async Task API_AC_09_si_la_bd_ya_tiene_datos_no_vuelve_a_sembrar()
    {
        var ruta = Path.Combine(Path.GetTempPath(), $"kalia-test-{Guid.NewGuid():N}.db");
        using (var primera = new FabricaApi(ruta)) { _ = primera.Server; }

        using var segunda = new FabricaApi(ruta);
        _ = segunda.Server;

        using var bd = segunda.AbrirBd();
        Assert.Equal(3, await bd.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM socios"));
        Assert.Equal(8, await bd.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM movimientos"));
    }
}
