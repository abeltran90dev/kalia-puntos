using Dapper;
using Microsoft.Data.Sqlite;

namespace KaliaPuntos.Api.Datos;

/// <summary>Crea las dos tablas del corte: <c>socios</c> y <c>movimientos</c>.</summary>
public static class Esquema
{
    private const string Ddl = """
        CREATE TABLE IF NOT EXISTS socios (
            id          TEXT PRIMARY KEY,
            nombre      TEXT NOT NULL,
            cedula      TEXT NOT NULL,
            celular     TEXT NOT NULL,
            nivel       TEXT NOT NULL,
            token_hash  TEXT NOT NULL UNIQUE
        );

        CREATE TABLE IF NOT EXISTS movimientos (
            id               INTEGER PRIMARY KEY AUTOINCREMENT,
            socio_id         TEXT    NOT NULL REFERENCES socios(id),
            tipo             TEXT    NOT NULL CHECK (tipo IN ('acumulacion', 'canje')),
            puntos           INTEGER NOT NULL CHECK (puntos > 0),
            fecha            TEXT    NOT NULL,
            origen           TEXT    NULL,
            tienda           TEXT    NULL,
            codigo_bono      TEXT    NULL UNIQUE,
            valor_bono       INTEGER NULL,
            idempotency_key  TEXT    NULL,
            request_hash     TEXT    NULL
        );

        CREATE INDEX IF NOT EXISTS ix_movimientos_socio_fecha
            ON movimientos (socio_id, fecha);

        CREATE UNIQUE INDEX IF NOT EXISTS ux_movimientos_socio_idempotency
            ON movimientos (socio_id, idempotency_key);
        """;

    public static Task CrearAsync(SqliteConnection conexion) => conexion.ExecuteAsync(Ddl);
}
