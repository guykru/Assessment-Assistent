using System.Text.Json.Serialization;
using AssessmentAssistent;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Anleitungen;
using AssessmentAssistent.Api;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sammler;
using AssessmentAssistent.Sicherheit;
using AssessmentAssistent.Start;
using AssessmentAssistent.Updates;
using AssessmentAssistent.Weitergabe;

// Ohne Angabe ist es der Klick auf das Symbol. Mit «dienst» läuft die App selbst, «beenden» ruft das Setup von Windows auf.
if (args is [] or ["beenden"])
{
    var daten = Environment.GetEnvironmentVariable("Datenordner") is { Length: > 0 } d ? d : Datenordner.Standard();
    Datenordner.Anlegen(daten);
    var starter = new Starter(new Systemzugriff(daten), daten, TimeSpan.FromSeconds(20), Macinstallierer.ImTemporaerenOrdner(AppContext.BaseDirectory));
    return args is [] ? starter.Ausfuehren() : starter.Beenden();
}

if (args is ["signiere", ..])
    return Signierbefehl.Ausfuehren(args, Environment.GetEnvironmentVariable(Signierbefehl.Variable), Console.Out, Vertrauen.Eingebaut);

if (args is ["sicherheitsliste", ..])
    return Listenbau.Ausfuehren(args, Path.Combine(Programm.Ordner, "listen"), Console.Out, DateTime.UtcNow);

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
// Nur das eigene Protokoll: Unter Windows ginge sonst jede Warnung auch ins Ereignisprotokoll, das andere Benutzer lesen.
builder.Logging.ClearProviders().AddProvider(protokoll);
var db = new Datenbank(Path.Combine(ordner, "akten.db")) { Journal = umgebung.Journal };
try
{
    db.Anlegen();
    db.HoleBereinigenNach();
    Aktenweitergabe.EntferneReste(ordner);
}
catch (Abgelehnt e)
{
    // Der Starter zeigt den Grund im Browser, siehe Starter.cs.
    File.WriteAllText(Path.Combine(ordner, Starter.Grunddatei), e.Message);
    return 1;
}

var regelordner = builder.Configuration["Regelordner"] is { Length: > 0 } anderer ? anderer : Path.Combine(Programm.Ordner, "regeln");

var listenordner = builder.Configuration["Listenordner"] is { Length: > 0 } andere ? andere : Path.Combine(Programm.Ordner, "listen");
var listen = Listen.Laden(listenordner);
var regeln = RegelLader.Laden(regelordner) with { HoheRollen = listen.Rollennamen, Listen = listen };
var anleitungen = AnleitungLader.Laden(Path.Combine(Programm.Ordner, "anleitungen"));
var produkte = Produkte.Laden(listenordner);
var demo = new DemoModus(db, ordner);

// Datenbank und Regeln gelten je Anfrage: Wird mitten in einer Anfrage umgeschaltet, arbeitet sie mit ihren Daten zu Ende.
builder.Services.AddSingleton(umgebung);
builder.Services.AddSingleton(new Zugang(ordner));
builder.Services.AddSingleton<Zugangsseite>();
builder.Services.AddSingleton(demo);
builder.Services.AddSingleton(listen);
builder.Services.AddSingleton(new Namensliste(BekannteNamen.Lade(listenordner, regeln.Ereignisquellen)));
builder.Services.AddSingleton<Schreibsperre>();
builder.Services.AddSingleton<Updatedienst>();
builder.Services.AddSingleton(_ => new GitHubLader(GitHubLader.NeuerClient()));
builder.Services.AddSingleton<GitHubReleases>();
builder.Services.AddSingleton(s => new Listenablage(ordner, produkte, s.GetRequiredService<GitHubLader>()));
builder.Services.AddSingleton(Updatequelle.Eigene(umgebung));
builder.Services.AddKeyedSingleton(Schluesselart.Ki.Name, Schluesselart.Ki.Ablage(ordner));
builder.Services.AddSingleton<IKiDienst>(s => new KiDienst(KiDienst.NeuerClient(), s.GetRequiredKeyedService<ISchluesselablage>(Schluesselart.Ki.Name), KiDienst.Adresse));
builder.Services.AddSingleton<IInstallierer>(
    OperatingSystem.IsWindows() ? new Windowsinstallierer()
    : OperatingSystem.IsMacOS() ? new Macinstallierer(AppContext.BaseDirectory)
    : new KeinInstallierer(umgebung.ImContainer));
#if DEBUG
Probe.Einrichten(builder.Services, builder.Configuration, Updatequelle.Eigene(umgebung), (lader, adresse) => new(ordner, produkte, lader, adresse));
#endif
builder.Services.AddScoped(_ => demo.Aktuell);
builder.Services.AddScoped(s => s.GetRequiredService<Datenbank>().IstDemo ? DemoDaten.Regeln() : regeln with { Programme = s.GetRequiredService<Listenablage>().Grundlage });
builder.Services.AddScoped(s => s.GetRequiredService<Datenbank>().IstDemo ? DemoDaten.Anleitungen(anleitungen) : anleitungen);
builder.Services.AddTransient<Aktenablage>();
builder.Services.AddTransient<Importe>();
builder.Services.AddTransient<Bewertungen>();
builder.Services.AddTransient<Bearbeitungen>();
builder.Services.AddTransient<Behebungen>();
builder.Services.AddTransient<Kontrollauftraege>();
builder.Services.AddTransient<Uebersicht>();
builder.Services.AddTransient<Vergleiche>();
builder.Services.AddTransient<Warnungen>();
builder.Services.AddTransient<Einstellungen>();
builder.Services.AddTransient<KiHinweise>();
builder.Services.AddTransient<KiAnalysen>();
builder.Services.AddTransient<KiZustimmungen>();
builder.Services.AddTransient<KiEinstieg>();
builder.Services.AddTransient<KiUebertragungen>();
builder.Services.AddTransient<Berichtssammler>();
builder.Services.AddTransient<Berichtsliste>();
builder.Services.AddTransient<Praesentationssammler>();
builder.Services.AddTransient<Plansammler>();
builder.Services.AddTransient<Aktenweitergabe>();
builder.Services.AddTransient<Berichtswahl>();
builder.Services.AddSingleton<KiWarteschlange>();
builder.Services.AddSingleton(new Sammlerpaket(Path.Combine(Programm.Ordner, "sammler")));

var app = builder.Build();
if (demo.Fortsetzen() is { } meldung) app.Logger.LogWarning("{Meldung}", meldung);
app.Services.GetRequiredService<Updatedienst>().NachStart();
app.UseMiddleware<NurLokal>();
app.UseMiddleware<Fehlermeldungen>();
app.UseMiddleware<Zugangswache>();
app.UseMiddleware<Bestandswache>();
app.UseMiddleware<Schreibwache>();
app.UseDefaultFiles();
// Der Browser fragt immer nach: Nach einem Update darf keine alte Seite übrig bleiben.
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = a => a.Context.Response.Headers.CacheControl = "no-cache" });

ProgrammApi.Einbinden(app);
ZugangApi.Einbinden(app);
DemoApi.Einbinden(app);
AktenApi.Einbinden(app);
UebersichtApi.Einbinden(app);
VergleichApi.Einbinden(app);
BerichtApi.Einbinden(app);
ImportApi.Einbinden(app);
BefundApi.Einbinden(app);
AnleitungApi.Einbinden(app);
EreignisApi.Einbinden(app);
UmgebungApi.Einbinden(app);
VerbindungApi.Einbinden(app);
KontrolleApi.Einbinden(app);
BetriebApi.Einbinden(app);
ProgrammeApi.Einbinden(app);
ApplikationenApi.Einbinden(app);
KiApi.Einbinden(app);
EinstellungenApi.Einbinden(app);
SammlerApi.Einbinden(app);
UpdateApi.Einbinden(app);
SicherheitslisteApi.Einbinden(app);
WeitergabeApi.Einbinden(app);

app.Run();
return 0;

public partial class Program;
