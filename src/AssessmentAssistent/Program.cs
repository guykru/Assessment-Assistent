using System.Text.Json.Serialization;
using AssessmentAssistent;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Api;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;
using AssessmentAssistent.Updates;

// Ohne Angabe ist es der Klick auf das Symbol. Mit «dienst» läuft die App selbst, «beenden» ruft das Setup von Windows auf.
if (args is [] or ["beenden"])
{
    var daten = Environment.GetEnvironmentVariable("Datenordner") is { Length: > 0 } d ? d : Datenordner.Standard();
    Datenordner.Anlegen(daten);
    var starter = new Starter(new Systemzugriff(daten), daten, TimeSpan.FromSeconds(20));
    return args is [] ? starter.Ausfuehren() : starter.Beenden();
}

if (args is ["signiere", ..])
    return Signierbefehl.Ausfuehren(args, Environment.GetEnvironmentVariable(Signierbefehl.Variable), Console.Out, Vertrauen.Eingebaut);

// Installiert liegen die Seiten neben dem Programm, beim Entwickeln im Projektordner.
var neben = Directory.Exists(Path.Combine(Programm.Ordner, "wwwroot")) ? Programm.Ordner : null;
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [.. args.Where(a => a != "dienst")], ContentRootPath = neben });

var umgebung = Umgebung.Lesen(AppContext.BaseDirectory);

// Nur vom eigenen Gerät erreichbar. Die feste Angabe geht einer Adresse aus der Umgebung vor.
builder.WebHost.ConfigureKestrel(k => k.Listen(umgebung.Lauscht));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true); // damit jede Ablehnung eine Meldung trägt

var ordner = builder.Configuration["Datenordner"] is { Length: > 0 } eigener ? eigener : Datenordner.Standard();
Datenordner.Anlegen(ordner);
var protokoll = new Protokoll(ordner);
if (args.Contains("dienst")) AppDomain.CurrentDomain.UnhandledException += (_, e) => protokoll.Schreibe("Die App ist abgebrochen.", e.ExceptionObject as Exception);
builder.Logging.AddProvider(protokoll);
var db = new Datenbank(Path.Combine(ordner, "akten.db")) { Journal = umgebung.Journal };
db.Anlegen();

var regelordner = builder.Configuration["Regelordner"] is { Length: > 0 } anderer ? anderer : Path.Combine(Programm.Ordner, "regeln");

var regeln = RegelLader.Laden(regelordner);
var demo = new DemoModus(db, ordner);

// Datenbank und Regeln gelten je Anfrage: Wird mitten in einer Anfrage umgeschaltet, arbeitet sie mit ihren Daten zu Ende.
builder.Services.AddSingleton(umgebung);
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

ProgrammApi.Einbinden(app);
DemoApi.Einbinden(app);
AktenApi.Einbinden(app);
ImportApi.Einbinden(app);
BefundApi.Einbinden(app);

app.Run();
return 0;

public partial class Program;
