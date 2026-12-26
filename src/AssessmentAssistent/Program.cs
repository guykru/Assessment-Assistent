using System.Net;
using System.Text.Json.Serialization;
using AssessmentAssistent;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Api;
using AssessmentAssistent.Import;

var builder = WebApplication.CreateBuilder(args);

// Nur vom eigenen Gerät erreichbar. Die feste Angabe geht einer Adresse aus der Umgebung vor.
builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 5090));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true); // damit jede Ablehnung eine Meldung trägt

var ordner = builder.Configuration["Datenordner"] is { Length: > 0 } eigener ? eigener : Datenordner.Standard();
Datenordner.Anlegen(ordner);
var db = new Datenbank(Path.Combine(ordner, "akten.db"));
db.Anlegen();

builder.Services.AddSingleton(db);
builder.Services.AddTransient<Aktenablage>();
builder.Services.AddTransient<Importe>();

var app = builder.Build();
app.UseMiddleware<NurLokal>();
app.UseMiddleware<Fehlermeldungen>();

app.MapGet("/api/zustand", () => new { bereit = true, demo = false });
AktenApi.Einbinden(app);
ImportApi.Einbinden(app);

app.Run();

public partial class Program;
