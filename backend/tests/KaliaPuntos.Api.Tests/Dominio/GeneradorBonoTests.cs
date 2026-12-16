using KaliaPuntos.Api.Dominio;

namespace KaliaPuntos.Api.Tests.Dominio;

public class GeneradorBonoTests
{
    [Fact]
    public void API_AC_03_codigo_de_10_caracteres_sin_ambiguos()
    {
        for (var i = 0; i < 1000; i++)
        {
            var codigo = GeneradorBono.NuevoCodigo();
            Assert.Matches("^[A-Z2-9]{10}$", codigo);
            Assert.DoesNotContain('0', codigo);
            Assert.DoesNotContain('O', codigo);
            Assert.DoesNotContain('1', codigo);
            Assert.DoesNotContain('I', codigo);
        }
    }

    [Fact]
    public void API_AC_03_codigos_no_se_repiten_en_10000_emisiones()
    {
        var codigos = Enumerable.Range(0, 10_000).Select(_ => GeneradorBono.NuevoCodigo()).ToHashSet();

        Assert.Equal(10_000, codigos.Count);
    }

    [Theory]
    [InlineData(1000, 10_000)]
    [InlineData(1500, 15_000)]
    public void API_AC_03_valor_es_puntos_por_10_pesos(int puntos, long valor)
    {
        Assert.Equal(valor, GeneradorBono.Valor(puntos));
    }
}
