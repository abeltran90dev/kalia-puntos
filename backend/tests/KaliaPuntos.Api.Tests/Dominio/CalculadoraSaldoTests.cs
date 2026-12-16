using KaliaPuntos.Api.Dominio;

namespace KaliaPuntos.Api.Tests.Dominio;

/// <summary>Pruebas unitarias de la función pura que calcula el saldo (R1–R4).</summary>
public class CalculadoraSaldoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 15, 15, 0, 0, TimeSpan.Zero);
    private long _siguienteId = 1;

    private Movimiento Acum(int puntos, int haceDias) =>
        new(_siguienteId++, TipoMovimiento.Acumulacion, puntos, Ahora.AddDays(-haceDias));

    private Movimiento Canje(int puntos, int haceDias) =>
        new(_siguienteId++, TipoMovimiento.Canje, puntos, Ahora.AddDays(-haceDias));

    [Fact]
    public void API_AC_01_s2001_con_datos_de_4_1_da_5500_y_proximo_vencimiento_1000()
    {
        var movimientos = new[]
        {
            Acum(2000, 425), Acum(3000, 355), Canje(1500, 335), Acum(4500, 60), Canje(2000, 30),
        };

        var estado = CalculadoraSaldo.Calcular(movimientos, Ahora);

        Assert.Equal(5500, estado.SaldoDisponible);
        Assert.NotNull(estado.ProximoVencimiento);
        Assert.Equal(1000, estado.ProximoVencimiento!.Puntos);
        Assert.Equal(Ahora.AddDays(-355).AddMonths(12), estado.ProximoVencimiento.Fecha);
        Assert.InRange((estado.ProximoVencimiento.Fecha - Ahora).TotalDays, 9, 11);
    }

    [Fact]
    public void API_AC_01_s2002_da_800()
    {
        var estado = CalculadoraSaldo.Calcular([Acum(800, 100)], Ahora);

        Assert.Equal(800, estado.SaldoDisponible);
        Assert.Equal(800, estado.ProximoVencimiento!.Puntos);
    }

    [Fact]
    public void API_AC_01_s2003_pierde_los_1200_vencidos_y_da_2500()
    {
        var estado = CalculadoraSaldo.Calcular([Acum(1200, 370), Acum(2500, 20)], Ahora);

        Assert.Equal(2500, estado.SaldoDisponible);
        Assert.Equal(2500, estado.ProximoVencimiento!.Puntos);
        Assert.Equal(Ahora.AddDays(-20).AddMonths(12), estado.ProximoVencimiento.Fecha);
    }

    [Fact]
    public void API_AC_01_vence_exactamente_a_los_12_meses_calendario()
    {
        var fecha = new DateTimeOffset(2025, 12, 15, 15, 0, 0, TimeSpan.Zero);
        var movimientos = new[] { new Movimiento(1, TipoMovimiento.Acumulacion, 1000, fecha) };

        var vence = fecha.AddMonths(12);

        Assert.Equal(1000, CalculadoraSaldo.Calcular(movimientos, vence.AddTicks(-1)).SaldoDisponible);
        Assert.Equal(0, CalculadoraSaldo.Calcular(movimientos, vence).SaldoDisponible);
    }

    [Fact]
    public void API_AC_01_saldo_cero_no_tiene_proximo_vencimiento()
    {
        var estado = CalculadoraSaldo.Calcular([Acum(1000, 400)], Ahora);

        Assert.Equal(0, estado.SaldoDisponible);
        Assert.Null(estado.ProximoVencimiento);
    }

    [Fact]
    public void API_AC_01_sin_movimientos_saldo_cero()
    {
        var estado = CalculadoraSaldo.Calcular([], Ahora);

        Assert.Equal(0, estado.SaldoDisponible);
        Assert.Null(estado.ProximoVencimiento);
    }

    [Fact]
    public void API_AC_03_canje_consume_primero_el_lote_que_vence_antes()
    {
        // Los movimientos llegan desordenados: el cálculo debe ordenarlos por fecha.
        var movimientos = new[] { Acum(4500, 60), Canje(1500, 0), Acum(3000, 355) };

        var estado = CalculadoraSaldo.Calcular(movimientos, Ahora);

        Assert.Equal(6000, estado.SaldoDisponible);
        Assert.Equal(1500, estado.ProximoVencimiento!.Puntos); // quedan 1.500 del lote viejo
        Assert.Equal(4500, estado.Lotes.Single(l => l.Puntos == 4500).Restante);
    }

    [Fact]
    public void API_AC_01_canje_historico_no_consume_lotes_ya_vencidos_en_su_fecha()
    {
        // El lote de 1.000 venció hace ~5 días; el canje de hace 1 día debe salir del lote nuevo.
        var movimientos = new[] { Acum(1000, 370), Acum(3000, 100), Canje(1000, 1) };

        var estado = CalculadoraSaldo.Calcular(movimientos, Ahora);

        Assert.Equal(2000, estado.SaldoDisponible);
        Assert.Equal(1000, estado.Lotes.Single(l => l.Puntos == 1000).Restante); // vencido, sin consumir
    }

    [Fact]
    public void API_AC_01_canje_reparte_entre_varios_lotes_en_orden_de_vencimiento()
    {
        var movimientos = new[] { Acum(1000, 300), Acum(1000, 200), Acum(1000, 100), Canje(2500, 10) };

        var estado = CalculadoraSaldo.Calcular(movimientos, Ahora);

        Assert.Equal(500, estado.SaldoDisponible);
        Assert.Equal(Ahora.AddDays(-100).AddMonths(12), estado.ProximoVencimiento!.Fecha);
    }

    [Fact]
    public void API_AC_07_un_canje_historico_mayor_que_el_saldo_nunca_deja_saldo_negativo()
    {
        var estado = CalculadoraSaldo.Calcular([Acum(1000, 10), Canje(3000, 5)], Ahora);

        Assert.Equal(0, estado.SaldoDisponible);
        Assert.Null(estado.ProximoVencimiento);
    }

    [Fact]
    public void API_AC_01_ignora_movimientos_con_fecha_futura()
    {
        var estado = CalculadoraSaldo.Calcular([Acum(1000, 10), Acum(5000, -1)], Ahora);

        Assert.Equal(1000, estado.SaldoDisponible);
    }

    [Fact]
    public void API_AC_06_canjes_en_el_mismo_instante_se_reproducen_por_id()
    {
        var movimientos = new[]
        {
            new Movimiento(1, TipoMovimiento.Acumulacion, 1000, Ahora.AddDays(-300)),
            new Movimiento(2, TipoMovimiento.Acumulacion, 1000, Ahora.AddDays(-10)),
            new Movimiento(4, TipoMovimiento.Canje, 1000, Ahora),
            new Movimiento(3, TipoMovimiento.Canje, 500, Ahora),
        };

        var estado = CalculadoraSaldo.Calcular(movimientos, Ahora);

        Assert.Equal(500, estado.SaldoDisponible);
        Assert.Equal(Ahora.AddDays(-10).AddMonths(12), estado.ProximoVencimiento!.Fecha);
    }
}
