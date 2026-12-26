using System.Net;
using System.Text.Json.Serialization;
using AssessmentAssistent;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Api;

var builder = WebApplication.CreateBuilder(args);

// Nur vom eigenen Gerät erreichbar. Die feste Angabe geht einer Adresse aus der Umgebung vor.
builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 5090));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var ordner = builder.Configuration["Datenordner"] is { Length: > 0 } eigener ? eigener : Datenordner.Standard();
Datenordner.Anlegen(ordner);
var db = new Datenbank(Path.Combine(ordner, "akten.db"));
db.Anlegen();

builder.Services.AddSingleton(db);
builder.Services.AddTransient<Aktenablage>();

var app = builder.Build();
app.UseMiddleware<NurLokal>();
app.Use(async (ctx, weiter) =>
{
    try { await weiter(ctx); }
    catch (Abgelehnt e) when (!ctx.Response.HasStarted)
    {
        ctx.Response.StatusCode = e.Status;
        await ctx.Response.WriteAsJsonAsync(new { fehler = e.Message });
    }
});

app.MapGet("/api/zustand", () => new { bereit = true, demo = false });
AktenApi.Einbinden(app);

app.Run();

public partial class Program;
