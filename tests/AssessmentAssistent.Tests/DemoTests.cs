using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Auf dem eigenen Gerät und im Container schreibt SQLite verschieden, deshalb läuft alles zweimal.</summary>
public sealed class DemoTests() : DemoTestsBasis("wal");
public sealed class DemoImContainerTests() : DemoTestsBasis("truncate");

public abstract class DemoTestsBasis : IDisposable
{
    private readonly TestDatenbank _test;
    private readonly string _ordner;
    private readonly DemoModus _demo;

    protected DemoTestsBasis(string journal)
    {
        _test = new(journal);
        _ordner = Path.GetDirectoryName(_test.Db.Datei)!;
        _demo = Neu();
    }

    public void Dispose() => _test.Dispose();

    private DemoModus Neu() => new(_test.Db, _ordner);

    private string[] Dateien() => Directory.Exists(Path.Combine(_ordner, "demo")) ? Directory.GetFiles(Path.Combine(_ordner, "demo"), "demo-*") : [];

    private static IReadOnlyList<Akte> Kunden(DemoModus d) => new Aktenablage(d.Aktuell).Alle();

    private static IReadOnlyList<Befund> Befunde(DemoModus d, string kunde) =>
        new Bearbeitungen(d.Aktuell).Befunde(Kunden(d).Single(a => a.Name == kunde).Id);

    /// <summary>Inhalt aller Tabellen ausser den Einstellungen. Dort steht der Merker, dass die Demo läuft.</summary>
    private string Inhalt()
    {
        var text = new StringBuilder();
        using var v = _test.Db.Oeffnen();
        foreach (var t in _test.Tabellen().Except(["einstellung"]).Order())
            foreach (var zeile in v.Lies($"SELECT * FROM {t}", r => string.Join("|", Enumerable.Range(0, r.FieldCount).Select(i => r.GetValue(i)))))
                text.Append(t).Append(':').AppendLine(zeile);
        return text.ToString();
    }

    [Fact]
    public void Demo_laesst_echte_Daten_unberuehrt()
    {
        new Aktenablage(_test.Db).Anlegen("Echt AG");
        var vorher = Inhalt();
        _demo.Einschalten();
        Assert.True(_demo.Aktiv);
        Assert.NotNull(_demo.Seit);
        var akten = new Aktenablage(_demo.Aktuell);
        Assert.DoesNotContain("Echt AG", akten.Alle().Select(a => a.Name));
        akten.Loeschen(akten.Anlegen("Neu in der Demo").Id);
        akten.Loeschen(akten.Alle()[0].Id);
        _demo.Beenden();
        Assert.Equal(vorher, Inhalt());
        Assert.Equal((false, null), (_demo.Aktiv, _demo.Seit));
        Assert.Equal(["Echt AG"], Kunden(_demo).Select(a => a.Name));
        Assert.Equal(0, _test.Zahl("SELECT COUNT(*) FROM einstellung"));
    }

    [Fact]
    public void Demo_bringt_vier_Kunden()
    {
        _demo.Einschalten();
        Assert.Equal([("Beispiel AG", Aktenstand.ImportOffen), ("Demo GmbH", Aktenstand.Abgeschlossen), ("Muster AG", Aktenstand.InBewertung), ("Test AG", Aktenstand.BerichtBereit)],
            Kunden(_demo).Select(a => (a.Name, a.Stand)));
    }

    [Fact]
    public void Demo_zeigt_alle_Ergebnisse()
    {
        _demo.Einschalten();
        var befunde = Befunde(_demo, "Muster AG");
        Assert.Equal(Enum.GetValues<Status>(), befunde.Select(b => b.Ergebnis.Status).Distinct().Order());
        Assert.Equal(Enum.GetValues<Schwere>(), befunde.Where(b => b.Ergebnis.Status == Status.Abweichend).Select(b => b.Ergebnis.Regel.Schwere).Distinct().Order());
        Assert.Contains(befunde, b => b.Akzeptiert);
        Assert.Contains(befunde, b => b.Ergebnis.Betroffen > 0 && b.Ergebnis.Betroffen < b.Ergebnis.Geprueft);
    }

    [Fact]
    public void Demo_ueberlebt_Neustart()
    {
        _demo.Einschalten();
        new Aktenablage(_demo.Aktuell).Anlegen("Neu in der Demo");
        var neu = Neu();
        Assert.Null(neu.Fortsetzen());
        Assert.Equal((true, _demo.Aktuell.Datei, _demo.Seit), (neu.Aktiv, neu.Aktuell.Datei, neu.Seit));
        Assert.Contains("Neu in der Demo", Kunden(neu).Select(a => a.Name));
    }

    [Fact]
    public void Ohne_Demo_aendert_ein_Neustart_nichts()
    {
        Assert.Null(_demo.Fortsetzen());
        Assert.False(_demo.Aktiv);
    }

    [Fact]
    public void Halb_aufgebaute_Demo_wird_neu_gebaut()
    {
        _demo.Einschalten();
        var alt = _demo.Aktuell;
        using (var v = alt.Oeffnen())
        {
            v.Fuehre("DELETE FROM einstellung");
            v.Fuehre("DELETE FROM akte");
        }
        var neu = Neu();
        neu.Fortsetzen();
        Assert.NotEqual(alt.Datei, neu.Aktuell.Datei);
        Assert.Equal(4, Kunden(neu).Count);
        Assert.False(File.Exists(alt.Datei));
    }

    [Fact]
    public void Unlesbare_Demo_verhindert_den_Start_nicht()
    {
        _demo.Einschalten();
        File.WriteAllText(_demo.Aktuell.Datei, "Das ist keine Datenbank, sondern nur ein langer Text ohne Bedeutung.");
        var neu = Neu();
        Assert.Contains("Demo-Modus", neu.Fortsetzen());
        Assert.False(neu.Aktiv);
        Assert.Empty(Dateien());
    }

    [Fact]
    public void Beenden_loescht_die_Datei()
    {
        _demo.Einschalten();
        Assert.NotEmpty(Dateien());
        var alt = _demo.Aktuell;
        _demo.Beenden();
        Assert.Empty(Dateien());
        // Eine noch laufende Anfrage darf die gelöschte Datei nicht leer wieder anlegen.
        Assert.ThrowsAny<Exception>(() => alt.Oeffnen());
        Assert.Empty(Dateien());
    }

    [Fact]
    public void Zuruecksetzen_stellt_den_Anfang_wieder_her()
    {
        _demo.Einschalten();
        var akten = new Aktenablage(_demo.Aktuell);
        akten.Anlegen("Neu in der Demo");
        akten.Loeschen(akten.Alle().Single(a => a.Name == "Muster AG").Id);
        _demo.Zuruecksetzen();
        Assert.Equal(["Beispiel AG", "Demo GmbH", "Muster AG", "Test AG"], Kunden(_demo).Select(a => a.Name));
        Assert.Single(Dateien(), d => d.EndsWith(".db", StringComparison.Ordinal));
    }

    [Fact]
    public void Umschalten_im_falschen_Zustand_wird_abgelehnt()
    {
        Assert.Equal(409, Assert.Throws<Abgelehnt>(_demo.Beenden).Status);
        Assert.Equal(409, Assert.Throws<Abgelehnt>(_demo.Zuruecksetzen).Status);
        _demo.Einschalten();
        Assert.Equal(409, Assert.Throws<Abgelehnt>(_demo.Einschalten).Status);
    }

    [Fact]
    public void Beispielregeln_sind_gekennzeichnet()
    {
        var satz = DemoDaten.Regeln();
        Assert.Empty(satz.Fehler);
        Assert.True(satz.Regeln.Count >= 12);
        Assert.Equal("Demo", satz.Stand);
        Assert.All(satz.Regeln, r =>
        {
            Assert.StartsWith("DEMO-", r.Id);
            Assert.EndsWith("(Beispiel, keine geprüfte Regel)", r.Begruendung);
        });
        Assert.Equal(["defender", "ereignis", "fslogix", "version"], satz.Regeln.Select(r => r.Bereich).Distinct().Order());
    }

    [Fact]
    public void Muster_AG_zeigt_Ereignisse()
    {
        _demo.Einschalten();
        var absturz = Befunde(_demo, "Muster AG").Single(b => b.Ergebnis.Regel.Id == "DEMO-EVT-001").Ergebnis;
        Assert.Equal([new("OUTLOOK.EXE", "beispiel-addin.dll", "0xC0000005", 23, 4)], absturz.Auffaellig!);
        Assert.All(["DEMO-EVT-002", "DEMO-EVT-003"], id => Assert.Equal(Status.Abweichend, Befunde(_demo, "Muster AG").Single(b => b.Ergebnis.Regel.Id == id).Ergebnis.Status));

        var worker = new Import.Importe(_demo.Aktuell).Daten(Kunden(_demo).Single(a => a.Name == "Muster AG").Id);
        Assert.Equal([14, 9, 9, 14, 14], Ereignisse.Zeitraeume(worker).Select(z => (int)z.TageGelesen!));
        Assert.Equal([new("Microsoft-Windows-DistributedCOM", 10016, "Warnung", 412, 5), new("Application Hang", 1002, "Fehler", 7, 2), new("Beispiel-Fachanwendung", 300, "Fehler", 4, 1)],
            Ereignisse.OhneGeprueft(DemoDaten.Regeln(), worker));
    }

    [Fact]
    public async Task Beispielregeln_nur_in_der_Demo()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        async Task<JsonElement> Hole(string pfad) => await c.GetFromJsonAsync<JsonElement>("/api/" + pfad);
        async Task Schalte(string was) => Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync("/api/demo/" + was, null)).StatusCode);
        await c.PostAsJsonAsync("/api/akten", new { name = "Echt AG" });
        var vorher = await Hole("regeln");
        Assert.False((await Hole("demo")).GetProperty("aktiv").GetBoolean());

        await Schalte("ein");
        Assert.True((await Hole("zustand")).GetProperty("demo").GetBoolean());
        Assert.True((await Hole("regeln")).GetProperty("anzahl").GetInt32() >= 12);
        var muster = (await Hole("akten")).EnumerateArray().Single(a => a.GetProperty("name").GetString() == "Muster AG").GetProperty("id").GetInt64();
        // Auch eine neue Bewertung in der Demo nutzt die Beispielregeln.
        (await c.PostAsync($"/api/akten/{muster}/bewerten", null)).EnsureSuccessStatusCode();
        Assert.All((await Hole($"akten/{muster}/befunde")).GetProperty("befunde").EnumerateArray(),
            b => Assert.StartsWith("DEMO-", b.GetProperty("regel").GetProperty("id").GetString()));

        await Schalte("zurueck");
        await Schalte("aus");
        Assert.False((await Hole("zustand")).GetProperty("demo").GetBoolean());
        Assert.Equal(vorher.GetRawText(), (await Hole("regeln")).GetRawText());
        Assert.Equal("Echt AG", Assert.Single((await Hole("akten")).EnumerateArray()).GetProperty("name").GetString());
        Assert.DoesNotContain(RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln")).Regeln, r => r.Id.StartsWith("DEMO-", StringComparison.Ordinal));
    }
}
