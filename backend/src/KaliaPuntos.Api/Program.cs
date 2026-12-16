var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.Run();

// Expuesto para WebApplicationFactory en las pruebas.
public partial class Program;
