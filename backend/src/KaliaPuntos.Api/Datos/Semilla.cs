using Dapper;
using KaliaPuntos.Api.Dominio;
using Microsoft.Data.Sqlite;

namespace KaliaPuntos.Api.Datos;

/// <summary>Datos de la sección 4.1, con fechas relativas al momento de la carga (API-AC-09).</summary>
public static class Semilla
{
    private sealed record SocioSemilla(string Id, string Nombre, string Cedula, string Celular, string Nivel, string Token);

    private sealed record MovSemilla(string SocioId, string Tipo, int Puntos, int HaceDias, string Origen, string Tienda);

    private static readonly SocioSemilla[] Socios =
    [
        new("s-2001", "Valentina Rojas Cárdenas", "1020456789", "3112345678", "Oro", "ses_8Hk2Lm4Qp7Rt9Vx1Nb6c"),
        new("s-2002", "Julián Pardo Mejía", "79845112", "3209876543", "Clásico", "ses_3Df6Gh8Jk1Lz5Xc7Wq2e"),
        new("s-2003", "Paola Suárez Ríos", "52987334", "3015557788", "Plata", "ses_9Mn2Bv4Cx6Za8Sd0Pf5r"),
    ];

    private static readonly MovSemilla[] Movimientos =
    [
        new("s-2001", "acumulacion", 2000, 425, "compra", "T-012"),
        new("s-2001", "acumulacion", 3000, 355, "compra", "T-012"),
        new("s-2001", "canje", 1500, 335, "sistema-anterior", "T-012"),
        new("s-2001", "acumulacion", 4500, 60, "compra", "web"),
        new("s-2001", "canje", 2000, 30, "sistema-anterior", "web"),
        new("s-2002", "acumulacion", 800, 100, "compra", "T-031"),
        new("s-2003", "acumulacion", 1200, 370, "compra", "T-007"),
        new("s-2003", "acumulacion", 2500, 20, "compra", "web"),
    ];

    /// <returns><c>true</c> si cargó los datos; <c>false</c> si la BD ya tenía socios.</returns>
    public static async Task<bool> CargarSiVaciaAsync(SqliteConnection conexion, DateTimeOffset ahora)
    {
        using var tx = conexion.BeginTransaction(deferred: false);

        if (await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM socios", transaction: tx) > 0)
            return false;

        foreach (var s in Socios)
        {
            await conexion.ExecuteAsync(
                "INSERT INTO socios (id, nombre, cedula, celular, nivel, token_hash) VALUES (@Id, @Nombre, @Cedula, @Celular, @Nivel, @TokenHash)",
                new { s.Id, s.Nombre, s.Cedula, s.Celular, s.Nivel, TokenHash = Hashing.Sha256Hex(s.Token) },
                tx);
        }

        foreach (var m in Movimientos)
        {
            await conexion.ExecuteAsync(
                "INSERT INTO movimientos (socio_id, tipo, puntos, fecha, origen, tienda) VALUES (@SocioId, @Tipo, @Puntos, @Fecha, @Origen, @Tienda)",
                new { m.SocioId, m.Tipo, m.Puntos, Fecha = FormatoFecha.ATexto(ahora.AddDays(-m.HaceDias)), m.Origen, m.Tienda },
                tx);
        }

        tx.Commit();
        return true;
    }
}
