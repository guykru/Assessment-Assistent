using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class WarnungenTests : IDisposable
{
    private static readonly DateOnly Heute = DateOnly.FromDateTime(DateTime.Now), Lesetag = Heute.AddDays(-30);
    private readonly TestDatenbank _test = new();
    private readonly Aktenablage _akten;
    private readonly Importe _importe;
    private readonly Warnungen _warnungen;

    public WarnungenTests() => (_akten, _importe, _warnungen) = (new(_test.Db), new(_test.Db), new(_test.Db, new(_test.Db), new(_test.Db)));

    public void Dispose() => _test.Dispose();

    private static Produkt P(string id, string name, string weg = "automatisch") => new(id, name, "programm", [name], [], "Beispiel", weg, weg == "hinweis" ? "Erfundener Grund" : null, null, ["example.com"], []);

    private static readonly Produkt[] Produkte = [P("PRG-001", "Beispiel Browser"), P("PRG-002", "Beispiel Viewer"), P("PRG-003", "Beispiel Player", "hinweis")];

    private static Luecke L(int nr, string bis, int tageHer, decimal cvss = 7.5m, bool ausgenutzt = false) =>
        new($"CVE-0000-{nr:0000}", [new(Versionsbereich.Lies(null, bis, false)!, bis)], ausgenutzt, Heute.AddDays(-tageHer), "https://example.com/a", Heute, cvss);

    private static Programmgrundlage G(params (string Id, Luecke[] Luecken)[] stand) => new(Produkte, new(1, DateTime.UtcNow, "Erfunden",
        [.. Produkte.Select(p => new Produktstand(p.Id, stand.FirstOrDefault(s => s.Id == p.Id).Luecken ?? [], [], p.Id == "PRG-002" ? [new(Produktversion.Lies("9.0")!)] : []))]), "AB");

    private static byte[] Zip(IEnumerable<string> systeme, params (string Name, string Version)[] programme) => systeme.Aggregate(new ZipBauer().Beginn(Lesetag.ToString("yyyy-MM-dd") + "T09:00:00"), (b, s) => b.Bereich(s, "version", new
    {
        Windows = new { ProductName = "Windows Server 2022", InstallationType = "Server" }, Office = new { }, Updates = Array.Empty<string>(),
        Programme = programme.Select(p => new { p.Name, p.Version, Hersteller = "Beispiel", Bit32 = false }),
    })).Bauen();

    private long Kunde(string name, Programmgrundlage? g, params (string Name, string Version)[] programme)
    {
        var id = _akten.Anlegen(name).Id;
        _importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(Zip(["CTX-W001"], programme))), false);
        if (g is not null) new Bewertungen(_test.Db).Bewerten(id, new("0.4", [], []) { Programme = g });
        return id;
    }

    [Fact]
    public void Nach_dem_Lesen_bekannt_geworden_warnt_ohne_Befund()
    {
        var g = G(("PRG-001", [L(1, "2.0", 60), L(2, "3.0", 20)]), ("PRG-002", [L(3, "8.0", 20, 9.8m)]));
        Kunde("Muster AG", g, ("Beispiel Browser", "1.0"), ("Beispiel Viewer", "7.0"), ("Beispiel Fachanwendung", "1"), ("Beispiel Player", "1"));
        var k = Assert.Single(_warnungen.JeKunde(g));
        Assert.Equal(("Muster AG", 4, 2, (string?)null), (k.Kunde, k.Applikationen, k.NichtPruefbar, k.Grund));
        Assert.Equal([("Beispiel Viewer", "8.0", 1, 1, false, (Schwere?)Schwere.Hoch), ("Beispiel Browser", "3.0", 2, 1, true, Schwere.Mittel)],
            k.Warnungen.Select(w => (w.Name, w.BehobenAb, w.Luecken, w.SeitDemLesen, w.ImBefund, w.Schwere)));
    }

    /// <summary>Das gemerkte Ergebnis darf keinen Kunden überleben und keine Änderung verpassen.</summary>
    [Fact]
    public void Aenderungen_gelten_sofort()
    {
        var g = G(("PRG-001", [L(1, "2.0", 60)]));
        var id = Kunde("Muster AG", null, ("Beispiel Browser", "1.0"));
        Assert.False(_warnungen.JeKunde(g).Single().Warnungen.Single().ImBefund);
        new Bewertungen(_test.Db).Bewerten(id, new("0.4", [], []) { Programme = g });
        Assert.True(_warnungen.JeKunde(g).Single().Warnungen.Single().ImBefund);
        Assert.Empty(_warnungen.JeKunde(G() with { Pruefsumme = "CD" }).Single().Warnungen);
        _akten.Umbenennen(id, "Neuer Name");
        Assert.Equal("Neuer Name", _warnungen.JeKunde(g).Single().Kunde);
        _importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(Zip(["CTX-W001"], ("Beispiel Browser", "2.0")))), true);
        Assert.Empty(_warnungen.JeKunde(g).Single().Warnungen);
        _akten.Loeschen(id);
        Assert.Empty(_warnungen.JeKunde(g));
    }

    [Fact]
    public void In_der_Frist_warnt_ohne_Schwere()
    {
        var g = G(("PRG-001", [L(1, "2.0", 3)]));
        Kunde("Muster AG", g, ("Beispiel Browser", "1.0"));
        Assert.Null(Assert.Single(Assert.Single(_warnungen.JeKunde(g)).Warnungen).Schwere);
    }

    [Fact]
    public void Reihenfolge_und_Kunden_ohne_Warnung()
    {
        var g = G(("PRG-001", [L(1, "2.0", 60)]), ("PRG-002", [L(2, "8.0", 60, ausgenutzt: true)]));
        Kunde("A Ohne", g, ("Beispiel Browser", "2.0"));
        Kunde("B Mittel", g, ("Beispiel Browser", "1.0"));
        Kunde("C Hoch", g, ("Beispiel Viewer", "7.0"));
        _akten.SetzeStand(Kunde("D Zu", g, ("Beispiel Viewer", "7.0")), Aktenstand.Abgeschlossen);
        _akten.Anlegen("E Leer");
        Assert.Equal(["C Hoch", "B Mittel", "A Ohne", "E Leer"], _warnungen.JeKunde(g).Select(k => k.Kunde));
        Assert.Equal("Es ist kein Worker und kein Server gelesen", _warnungen.JeKunde(g)[3].Grund);
        Assert.All(_warnungen.JeKunde(new(Produkte, null, null)).Take(3), k => Assert.Equal((0, "Es ist keine Sicherheitsliste geladen"), (k.Warnungen.Count, k.Grund)));
    }

    /// <summary>Auch ein Produkt der Liste kann ohne Aussage bleiben. Es zählt dann nicht als geprüft.</summary>
    [Fact]
    public void Produkt_der_Liste_ohne_Aussage_zaehlt_als_nicht_pruefbar()
    {
        var g = G(("PRG-001", [L(1, "2.0", 60)]));
        var id = Kunde("Muster AG", g, ("Beispiel Browser", "ohne Nummer"), ("Beispiel Viewer", "7.0"));
        Assert.Equal((2, 1), _warnungen.JeKunde(g).Select(k => (k.Applikationen, k.NichtPruefbar)).Single());
        Assert.Equal(1, _warnungen.DerAkte(id, g).Count(a => a.Aussage == Aussage.NichtPruefbar));
    }

    /// <summary>Was nicht gelesen ist, darf nicht wie «ohne Warnung» aussehen.</summary>
    [Fact]
    public void Nicht_gelesene_Systeme_sind_genannt()
    {
        var id = _akten.Anlegen("Muster AG").Id;
        _importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(new ZipBauer().Bereich("CTX-W001", "version", new { Programme = new[] { new { Name = "Beispiel Browser", Version = "2.0", Hersteller = "Beispiel" } } })
            .Bereich("CTX-W002", "version", null, "nicht gelesen", "Zugriff verweigert").Bauen())), false);
        Assert.Equal(["CTX-W002"], Assert.Single(_warnungen.JeKunde(G())).NichtGelesen);
        var leer = _akten.Anlegen("Test AG").Id;
        _importe.Importieren(leer, SammlerZip.Lesen(new MemoryStream(new ZipBauer().Bereich("CTX-W009", "version", null, "nicht gelesen", "Zugriff verweigert").Bauen())), false);
        Assert.Equal("Die Programme sind nicht gelesen", _warnungen.JeKunde(G()).Single(k => k.Kunde == "Test AG").Grund);
    }

    [Fact]
    public void Alle_zaehlt_Kunden_und_nennt_Gruende()
    {
        var g = G();
        Kunde("Muster AG", g, ("Beispiel Viewer", "7.0"), ("Beispiel Player", "1"), ("Beispiel Fachanwendung 1", "1"));
        _akten.SetzeStand(Kunde("Demo GmbH", g, ("Beispiel Viewer", "8.0")), Aktenstand.Abgeschlossen);
        _test.Fuehre($"UPDATE applikation SET bekannt_seit='{Heute.AddDays(-7):yyyy-MM-dd}' WHERE name='Beispiel Player'; UPDATE applikation SET bekannt_seit='{Heute.AddDays(-8):yyyy-MM-dd}' WHERE name='Beispiel Viewer'");
        var alle = _warnungen.Alle(g);
        Assert.Equal([("Beispiel Fachanwendung", false, "steht nicht in der Sicherheitsliste", 1, true), ("Beispiel Player", false, "Erfundener Grund", 1, true), ("Beispiel Viewer", true, null, 2, false)],
            alle.Select(a => (a.Name, a.Geprueft, a.Grund, a.Kunden, a.Neu)));
        Assert.Equal((string?[])[null, null, "9.0"], alle.Select(a => a.Neuste));
    }

    [Fact]
    public void Akte_nennt_zu_jeder_Applikation_ein_Ergebnis()
    {
        var g = G(("PRG-001", [L(1, "2.0", 60)]), ("PRG-002", [L(3, "8.0", 20)]));
        var id = Kunde("Muster AG", g, ("Beispiel Browser", "1.0"), ("Beispiel Viewer", "7.0"), ("Beispiel Fachanwendung", "1"), ("Beispiel Player", "1"));
        Assert.Equal([("Beispiel Browser", Aussage.Luecken, null, 1, 0), ("Beispiel Fachanwendung", Aussage.NichtPruefbar, "steht nicht in der Sicherheitsliste", 0, 0), ("Beispiel Player", Aussage.NichtPruefbar, "Erfundener Grund", 0, 0), ("Beispiel Viewer", Aussage.Keine, null, 0, 1)],
            _warnungen.DerAkte(id, g).Select(a => (a.Name, a.Aussage, a.Grund, a.Luecken, a.SeitDemLesen)));
        Assert.Empty(_warnungen.DerAkte(Kunde("Test AG", null, ("Beispiel Browser", "1.0")), g)); // Ohne Bewertung keine Aussage
    }

    /// <summary>Sonst stünde hier «keine Lücke am Lesetag», während die andere Seite warnt.</summary>
    [Fact]
    public void Neuere_Liste_gibt_in_der_Akte_keine_falsche_Entwarnung()
    {
        var alt = G() with { Pruefsumme = "ALT" };
        var id = Kunde("Muster AG", alt, ("Beispiel Browser", "1.0"));
        Assert.Equal((Aussage.Keine, 0), _warnungen.DerAkte(id, alt).Select(a => (a.Aussage, a.LautNeuerListe)).Single());
        var neu = G(("PRG-001", [L(1, "2.0", 60), L(2, "2.0", 50)]));
        Assert.Equal((Aussage.Keine, 2), _warnungen.DerAkte(id, neu).Select(a => (a.Aussage, a.LautNeuerListe)).Single());
        new Bewertungen(_test.Db).Bewerten(id, new("0.4", [], []) { Programme = neu });
        Assert.Equal((Aussage.Luecken, 0), _warnungen.DerAkte(id, neu).Select(a => (a.Aussage, a.LautNeuerListe)).Single());
        Assert.Equal(0, _warnungen.DerAkte(id, G(("PRG-001", [L(1, "2.0", 60), L(3, "3.0", 5)])) with { Pruefsumme = "CD" }).Single().LautNeuerListe); // Nach dem Lesen bekannt geworden
    }

    [Fact]
    public void Einzelne_Systeme_ohne_Aussage_gehen_neben_einer_Luecke_nicht_unter()
    {
        var g = G(("PRG-001", [L(1, "2.0", 60)]));
        var id = _akten.Anlegen("Muster AG").Id;
        object Programme(string version) => new { Programme = new[] { new { Name = "Beispiel Browser", Version = version, Hersteller = "Beispiel" } } };
        _importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(new ZipBauer().Beginn(Lesetag.ToString("yyyy-MM-dd") + "T09:00:00").Bereich("CTX-W001", "version", Programme("1.0")).Bereich("CTX-W002", "version", Programme("ohne Nummer")).Bauen())), false);
        new Bewertungen(_test.Db).Bewerten(id, new("0.4", [], []) { Programme = g });
        var a = Assert.Single(_warnungen.DerAkte(id, g));
        Assert.Equal((Aussage.Luecken, "CTX-W002: Version «ohne Nummer» ist nicht lesbar"), (a.Aussage, a.Teilweise));
        Assert.Equal(["CTX-W002"], _warnungen.JeKunde(g).Single().Warnungen.Single().Ungeprueft);
    }

    [Fact]
    public void Neuere_Version_steht_auch_bei_Hinweisen_und_Luecken_mit_ihren_Systemen()
    {
        var g = G(("PRG-002", [L(1, "8.0", 20)]));
        g = g with { Liste = g.Liste! with { Produkte = [.. g.Liste!.Produkte.Select(p => p.Id == "PRG-003" ? p with { Neuste = [new(Produktversion.Lies("5.0")!)] } : p)] } };
        var id = Kunde("Muster AG", g, ("Beispiel Viewer", "7.0"), ("Beispiel Player", "1.0"));
        Assert.Equal([("Beispiel Player", Aussage.NichtPruefbar, "1.0", "5.0", "CTX-W001"), ("Beispiel Viewer", Aussage.Keine, "7.0", "9.0", "CTX-W001")],
            _warnungen.DerAkte(id, g).Select(a => (a.Name, a.Aussage, a.Neuer.Single().Gelesen, a.Neuer.Single().Neuste, a.Neuer.Single().Worker.Single())));
    }

    /// <summary>Office steht in der Programmliste, aber seine eigene, genauere Angabe fehlt.</summary>
    [Fact]
    public void Office_ohne_genaue_Version_ist_nicht_pruefbar()
    {
        Produkt[] office = [new("PRG-009", "Microsoft 365 Apps", Produkt.Office, ["Microsoft 365 Apps *"], [], "Microsoft*", "automatisch", null, null, ["example.com"], [])];
        var g = new Programmgrundlage(office, new(1, DateTime.UtcNow, "Erfunden", [new Produktstand("PRG-009", [L(1, "99.0", 60)], [], [])]), "AB");
        var id = _akten.Anlegen("Muster AG").Id;
        _importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(new ZipBauer().Beginn(Lesetag.ToString("yyyy-MM-dd") + "T09:00:00").Bereich("CTX-W001", "version", new { Office = new { }, Programme = new[] { new { Name = "Microsoft 365 Apps for enterprise - de-de", Version = "16.0.1", Hersteller = "Microsoft Corporation" } } }).Bauen())), false);
        new Bewertungen(_test.Db).Bewerten(id, new("0.4", [], []) { Programme = g });
        Assert.Equal((1, 1), _warnungen.JeKunde(g).Select(k => (k.Applikationen, k.NichtPruefbar)).Single());
        Assert.Equal((Aussage.NichtPruefbar, "die genaue Version ist nicht gelesen"), _warnungen.DerAkte(id, g).Select(a => (a.Aussage, a.Grund)).Single());
    }

    [Fact]
    public async Task Api_liefert_alle_drei()
    {
        using var app = new AppFactory();
        var c = app.Client();
        (await c.PostAsync("/api/demo/ein", null)).EnsureSuccessStatusCode();
        var antwort = await c.GetFromJsonAsync<JsonElement>("/api/applikationen/warnungen");
        Assert.True(antwort.GetProperty("liste").TryGetProperty("alt", out _));
        var kunden = antwort.GetProperty("kunden");
        var muster = kunden.EnumerateArray().First(k => k.GetProperty("kunde").GetString() == "Muster AG");
        Assert.NotEqual(0, muster.GetProperty("warnungen").GetArrayLength());
        var alle = await c.GetStringAsync("/api/applikationen");
        Assert.Contains("Beispiel Fachanwendung", alle);
        Assert.DoesNotContain("Muster AG", alle);
        Assert.NotEqual(0, (await c.GetFromJsonAsync<JsonElement>($"/api/akten/{muster.GetProperty("akteId").GetInt64()}/applikationen")).GetArrayLength());
    }

    /// <summary>20 Kunden mit je 50 Systemen und 120 Programmen. Die Grenze ist grosszügig, damit langsame Maschinen nicht stören.</summary>
    [Fact]
    public void Viele_Akten_bleiben_schnell()
    {
        var g = G(("PRG-001", [.. Enumerable.Range(1, 900).Select(n => L(n, "2.0", 60))]));
        var zip = Zip(Enumerable.Range(1, 50).Select(n => $"CTX-W{n:000}"), [("Beispiel Browser", "1.0"), .. Enumerable.Range(1, 119).Select(n => ($"Beispiel Programm {n} (x64)", "1.2.3"))]);
        var id = _akten.Anlegen("Kunde 0").Id;
        _importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(zip)), false);
        for (var i = 1; i < 20; i++)
        {
            var neu = _akten.Anlegen($"Kunde {i}").Id;
            using var v = _test.Db.Oeffnen();
            v.Fuehre("INSERT INTO import(akte_id, modus, sha256, beginn, tage, administrator, importiert) SELECT $1, modus, sha256, beginn, tage, administrator, importiert FROM import WHERE akte_id=$2", neu, id);
            v.Fuehre("INSERT INTO system(import_id, name, rolle) SELECT (SELECT id FROM import WHERE akte_id=$1), name, rolle FROM system WHERE import_id=(SELECT id FROM import WHERE akte_id=$2)", neu, id);
            v.Fuehre("INSERT INTO bereich(system_id, name, status, grund, nicht_lesbar) SELECT n.id, b.name, b.status, b.grund, b.nicht_lesbar FROM bereich b JOIN system a ON a.id=b.system_id JOIN system n ON n.name=a.name WHERE a.import_id=(SELECT id FROM import WHERE akte_id=$2) AND n.import_id=(SELECT id FROM import WHERE akte_id=$1)", neu, id);
            v.Fuehre("INSERT INTO rohdatei(import_id, system_id, pfad, inhalt) SELECT n.import_id, n.id, r.pfad, r.inhalt FROM rohdatei r JOIN system a ON a.id=r.system_id JOIN system n ON n.name=a.name WHERE a.import_id=(SELECT id FROM import WHERE akte_id=$2) AND n.import_id=(SELECT id FROM import WHERE akte_id=$1)", neu, id);
        }
        var uhr = Stopwatch.StartNew();
        Assert.Equal(20, _warnungen.JeKunde(g).Count(k => k.Warnungen.Count == 1));
        _warnungen.Alle(g);
        using (var v = _test.Db.Oeffnen()) Applikationen.Abgleichen(v);
        Assert.InRange(uhr.Elapsed.TotalSeconds, 0, 20);
        uhr.Restart();
        _warnungen.JeKunde(g);
        Assert.InRange(uhr.Elapsed.TotalSeconds, 0, 1); // Nichts hat sich geändert
    }
}
