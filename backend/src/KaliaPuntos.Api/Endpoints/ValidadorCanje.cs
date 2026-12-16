using System.Text.Json;
using System.Text.RegularExpressions;
using KaliaPuntos.Api.Dominio;

namespace KaliaPuntos.Api.Endpoints;

public sealed record SolicitudCanje(int Puntos, string Tienda, string IdempotencyKey)
{
    /// <summary>Huella del cuerpo para detectar una clave reutilizada con otro cuerpo (409).</summary>
    public string HashCuerpo => Hashing.Sha256Hex($"{Puntos}|{Tienda}");
}

/// <summary>
/// Reglas del POST (API-AC-04). Los mensajes son los mismos que muestra el formulario del
/// frontend (pruebas espejo, D-10). Devuelve todos los errores a la vez.
/// </summary>
public static partial class ValidadorCanje
{
    public const int PuntosMinimos = 1000;
    public const int MultiploPuntos = 500;
    public const int LongitudMaximaClave = 64;
    public const string CampoClave = "Idempotency-Key";

    [GeneratedRegex("^(T-0(0[1-9]|[1-3][0-9]|4[0-6])|web)$", RegexOptions.CultureInvariant)]
    private static partial Regex TiendaValida();

    public static (SolicitudCanje? Solicitud, IReadOnlyList<ErrorCampo> Errores) Validar(string cuerpo, string? clave)
    {
        var errores = new List<ErrorCampo>();
        int? puntos = null;
        string? tienda = null;

        JsonDocument? json = null;
        try { json = JsonDocument.Parse(cuerpo); }
        catch (JsonException) { /* se reporta abajo */ }

        using (json)
        {
            if (json?.RootElement.ValueKind != JsonValueKind.Object)
            {
                errores.Add(new("cuerpo", "El cuerpo debe ser un objeto JSON con puntos y tienda."));
            }
            else
            {
                puntos = ValidarPuntos(json.RootElement, errores);
                tienda = ValidarTienda(json.RootElement, errores);
            }
        }

        if (string.IsNullOrWhiteSpace(clave))
            errores.Add(new(CampoClave, "Falta el encabezado Idempotency-Key."));
        else if (clave.Length > LongitudMaximaClave)
            errores.Add(new(CampoClave, $"El encabezado Idempotency-Key admite máximo {LongitudMaximaClave} caracteres."));

        return errores.Count == 0
            ? (new SolicitudCanje(puntos!.Value, tienda!, clave!), errores)
            : (null, errores);
    }

    private static int? ValidarPuntos(JsonElement raiz, List<ErrorCampo> errores)
    {
        if (!raiz.TryGetProperty("puntos", out var valor) || valor.ValueKind == JsonValueKind.Null)
        {
            errores.Add(new("puntos", "Ingresa los puntos que quieres canjear."));
            return null;
        }
        if (valor.ValueKind != JsonValueKind.Number || !valor.TryGetInt32(out var puntos))
        {
            errores.Add(new("puntos", "Los puntos deben ser un número entero."));
            return null;
        }
        if (puntos < PuntosMinimos)
        {
            errores.Add(new("puntos", "El mínimo para canjear es 1.000 puntos."));
            return null;
        }
        if (puntos % MultiploPuntos != 0)
        {
            errores.Add(new("puntos", "Los puntos deben ser múltiplos de 500."));
            return null;
        }
        return puntos;
    }

    private static string? ValidarTienda(JsonElement raiz, List<ErrorCampo> errores)
    {
        if (!raiz.TryGetProperty("tienda", out var valor) || valor.ValueKind != JsonValueKind.String
            || string.IsNullOrEmpty(valor.GetString()))
        {
            errores.Add(new("tienda", "Elige la tienda donde usarás el bono o web."));
            return null;
        }
        var tienda = valor.GetString()!;
        if (!TiendaValida().IsMatch(tienda))
        {
            errores.Add(new("tienda", "La tienda debe ser de T-001 a T-046 o web."));
            return null;
        }
        return tienda;
    }
}
