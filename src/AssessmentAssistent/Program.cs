using System.Net;
using AssessmentAssistent;

var builder = WebApplication.CreateBuilder(args);

// Nur vom eigenen Gerät erreichbar. Die feste Angabe geht einer Adresse aus der Umgebung vor.
builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 5090));

var ordner = builder.Configuration["Datenordner"] is { Length: > 0 } eigener ? eigener : Datenordner.Standard();
Datenordner.Anlegen(ordner);

var app = builder.Build();
app.UseMiddleware<NurLokal>();

app.MapGet("/api/zustand", () => new { bereit = true, demo = false });

app.Run();

public partial class Program;
