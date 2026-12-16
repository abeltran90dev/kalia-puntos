using System.Security.Cryptography;

namespace KaliaPuntos.Api.Dominio;

/// <summary>R5: código de 10 caracteres sin ambiguos (sin 0/O/1/I) y valor = puntos × $10.</summary>
public static class GeneradorBono
{
    /// <summary>32 símbolos: potencia de 2, así cada carácter aporta 5 bits sin sesgo (50 bits por código).</summary>
    public const string Alfabeto = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    public const int Longitud = 10;
    public const int PesosPorPunto = 10;

    public static string NuevoCodigo() => RandomNumberGenerator.GetString(Alfabeto, Longitud);

    public static long Valor(int puntos) => (long)puntos * PesosPorPunto;
}
