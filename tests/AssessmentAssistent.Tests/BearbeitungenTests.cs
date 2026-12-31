using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class BearbeitungenTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly Bearbeitungen _b;
    private readonly long _id;
    private int _tag;

    private static readonly Regelsatz Satz = new("1.0", [.. Enumerable.Range(1, 5).Select(i => new Regel($"DEF-00{i}", $"Titel {i}", "defender",
        ["citrix-worker"], new([$"defender/R{i}"], Vergleich.Gleich, ["1"]), [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/quelle",
        new(2026, 12, 26), false))], []);

    public BearbeitungenTests()
    {
        _b = new(_test.Db);
        _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;
        Bewerte(0, 0, 0, 0, 1); // vier Abweichungen, DEF-005 ist erfüllt
    }

    public void Dispose() => _test.Dispose();

    private void Bewerte(params int[] werte)
    {
        var daten = werte.Select((w, i) => (Name: $"R{i + 1}", w)).ToDictionary(x => x.Name, x => x.w);
        var zip = new ZipBauer().Beginn($"2026-12-{++_tag:00}T09:00:00").Bereich("CTX-W001", "defender", daten).Bauen();
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip)), true);
        new Bewertungen(_test.Db).Bewerten(_id, Satz);
    }

    private Aktenstand Stand => new Aktenablage(_test.Db).Finde(_id)!.Stand;

    private static void Abgelehnt(int status, Action a) => Assert.Equal(status, Assert.Throws<Abgelehnt>(a).Status);

    private Befund Befund(string regelId) => _b.Befunde(_id).Single(b => b.Ergebnis.Regel.Id == regelId);

    [Fact]
    public void Text_ueberlebt_neue_Bewertung()
    {
        _b.Speichern(_id, "DEF-001", "Eigener Titel", "  ", null);
        Bewerte(0, 0, 0, 0, 1);
        var b = Befund("DEF-001");
        Assert.Equal(("Eigener Titel", "Weil.", "Tun.", true), (b.Titel, b.Begruendung, b.Massnahme, b.Bearbeitet));
        Assert.False(Befund("DEF-002").Bearbeitet);
    }

    [Fact]
    public void Text_wie_in_der_Regel_gilt_als_unbearbeitet()
    {
        _b.Speichern(_id, "DEF-001", "Eigener Titel", null, null);
        _b.Speichern(_id, "DEF-001", "Titel 1", "Weil.", "Tun.");
        Assert.False(Befund("DEF-001").Bearbeitet);
    }

    [Fact]
    public void Titel_hat_hoechstens_200_Zeichen()
    {
        Abgelehnt(400, () => _b.Speichern(_id, "DEF-001", new string('a', 201), null, null));
        _b.Speichern(_id, "DEF-001", new string('a', 200), null, null);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Akzeptieren_braucht_Begruendung(string weil) => Abgelehnt(400, () => _b.Akzeptieren(_id, "DEF-001", weil));

    [Fact]
    public void Nur_Abweichungen_sind_akzeptierbar()
    {
        Abgelehnt(409, () => _b.Akzeptieren(_id, "DEF-005", "Grund"));
        Abgelehnt(404, () => _b.Akzeptieren(_id, "GIBTS-NICHT", "Grund"));
    }

    [Fact]
    public void Akzeptieren_und_aufheben()
    {
        _b.Akzeptieren(_id, "DEF-001", " Anderswo geregelt. ");
        Assert.Equal((true, "Anderswo geregelt.", null), (Befund("DEF-001").Akzeptiert, Befund("DEF-001").AkzeptiertWeil, Befund("DEF-001").Hinweis));
        _b.AkzeptierenAufheben(_id, "DEF-001");
        Assert.Equal((false, null), (Befund("DEF-001").Akzeptiert, Befund("DEF-001").AkzeptiertWeil));
    }

    [Fact]
    public void Akzeptiert_verfaellt_bei_neuem_Wert()
    {
        _b.Akzeptieren(_id, "DEF-001", "Grund");
        Bewerte(0, 0, 0, 0, 1);
        Assert.True(Befund("DEF-001").Akzeptiert);
        Bewerte(2, 0, 0, 0, 1);
        var b = Befund("DEF-001");
        Assert.Equal((false, "Der Wert hat sich seit der Annahme geändert"), (b.Akzeptiert, b.Hinweis));
        _b.Akzeptieren(_id, "DEF-001", "Neu geprüft");
        Assert.True(Befund("DEF-001").Akzeptiert);
    }

    [Fact]
    public void Hoechstens_drei_gewaehlt()
    {
        Abgelehnt(400, () => _b.Waehlen(_id, ["DEF-001", "DEF-002", "DEF-003", "DEF-004"]));
        Abgelehnt(400, () => _b.Waehlen(_id, ["DEF-001", "DEF-001"]));
        Abgelehnt(409, () => _b.Waehlen(_id, ["DEF-005"]));
        Assert.Empty(_b.Gewaehlt(_id));
    }

    [Fact]
    public void Reihenfolge_der_Auswahl_bleibt()
    {
        _b.Waehlen(_id, ["DEF-003", "DEF-001"]);
        Assert.Equal(["DEF-003", "DEF-001"], _b.Gewaehlt(_id));
    }

    [Fact]
    public void Akzeptierter_Befund_faellt_aus_der_Auswahl()
    {
        _b.Waehlen(_id, ["DEF-001", "DEF-002", "DEF-003"]);
        _b.Akzeptieren(_id, "DEF-002", "Grund");
        Assert.Equal(["DEF-001", "DEF-003"], _b.Gewaehlt(_id));
        Assert.Equal(Aktenstand.InBewertung, Stand);
        Abgelehnt(409, () => _b.Waehlen(_id, ["DEF-002"]));
    }

    [Fact]
    public void Erledigter_Befund_faellt_aus_der_Auswahl()
    {
        _b.Waehlen(_id, ["DEF-001", "DEF-002", "DEF-003"]);
        Bewerte(0, 1, 0, 0, 1);
        Assert.Equal(["DEF-001", "DEF-003"], _b.Gewaehlt(_id));
        Assert.Equal(Aktenstand.InBewertung, Stand);
    }

    [Fact]
    public void Drei_gewaehlt_ergibt_Bericht_bereit()
    {
        _b.Waehlen(_id, ["DEF-001", "DEF-002"]);
        Assert.Equal(Aktenstand.InBewertung, Stand);
        _b.Waehlen(_id, ["DEF-001", "DEF-002", "DEF-003"]);
        Assert.Equal(Aktenstand.BerichtBereit, Stand);
        _b.Waehlen(_id, []);
        Assert.Equal(Aktenstand.InBewertung, Stand);
    }

    [Fact]
    public void Ein_Befund_genuegt_wenn_es_nur_einen_gibt()
    {
        Bewerte(0, 1, 1, 1, 1);
        _b.Waehlen(_id, ["DEF-001"]);
        Assert.Equal(Aktenstand.BerichtBereit, Stand);
    }

    [Fact]
    public void Abgeschlossene_Akte_ist_gesperrt()
    {
        new Aktenablage(_test.Db).SetzeStand(_id, Aktenstand.Abgeschlossen);
        Abgelehnt(409, () => _b.Speichern(_id, "DEF-001", "x", null, null));
        Abgelehnt(409, () => _b.Akzeptieren(_id, "DEF-001", "Grund"));
        Abgelehnt(409, () => _b.AkzeptierenAufheben(_id, "DEF-001"));
        Abgelehnt(409, () => _b.Waehlen(_id, ["DEF-001"]));
    }

    [Fact]
    public async Task Schnittstelle_bearbeitet_akzeptiert_und_waehlt()
    {
        var ordner = Directory.CreateTempSubdirectory("aa-regeln-").FullName;
        for (var i = 1; i <= 4; i++)
            File.WriteAllText(Path.Combine(ordner, $"{i}.yaml"), $"""
                id: DEF-00{i}
                titel: Titel {i}
                bereich: defender
                gilt_fuer: citrix-worker
                pfad: defender/A
                vergleich: gleich
                sollwert: 1
                schwere: hoch
                begruendung: Weil.
                massnahme: Tun.
                quelle: https://example.com/quelle
                stand_der_quelle: 2026-12-26
                """);
        try
        {
            await using var app = new AppFactory { Regelordner = ordner };
            var c = app.Client();
            var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
            var basis = $"/api/akten/{id}";
            var zip = new ZipBauer().Bereich("CTX-W001", "defender", new { A = 0 }).Bauen();
            (await c.PostAsync(basis + "/import", new ByteArrayContent(zip))).EnsureSuccessStatusCode();

            Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync(basis + "/befunde/DEF-001", new { titel = "Eigener Titel" })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync(basis + "/befunde/DEF-002/akzeptiert", new { weil = "Grund" })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync(basis + "/auswahl", new { regelIds = new[] { "DEF-003" } })).StatusCode);

            var alle = await c.GetFromJsonAsync<JsonElement>(basis + "/befunde");
            Assert.Equal("Eigener Titel", alle.GetProperty("befunde")[0].GetProperty("titel").GetString());
            Assert.Equal(["DEF-003"], alle.GetProperty("auswahl").EnumerateArray().Select(e => e.GetString()));
            Assert.Equal(["DEF-003", "DEF-001", "DEF-004"], alle.GetProperty("vorschlag").EnumerateArray().Select(e => e.GetString()));
            var akzeptiert = await c.GetFromJsonAsync<JsonElement>(basis + "/befunde?akzeptiert=true");
            Assert.Equal("DEF-002", Assert.Single(akzeptiert.GetProperty("befunde").EnumerateArray()).GetProperty("regel").GetProperty("id").GetString());
            Assert.Equal(3, (await c.GetFromJsonAsync<JsonElement>(basis + "/befunde?bereich=defender&akzeptiert=false")).GetProperty("befunde").GetArrayLength());

            Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync(basis + "/befunde/DEF-002/akzeptiert")).StatusCode);
            Assert.Equal(0, (await c.GetFromJsonAsync<JsonElement>(basis + "/befunde?akzeptiert=true")).GetProperty("befunde").GetArrayLength());
        }
        finally { Directory.Delete(ordner, recursive: true); }
    }

    private void BewerteKonten(params string[] namen)
    {
        var satz = Satz with { Regeln = [Satz.Regeln[0] with { Pruefung = new(["defender/Anzahl"], Vergleich.Gleich, ["0"]), Einzelheiten = "defender/Namen" }] };
        var zip = new ZipBauer().Beginn($"2026-12-{++_tag:00}T09:00:00").Bereich("CTX-W001", "defender", new { Anzahl = namen.Length, Namen = namen }).Bauen();
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip)), true);
        new Bewertungen(_test.Db).Bewerten(_id, satz);
    }

    [Fact]
    public void Annahme_gilt_nicht_mehr_wenn_andere_Konten_betroffen_sind()
    {
        BewerteKonten("a.muster", "b.muster");
        _b.Akzeptieren(_id, "DEF-001", "Grund");
        BewerteKonten("b.muster", "a.muster");
        Assert.True(Befund("DEF-001").Akzeptiert);
        BewerteKonten("a.muster", "c.muster");
        Assert.Equal((false, "Der Wert hat sich seit der Annahme geändert"), (Befund("DEF-001").Akzeptiert, Befund("DEF-001").Hinweis));
    }

    [Fact]
    public void Annahme_von_frueher_ohne_Einzelheiten_gilt_weiter()
    {
        _b.Akzeptieren(_id, "DEF-001", "Grund");
        using (var v = _test.Db.Oeffnen()) Assert.Equal("0", v.Lies("SELECT akzeptiert_bei_wert FROM bearbeitung WHERE akte_id=$1", r => r.GetString(0), _id).Single());
        Bewerte(0, 0, 0, 0, 1);
        Assert.True(Befund("DEF-001").Akzeptiert);
    }
}
