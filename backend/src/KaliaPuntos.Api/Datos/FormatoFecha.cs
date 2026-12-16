using System.Globalization;

namespace KaliaPuntos.Api.Datos;

/// <summary>
/// Las fechas se guardan como texto ISO-8601 UTC de ancho fijo (7 decimales), así el orden
/// lexicográfico coincide con el cronológico y el índice (socio_id, fecha) sirve.
/// </summary>
public static class FormatoFecha
{
    private const string Patron = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    public static string ATexto(DateTimeOffset fecha) =>
        fecha.UtcDateTime.ToString(Patron, CultureInfo.InvariantCulture);

    public static DateTimeOffset DesdeTexto(string texto) =>
        new(DateTime.ParseExact(texto, Patron, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal), TimeSpan.Zero);
}
