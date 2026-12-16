using System.Collections.Concurrent;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace KaliaPuntos.Api.Tests.Infraestructura;

/// <summary>
/// Levanta la API en memoria con una BD SQLite temporal propia, un reloj falso
/// y un proveedor de logs que captura todo lo que la aplicación escribe.
/// </summary>
public sealed class FabricaApi : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset AhoraInicial = new(2026, 12, 15, 15, 0, 0, TimeSpan.Zero);

    public FakeTimeProvider Reloj { get; } = new(AhoraInicial);
    private readonly TimeProvider? _relojPersonalizado;
    public LogsCapturados Logs { get; } = new();
    public string RutaBd { get; }

    public FabricaApi(string? rutaBd = null, TimeProvider? reloj = null)
    {
        _relojPersonalizado = reloj;
        RutaBd = rutaBd ?? Path.Combine(Path.GetTempPath(), $"kalia-test-{Guid.NewGuid():N}.db");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Datos:RutaBd", RutaBd);
        builder.ConfigureLogging(l => l.AddProvider(Logs));
        builder.ConfigureTestServices(s => s.AddSingleton(_relojPersonalizado ?? Reloj));
    }

    public HttpClient Cliente(string? token = null)
    {
        var cliente = CreateClient();
        if (token is not null)
            cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    public SqliteConnection AbrirBd()
    {
        var c = new SqliteConnection($"Data Source={RutaBd};Pooling=False");
        c.Open();
        return c;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        foreach (var archivo in new[] { RutaBd, RutaBd + "-wal", RutaBd + "-shm" })
        {
            try { File.Delete(archivo); } catch (IOException) { /* lo limpia el SO */ }
        }
    }
}

public sealed class LogsCapturados : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _entradas = new();

    public IReadOnlyCollection<string> Entradas => _entradas.ToArray();
    public string Todo => string.Join(Environment.NewLine, _entradas);

    public ILogger CreateLogger(string categoria) => new Capturador(categoria, _entradas);
    public void Dispose() { }

    private sealed class Capturador(string categoria, ConcurrentQueue<string> destino) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel nivel, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> formato)
        {
            // Se guarda el mensaje formateado, los valores estructurados y la excepción completa.
            var valores = state is IEnumerable<KeyValuePair<string, object?>> pares
                ? string.Join(" ", pares.Select(p => $"{p.Key}={p.Value}"))
                : "";
            destino.Enqueue($"[{nivel}] {categoria}: {formato(state, ex)} | {valores} {ex}");
        }
    }
}
