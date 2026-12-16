using System.Security.Cryptography;
using System.Text;

namespace KaliaPuntos.Api.Dominio;

public static class Hashing
{
    /// <summary>SHA-256 en hexadecimal minúscula.</summary>
    public static string Sha256Hex(string valor) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(valor)));

    /// <summary>Resumen del id de socio para logs: <c>#</c> + 4 primeros hex del SHA-256 (D-07).</summary>
    public static string SocioCorto(string? idSocio) =>
        string.IsNullOrEmpty(idSocio) ? "#----" : "#" + Sha256Hex(idSocio)[..4];
}
