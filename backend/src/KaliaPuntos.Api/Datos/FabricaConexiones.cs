using Microsoft.Data.Sqlite;

namespace KaliaPuntos.Api.Datos;

/// <summary>
/// Abre conexiones SQLite del pool. Sin <c>Cache=Shared</c> (rompe el bloqueo por archivo que
/// usa <c>BEGIN IMMEDIATE</c>); cada apertura fija WAL y espera hasta 5 s si hay otro escritor (D-02).
/// </summary>
public sealed class FabricaConexiones
{
    private readonly string _cadena;

    public FabricaConexiones(string rutaBd)
    {
        _cadena = new SqliteConnectionStringBuilder
        {
            DataSource = rutaBd,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Default,
            Pooling = true,
        }.ToString();
    }

    public async Task<SqliteConnection> AbrirAsync(CancellationToken ct = default)
    {
        var conexion = new SqliteConnection(_cadena);
        await conexion.OpenAsync(ct);
        await using var cmd = conexion.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode=WAL; PRAGMA busy_timeout=5000;";
        await cmd.ExecuteNonQueryAsync(ct);
        return conexion;
    }
}
