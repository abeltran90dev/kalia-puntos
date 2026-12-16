namespace KaliaPuntos.Api.Dominio;

/// <summary>Una acumulación con lo que le queda después de reproducir los canjes.</summary>
public sealed record Lote(long MovimientoId, int Puntos, DateTimeOffset Fecha, DateTimeOffset VenceEn, int Restante);

public sealed record ProximoVencimiento(int Puntos, DateTimeOffset Fecha);

public sealed record EstadoSaldo(int SaldoDisponible, ProximoVencimiento? ProximoVencimiento, IReadOnlyList<Lote> Lotes);

/// <summary>
/// Función pura y determinista que calcula el saldo desde los movimientos (D-03).
/// R1: cada acumulación vence a <c>fecha.AddMonths(12)</c>; en ese instante ya no está vigente.
/// R2/R3: los canjes se reproducen en orden cronológico y consumen FIFO por vencimiento
///        los lotes vigentes en la fecha de cada canje.
/// R4: el próximo vencimiento es lo que queda del lote vigente que vence primero.
/// </summary>
public static class CalculadoraSaldo
{
    public const int MesesVigencia = 12;

    public static DateTimeOffset Vencimiento(DateTimeOffset fechaAcumulacion) =>
        fechaAcumulacion.AddMonths(MesesVigencia);

    public static EstadoSaldo Calcular(IEnumerable<Movimiento> movimientos, DateTimeOffset ahora)
    {
        // Orden total y estable: fecha, luego acumulaciones antes que canjes en el mismo instante, luego id.
        var ordenados = movimientos
            .Where(m => m.Fecha <= ahora)
            .OrderBy(m => m.Fecha)
            .ThenBy(m => m.Tipo == TipoMovimiento.Acumulacion ? 0 : 1)
            .ThenBy(m => m.Id);

        var lotes = new List<LoteEnCurso>();

        foreach (var m in ordenados)
        {
            if (m.Tipo == TipoMovimiento.Acumulacion)
            {
                lotes.Add(new LoteEnCurso(m.Id, m.Puntos, m.Fecha, Vencimiento(m.Fecha)));
                continue;
            }

            var pendiente = m.Puntos;
            foreach (var lote in Vigentes(lotes, m.Fecha))
            {
                var tomar = Math.Min(pendiente, lote.Restante);
                lote.Restante -= tomar;
                pendiente -= tomar;
                if (pendiente == 0) break;
            }
            // Si pendiente > 0 el historial es inconsistente (canje mayor que el saldo de su fecha).
            // No se arrastra deuda: el saldo nunca queda negativo.
        }

        var vigentesHoy = Vigentes(lotes, ahora).ToList();
        var saldo = vigentesHoy.Sum(l => l.Restante);
        var proximo = vigentesHoy.FirstOrDefault() is { } primero
            ? new ProximoVencimiento(primero.Restante, primero.VenceEn)
            : null;

        var resultado = lotes
            .Select(l => new Lote(l.MovimientoId, l.Puntos, l.Fecha, l.VenceEn, l.Restante))
            .ToList();

        return new EstadoSaldo(saldo, proximo, resultado);
    }

    /// <summary>Lotes con puntos y vigentes en <paramref name="instante"/>, en orden FIFO por vencimiento.</summary>
    private static IEnumerable<LoteEnCurso> Vigentes(List<LoteEnCurso> lotes, DateTimeOffset instante) =>
        lotes
            .Where(l => l.Restante > 0 && l.VenceEn > instante)
            .OrderBy(l => l.VenceEn)
            .ThenBy(l => l.Fecha)
            .ThenBy(l => l.MovimientoId);

    private sealed class LoteEnCurso(long movimientoId, int puntos, DateTimeOffset fecha, DateTimeOffset venceEn)
    {
        public long MovimientoId { get; } = movimientoId;
        public int Puntos { get; } = puntos;
        public DateTimeOffset Fecha { get; } = fecha;
        public DateTimeOffset VenceEn { get; } = venceEn;
        public int Restante { get; set; } = puntos;
    }
}
