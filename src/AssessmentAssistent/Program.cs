using System.Net;
using System.Text.Json.Serialization;
using AssessmentAssistent;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Api;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;

// Installiert liegen die Seiten neben dem Programm, beim Entwickeln im Projektordner.
var neben = Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot")) ? AppContext.BaseDirectory : null;
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = neben });

// Nur vom eigenen Gerät erreichbar. Die feste Angabe geht einer Adresse aus der Umgebung vor.
builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 5090));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true); // damit jede Ablehnung eine Meldung trägt

var ordner = builder.Configuration["Datenordner"] is { Length: > 0 } eigener ? eigener : Datenordner.Standard();
Datenordner.Anlegen(ordner);
var db = new Datenbank(Path.Combine(ordner, "akten.db"));
db.Anlegen();

var regelordner = builder.Configuration["Regelordner"] is { Length: > 0 } anderer ? anderer : Path.Combine(AppContext.BaseDirectory, "regeln");

var regeln = RegelLader.Laden(regelordner);
var demo = new DemoModus(db, ordner);

// Datenbank und Regeln gelten je Anfrage: Wird mitten in einer Anfrage umgeschaltet, arbeitet sie mit ihren Daten zu Ende.
builder.Services.AddSingleton(demo);
builder.Services.AddScoped(_ => demo.Aktuell);
builder.Services.AddScoped(s => s.GetRequiredService<Datenbank>().IstDemo ? DemoDaten.Regeln() : regeln);
builder.Services.AddTransient<Aktenablage>();
builder.Services.AddTransient<Importe>();
builder.Services.AddTransient<Bewertungen>();
builder.Services.AddTransient<Bearbeitungen>();
builder.Services.AddTransient<Einstellungen>();

var app = builder.Build();
if (demo.Fortsetzen() is { } meldung) app.Logger.LogWarning("{Meldung}", meldung);
app.UseMiddleware<NurLokal>();
app.UseMiddleware<Fehlermeldungen>();
app.UseDefaultFiles();
// Der Browser fragt immer nach: Nach einem Update darf keine alte Seite übrig bleiben.
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = a => a.Context.Response.Headers.CacheControl = "no-cache" });

DemoApi.Einbinden(app);
AktenApi.Einbinden(app);
ImportApi.Einbinden(app);
BefundApi.Einbinden(app);

app.Run();

public partial class Program;
