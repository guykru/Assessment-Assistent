using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Tests;

public sealed class AktenTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly Aktenablage _akten;

    public AktenTests() => _akten = new(_test.Db);

    public void Dispose() => _test.Dispose();

    [Fact]
    public void Anlegen_und_finden()
    {
        var a = _akten.Anlegen("  Muster AG ");
        Assert.Equal(("Muster AG", Aktenstand.ImportOffen, null), (a.Name, a.Stand, a.DatenVom));
        Assert.Equal(DateTimeKind.Utc, a.Erstellt.Kind);
        Assert.Equal(a, _akten.Finde(a.Id));
        Assert.Null(_akten.Finde(a.Id + 1));
    }

    [Fact]
    public void Alle_sind_nach_Name_geordnet()
    {
        foreach (var n in new[] { "beta AG", "Alpha AG", "Gamma AG" }) _akten.Anlegen(n);
        Assert.Equal(["Alpha AG", "beta AG", "Gamma AG"], _akten.Alle().Select(a => a.Name));
    }

    [Theory]
    [InlineData("Muster AG", "muster ag")]
    [InlineData("Zürcher Übung", "ZÜRCHER ÜBUNG")]
    public void Name_ist_eindeutig(string erster, string zweiter)
    {
        _akten.Anlegen(erster);
        var e = Assert.Throws<Abgelehnt>(() => _akten.Anlegen(zweiter));
        Assert.Equal((409, "Diesen Kunden gibt es schon."), (e.Status, e.Message));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Leerer_Name_wird_abgelehnt(string? name) =>
        Assert.Equal(400, Assert.Throws<Abgelehnt>(() => _akten.Anlegen(name!)).Status);

    [Fact]
    public void Zu_langer_Name_wird_abgelehnt() =>
        Assert.Equal(400, Assert.Throws<Abgelehnt>(() => _akten.Anlegen(new string('x', 201))).Status);

    [Fact]
    public void Name_mit_Sonderzeichen() =>
        Assert.Equal("O'Hara & Söhne <AG>", _akten.Finde(_akten.Anlegen("O'Hara & Söhne <AG>").Id)!.Name);

    [Fact]
    public void Stand_wird_gespeichert()
    {
        var a = _akten.Anlegen("Muster AG");
        _akten.SetzeStand(a.Id, Aktenstand.Abgeschlossen);
        Assert.Equal(Aktenstand.Abgeschlossen, _akten.Finde(a.Id)!.Stand);
    }

    [Theory]
    [InlineData("wal")]
    [InlineData("truncate")]
    public void Loeschen_entfernt_alles(string journal)
    {
        using var test = new TestDatenbank(journal);
        var akten = new Aktenablage(test.Db);
        var a = akten.Anlegen("CTX-GEHEIM Kunde");
        var andere = akten.Anlegen("Muster AG");
        test.Fuehre($"""
            INSERT INTO import(id, akte_id, modus, sha256, beginn, tage, administrator, importiert) VALUES(1, {a.Id}, 'Worker', 'CTX-GEHEIM', '', 14, 1, '');
            INSERT INTO system(id, import_id, name) VALUES(1, 1, 'CTX-GEHEIM');
            INSERT INTO bereich(system_id, name, status, grund, nicht_lesbar) VALUES(1, 'CTX-GEHEIM', '', '', '');
            INSERT INTO rohdatei(import_id, system_id, pfad, inhalt) VALUES(1, 1, 'x', CAST('CTX-GEHEIM' AS BLOB)), (1, NULL, 'y', CAST('CTX-GEHEIM' AS BLOB));
            INSERT INTO bewertung(id, akte_id, am, regelstand, regeln_sha256, schwellen) VALUES(1, {a.Id}, '', '', 'CTX-GEHEIM', '');
            INSERT INTO ergebnis(bewertung_id, regel_id, inhalt) VALUES(1, 'X', 'CTX-GEHEIM');
            INSERT INTO bearbeitung(akte_id, regel_id, titel) VALUES({a.Id}, 'X', 'CTX-GEHEIM');
            INSERT INTO ki_hinweis(akte_id, quelle, ereignis_id, ursache, empfehlung, modell, am) VALUES({a.Id}, 'CTX-GEHEIM', 1, 'CTX-GEHEIM', '', '', '');
            INSERT INTO bericht(akte_id, art, format, am, pruefsumme) VALUES({a.Id}, 'Voll', 'pdf', '', 'CTX-GEHEIM');
            INSERT INTO auswahl(akte_id, platz, regel_id) VALUES({a.Id}, 1, 'CTX-GEHEIM');
            """);

        akten.Loeschen(a.Id);

        foreach (var tabelle in test.Tabellen().Except(["akte", "einstellung"])) Assert.Equal(0, test.Zahl($"SELECT COUNT(*) FROM {tabelle}"));
        Assert.Equal([andere], akten.Alle());
        foreach (var datei in Directory.GetFiles(Path.GetDirectoryName(test.Db.Datei)!))
        {
            using var s = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var m = new MemoryStream();
            s.CopyTo(m);
            Assert.DoesNotContain("CTX-GEHEIM", Encoding.Latin1.GetString(m.ToArray()));
        }
    }

    [Fact]
    public void Unbekannte_Akte_laesst_sich_nicht_loeschen() =>
        Assert.Equal(404, Assert.Throws<Abgelehnt>(() => _akten.Loeschen(99)).Status);

    [Fact]
    public async Task Schnittstelle_legt_an_listet_und_loescht()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var neu = await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" });
        Assert.Equal(HttpStatusCode.Created, neu.StatusCode);
        var akte = await neu.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ImportOffen", akte.GetProperty("stand").GetString());
        var id = akte.GetProperty("id").GetInt64();

        var doppelt = await c.PostAsJsonAsync("/api/akten", new { name = "muster ag" });
        Assert.Equal(HttpStatusCode.Conflict, doppelt.StatusCode);
        Assert.Equal("Diesen Kunden gibt es schon.", (await doppelt.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fehler").GetString());

        Assert.Equal(1, (await c.GetFromJsonAsync<JsonElement>("/api/akten")).GetArrayLength());
        Assert.Equal("Muster AG", (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}")).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/akten/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/akten/{id}")).StatusCode);
    }
}
