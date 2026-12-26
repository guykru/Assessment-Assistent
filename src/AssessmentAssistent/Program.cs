using System.Net;
using System.Text.Json.Serialization;
using AssessmentAssistent;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Api;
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

builder.Services.AddSingleton(db);
builder.Services.AddSingleton(RegelLader.Laden(regelordner));
builder.Services.AddTransient<Aktenablage>();
builder.Services.AddTransient<Importe>();
builder.Services.AddTransient<Bewertungen>();
builder.Services.AddTransient<Bearbeitungen>();
builder.Services.AddTransient<Einstellungen>();

var app = builder.Build();
app.UseMiddleware<NurLokal>();
app.UseMiddleware<Fehlermeldungen>();
app.UseDefaultFiles();
// Der Browser fragt immer nach: Nach einem Update darf keine alte Seite übrig bleiben.
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = a => a.Context.Response.Headers.CacheControl = "no-cache" });

app.MapGet("/api/zustand", () => new { bereit = true, demo = false });
AktenApi.Einbinden(app);
ImportApi.Einbinden(app);
BefundApi.Einbinden(app);

app.Run();

public partial class Program;
