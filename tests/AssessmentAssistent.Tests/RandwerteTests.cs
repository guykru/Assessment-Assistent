using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

/// <summary>Beschädigte, aber gültige Angaben dürfen weder den Import noch eine Seite abbrechen.</summary>
public sealed class RandwerteTests
{
    [Theory]
    [InlineData("0001-01-01T00:00:00", 3)]
    [InlineData("9999-12-31T23:59:59", 3)]
    [InlineData("2026-12-01T00:00:00", int.MaxValue)]
    public async Task Import_und_Seiten_halten_stand(string datum, int anzahl)
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Erfunden AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        object Gruppe(string modul) => new { Quelle = "Application Error", Id = 1000, Stufe = "Fehler", Programm = "beispiel.exe", Modul = modul, Anzahl = anzahl, Erste = datum, Letzte = datum, Zeitpunkte = new[] { datum } };
        var zip = new ZipBauer().Bereich("W1", "ereignis", new
        {
            TageGewaehlt = 14, LetzterStart = datum, Von = datum, Bis = datum, Gruppen = new[] { Gruppe("a.dll"), Gruppe("b.dll") },
            Protokolle = new[] { new { Name = "Application", Lesbar = true, TageGelesen = 14, AeltesterEintrag = "2026-12-01T00:00:00" } },
            Quellen = new[] { new { Quelle = "Application Error", Ids = new[] { 1000 }, Protokoll = "Application", Gelesen = true } },
        }).Bauen();
        Assert.True((await c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(zip))).IsSuccessStatusCode);
        foreach (var seite in new[] { "kopf", "befunde", "ki", "uebersicht", "ereignisse" })
            Assert.NotEqual(HttpStatusCode.InternalServerError, (await c.GetAsync($"/api/akten/{id}/{seite}")).StatusCode);
    }
}
