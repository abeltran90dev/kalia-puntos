namespace KaliaPuntos.Api.Datos;

/// <summary>
/// Turno FIFO en memoria para las transacciones de escritura, antes de <c>BEGIN IMMEDIATE</c>.
/// SQLite admite un solo escritor; sin esta cola, los escritores en espera sondean el bloqueo con
/// pausas crecientes (busy_timeout) y en ráfagas algunos esperan segundos (medido: p97.5 de 935 ms
/// a 20 canjes/s). Con la cola esperan en orden y sin sondeo. <c>BEGIN IMMEDIATE</c> sigue siendo la
/// garantía de consistencia: la cola solo ordena la espera y vale para una sola instancia, que es
/// el alcance de SQLite (D-02, RIESGOS R-01).
/// </summary>
public sealed class ColaEscritura
{
    private readonly SemaphoreSlim _turno = new(1, 1);

    public async Task<IDisposable> EntrarAsync(CancellationToken ct)
    {
        await _turno.WaitAsync(ct);
        return new Salida(_turno);
    }

    private sealed class Salida(SemaphoreSlim turno) : IDisposable
    {
        private int _liberado;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _liberado, 1) == 0) turno.Release();
        }
    }
}
