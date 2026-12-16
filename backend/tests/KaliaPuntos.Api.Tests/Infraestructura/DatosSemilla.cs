namespace KaliaPuntos.Api.Tests.Infraestructura;

/// <summary>Valores de la sección 4.1 del enunciado que las pruebas necesitan conocer.</summary>
public static class DatosSemilla
{
    public const string TokenS2001 = "ses_8Hk2Lm4Qp7Rt9Vx1Nb6c";
    public const string TokenS2002 = "ses_3Df6Gh8Jk1Lz5Xc7Wq2e";
    public const string TokenS2003 = "ses_9Mn2Bv4Cx6Za8Sd0Pf5r";

    public const string RutaPuntosS2001 = "/api/v1/socios/s-2001/puntos";
    public const string RutaCanjeS2001 = "/api/v1/socios/s-2001/redenciones";

    public static readonly string[] DatosSensiblesS2001 =
    [
        TokenS2001, "Valentina", "Rojas", "Cárdenas", "1020456789", "3112345678",
    ];
}
