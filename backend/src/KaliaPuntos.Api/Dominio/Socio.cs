namespace KaliaPuntos.Api.Dominio;

/// <summary>
/// Lo único del socio que sale de la capa de datos: cédula y celular se quedan en la tabla
/// (Ley 1581: cada respuesta entrega solo lo necesario).
/// </summary>
public sealed record Socio(string Id, string Nombre, string Nivel);
