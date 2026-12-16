using System.Globalization;

namespace KaliaPuntos.Api.Endpoints;

public static class Formato
{
    /// <summary>Separador de miles con punto en los mensajes ("5.500 puntos").</summary>
    public static readonly CultureInfo Colombia = CultureInfo.GetCultureInfo("es-CO");
}
