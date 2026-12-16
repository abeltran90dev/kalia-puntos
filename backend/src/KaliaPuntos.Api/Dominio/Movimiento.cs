namespace KaliaPuntos.Api.Dominio;

public enum TipoMovimiento
{
    Acumulacion,
    Canje,
}

/// <summary>
/// Movimiento de puntos tal como lo necesita el cálculo del saldo.
/// Los datos del bono (código, valor, clave de idempotencia) viven en la misma fila
/// de la tabla <c>movimientos</c> (R6), pero el cálculo no los necesita.
/// </summary>
public sealed record Movimiento(long Id, TipoMovimiento Tipo, int Puntos, DateTimeOffset Fecha);
