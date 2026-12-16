using Dapper;
using KaliaPuntos.Api.Dominio;
using Microsoft.Data.Sqlite;

namespace KaliaPuntos.Api.Datos;

/// <summary>SQL explícito del corte. Nunca selecciona cédula ni celular.</summary>
public static class RepositorioPuntos
{
    public static Task<Socio?> BuscarSocioPorTokenHashAsync(SqliteConnection c, string tokenHash) =>
        c.QuerySingleOrDefaultAsync<Socio>(
            "SELECT id AS Id, nombre AS Nombre, nivel AS Nivel FROM socios WHERE token_hash = @tokenHash",
            new { tokenHash });

    /// <param name="hastaId">Si se indica, solo los movimientos con id ≤ hastaId (para reconstruir una respuesta pasada).</param>
    public static async Task<List<Movimiento>> CargarMovimientosAsync(
        SqliteConnection c, SqliteTransaction? tx, string socioId, long? hastaId = null)
    {
        var filas = await c.QueryAsync<FilaMovimiento>(
            """
            SELECT id AS Id, tipo AS Tipo, puntos AS Puntos, fecha AS Fecha
            FROM movimientos
            WHERE socio_id = @socioId AND (@hastaId IS NULL OR id <= @hastaId)
            ORDER BY fecha, id
            """,
            new { socioId, hastaId }, tx);

        return filas.Select(f => new Movimiento(
                f.Id,
                f.Tipo == "canje" ? TipoMovimiento.Canje : TipoMovimiento.Acumulacion,
                checked((int)f.Puntos),
                FormatoFecha.DesdeTexto(f.Fecha)))
            .ToList();
    }

    public static Task<FilaCanje?> BuscarCanjePorClaveAsync(
        SqliteConnection c, SqliteTransaction tx, string socioId, string idempotencyKey) =>
        c.QuerySingleOrDefaultAsync<FilaCanje>(
            """
            SELECT id AS Id, puntos AS Puntos, fecha AS Fecha, codigo_bono AS CodigoBono,
                   valor_bono AS ValorBono, request_hash AS RequestHash
            FROM movimientos
            WHERE socio_id = @socioId AND idempotency_key = @idempotencyKey
            """,
            new { socioId, idempotencyKey }, tx);

    public static Task<long> InsertarCanjeAsync(
        SqliteConnection c, SqliteTransaction tx, string socioId, int puntos, DateTimeOffset fecha,
        string tienda, string codigoBono, long valorBono, string idempotencyKey, string requestHash) =>
        c.ExecuteScalarAsync<long>(
            """
            INSERT INTO movimientos (socio_id, tipo, puntos, fecha, origen, tienda, codigo_bono, valor_bono, idempotency_key, request_hash)
            VALUES (@socioId, 'canje', @puntos, @fecha, 'api-v1', @tienda, @codigoBono, @valorBono, @idempotencyKey, @requestHash);
            SELECT last_insert_rowid();
            """,
            new { socioId, puntos, fecha = FormatoFecha.ATexto(fecha), tienda, codigoBono, valorBono, idempotencyKey, requestHash },
            tx);

    private sealed class FilaMovimiento
    {
        public long Id { get; init; }
        public string Tipo { get; init; } = "";
        public long Puntos { get; init; }
        public string Fecha { get; init; } = "";
    }
}

public sealed class FilaCanje
{
    public long Id { get; init; }
    public long Puntos { get; init; }
    public string Fecha { get; init; } = "";
    public string CodigoBono { get; init; } = "";
    public long ValorBono { get; init; }
    public string RequestHash { get; init; } = "";
}
