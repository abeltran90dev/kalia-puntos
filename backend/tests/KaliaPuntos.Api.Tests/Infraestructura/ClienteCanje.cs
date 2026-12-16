using System.Text;
using System.Text.Json;

namespace KaliaPuntos.Api.Tests.Infraestructura;

public static class ClienteCanje
{
    public static Task<HttpResponseMessage> CanjearAsync(
        this HttpClient cliente, int puntos, string tienda, string? clave = null, string ruta = DatosSemilla.RutaCanjeS2001) =>
        cliente.CanjearCrudoAsync(JsonSerializer.Serialize(new { puntos, tienda }), clave ?? Guid.NewGuid().ToString(), ruta);

    public static Task<HttpResponseMessage> CanjearCrudoAsync(
        this HttpClient cliente, string cuerpoJson, string? clave, string ruta = DatosSemilla.RutaCanjeS2001)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Post, ruta)
        {
            Content = new StringContent(cuerpoJson, Encoding.UTF8, "application/json"),
        };
        if (clave is not null) solicitud.Headers.Add("Idempotency-Key", clave);
        return cliente.SendAsync(solicitud);
    }

    public static async Task<int> SaldoAsync(this HttpClient cliente, string ruta = DatosSemilla.RutaPuntosS2001)
    {
        using var json = await JsonAsync(await cliente.GetAsync(ruta));
        return json.RootElement.GetProperty("saldo_disponible").GetInt32();
    }

    public static async Task<JsonDocument> JsonAsync(this HttpResponseMessage respuesta) =>
        JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
}
