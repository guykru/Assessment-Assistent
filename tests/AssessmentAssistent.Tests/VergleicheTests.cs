using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class AssessmentvergleichTests
{
    private static readonly Schwellen Gleich = new(MindestensTage: 7);

    private static Regel Regel(string id, string bereich = "defender", string soll = "1") => new(id, "Titel " + id, bereich, ["citrix-worker"], new([$"{bereich}/R"], Vergleich.Gleich, [soll]), [], null,
        Schwere.Hoch, "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false);

    /// <summary>«+W1» ist erfüllt, «-W1» weicht ab, «?W1» ist nicht prüfbar.</summary>
    private static Befund B(Regel regel, params string[] systeme)
    {
        Einzelergebnis[] einzeln = [.. systeme.Select(s => new Einzelergebnis(s[1..], s[0] switch { '+' => Status.Erfuellt, '-' => Status.Abweichend, _ => Status.NichtPruefbar }, "0", ""))];
        int Zahl(Status s) => einzeln.Count(e => e.Status == s);
        var status = Zahl(Status.Abweichend) > 0 ? Status.Abweichend : Zahl(Status.Erfuellt) > 0 ? Status.Erfuellt : Status.NichtPruefbar;
        return new(new(regel, status, "0", "", Zahl(Status.Abweichend), Zahl(Status.Abweichend) + Zahl(Status.Erfuellt), einzeln), regel.Titel, "", "", false, false, null, null);
    }

    private static Vergleichsbild Bild(Befund[] damals, Befund[] heute, Schwellen? heuteSchwellen = null) => Assessmentvergleich.Aus(damals, Gleich, heute, heuteSchwellen ?? Gleich);

    private static Vergleichszeile Zeile(Befund damals, Befund heute) => Assert.Single(Bild([damals], [heute]).Zeilen);

    [Fact]
    public void Neu_behoben_unveraendert()
    {
        var r = Regel("DEF-001");
        Assert.Equal(Vergleichsstand.Neu, Zeile(B(r, "+W1", "+W2"), B(r, "-W1", "+W2")).Stand);
        Assert.Equal(Vergleichsstand.Behoben, Zeile(B(r, "-W1", "+W2"), B(r, "+W1", "+W2")).Stand);
        var z = Zeile(B(r, "-W1", "-W2", "+W3"), B(r, "-W1", "+W2"));
        Assert.Equal((Vergleichsstand.Unveraendert, "2 von 3 Systemen", "1 von 2 Systemen", "", ""), (z.Stand, z.Damals, z.Heute, z.Grund, z.Hinweis));
    }

    [Fact]
    public void Behoben_nur_wenn_heute_sicher_erfuellt()
    {
        var r = Regel("DEF-001");
        var z = Zeile(B(r, "-W1"), B(r, "?W1"));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "Heute nicht prüfbar", "nicht prüfbar"), (z.Stand, z.Grund, z.Heute));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "Keines der damals betroffenen Systeme ist heute gelesen"), (Zeile(B(r, "-W1", "+W2"), B(r, "+W2", "?W1")) is var x ? (x.Stand, x.Grund) : default));
        z = Zeile(B(r, "-W1", "-W2"), B(r, "+w1"));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "Ein damals betroffenes System ist heute nicht gelesen"), (z.Stand, z.Grund));
        z = Zeile(B(r, "-W1", "-W2", "-W3"), B(r, "+W1"));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "2 damals betroffene Systeme sind heute nicht gelesen"), (z.Stand, z.Grund));
        // Ein System, das damals schon in Ordnung war, darf fehlen
        Assert.Equal(Vergleichsstand.Behoben, Zeile(B(r, "-W1", "+W2"), B(r, "+W1")).Stand);
    }

    [Fact]
    public void Neu_nur_wenn_ein_betroffenes_System_damals_gelesen_war()
    {
        var r = Regel("DEF-001");
        var z = Zeile(B(r, "+W1"), B(r, "+W1", "-W9"));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "Keines der heute betroffenen Systeme war damals gelesen"), (z.Stand, z.Grund));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "Damals nicht prüfbar"), (Zeile(B(r, "?W1"), B(r, "-W1")) is var x ? (x.Stand, x.Grund) : default));
    }

    [Theory]
    [InlineData("ad")]
    [InlineData("entra")]
    [InlineData("citrix")]
    public void Verzeichnis_Mandant_und_Citrix_haengen_an_keinem_System(string bereich)
    {
        var r = Regel("X-001", bereich);
        var z = Zeile(B(r, "-MGMT-ALT"), B(r, "+MGMT-NEU"));
        Assert.Equal((Vergleichsstand.Behoben, "weicht ab", "erfüllt", ""), (z.Stand, z.Damals, z.Heute, z.Hinweis));
    }

    [Theory]
    [InlineData("-MGMT1:a.example", "+MGMT2:A.EXAMPLE", Vergleichsstand.Behoben, "")]
    [InlineData("+MGMT1:a.example -MGMT2:b.example", "+MGMT1:a.example", Vergleichsstand.NichtVergleichbar, "Eine damals betroffene Domäne ist heute nicht gelesen")]
    [InlineData("-MGMT1:a.example -MGMT2:b.example", "+MGMT1:c.example", Vergleichsstand.NichtVergleichbar, "2 damals betroffene Domänen sind heute nicht gelesen")]
    [InlineData("+MGMT1:a.example", "+MGMT1:a.example -MGMT2:b.example", Vergleichsstand.NichtVergleichbar, "Eine heute betroffene Domäne war damals nicht gelesen")]
    [InlineData("+MGMT1:a.example", "-MGMT1:a.example -MGMT2:b.example", Vergleichsstand.Neu, "")]
    [InlineData("+MGMT1:a.example -MGMT2", "+MGMT1:a.example", Vergleichsstand.Behoben, "")] // Bewertung von früher
    public void Behoben_nur_wenn_dieselbe_Domaene_gelesen_ist(string damals, string heute, Vergleichsstand stand, string grund)
    {
        var r = Regel("AD-001", "ad");
        var z = Zeile(MitVerzeichnis(B(r, damals.Split(' '))), MitVerzeichnis(B(r, heute.Split(' '))));
        Assert.Equal((stand, grund), (z.Stand, z.Grund));
    }

    [Fact]
    public void Ein_anderer_Mandant_hat_nichts_behoben()
    {
        var r = Regel("ENT-001", "entra");
        var z = Zeile(MitVerzeichnis(B(r, "-Mandant:eins")), MitVerzeichnis(B(r, "+Mandant:zwei")));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "Damals und heute sind verschiedene Mandanten gelesen"), (z.Stand, z.Grund));
    }

    private static Befund MitVerzeichnis(Befund b) => b with { Ergebnis = b.Ergebnis with { Einzeln = [.. b.Ergebnis.Einzeln.Select(e => e.System.Split(':') is [var s, var v] ? e with { System = s, Verzeichnis = v } : e)] } };

    [Fact]
    public void Der_Bewerter_nennt_Domaene_und_Mandant()
    {
        static JsonElement J(string s) => JsonDocument.Parse(s).RootElement.Clone();
        static SystemDaten S(string name, string modus, string bereich, string json) => new(name, modus, new Dictionary<string, Bereichsstand> { [bereich] = new(Bereichsstand.Gelesen, "", []) }, new Dictionary<string, JsonElement> { [bereich] = J(json) });
        var satz = new Regelsatz("1", [Regel("AD-001", "ad") with { GiltFuer = ["verwaltungsserver"] }, Regel("ENT-001", "entra") with { GiltFuer = ["entra-id"] }, Regel("DEF-001")], []);
        var e = Bewerter.Bewerte(satz, [S("MGMT1", "Verwaltungsserver", "ad", """{"Domaene":"a.example","R":1}"""), S("Mandant", "EntraId", "entra", """{"MandantId":"eins","R":1}"""), S("W1", "Worker", "defender", """{"R":1}""")], new());
        Assert.Equal(["a.example", "eins", null], e.Select(x => Assert.Single(x.Einzeln).Verzeichnis));
    }

    [Fact]
    public void Regel_gab_es_nicht_oder_gibt_es_nicht_mehr()
    {
        var bild = Bild([B(Regel("ALT-001"), "-W1"), B(Regel("ALT-002"), "+W1")], [B(Regel("NEU-001"), "-W1"), B(Regel("NEU-002"), "+W1")]);
        Assert.Equal([("ALT-001", "Diese Regel gibt es heute nicht mehr", "–"), ("NEU-001", "Diese Regel gab es damals noch nicht", "1 von 1 System")], bild.Zeilen.Select(z => (z.RegelId, z.Grund, z.Heute)));
        Assert.All(bild.Zeilen, z => Assert.Equal(Vergleichsstand.NichtVergleichbar, z.Stand));
        Assert.Equal((0, 2), (bild.Erfuellt, bild.OhneAussage));
    }

    [Fact]
    public void Geaenderte_Regel_ist_nur_vergleichbar_wenn_beide_abweichen()
    {
        var (alt, neu) = (Regel("DEF-001"), Regel("DEF-001", soll: "2"));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "Die Regel prüft heute anders als damals"), (Zeile(B(alt, "-W1"), B(neu, "+W1")) is var x ? (x.Stand, x.Grund) : default));
        Assert.Equal(Vergleichsstand.NichtVergleichbar, Zeile(B(alt, "+W1"), B(neu, "-W1")).Stand);
        Assert.Equal((Vergleichsstand.Unveraendert, "Die Regel prüft heute anders als damals"), (Zeile(B(alt, "-W1"), B(neu, "-W1")) is var y ? (y.Stand, y.Hinweis) : default));
        // Andere Texte oder ein neues Datum der Quelle ändern die Prüfung nicht
        Assert.Equal(Vergleichsstand.Behoben, Zeile(B(alt, "-W1"), B(alt with { Titel = "Neuer Titel", Massnahme = "Anders.", GeprueftAm = new(2027, 1, 1) }, "+W1")).Stand);
    }

    [Fact]
    public void Andere_Schwellen_gelten_nur_fuer_Ereignisse_als_andere_Pruefung()
    {
        var ereignis = Regel("EVT-001", "ereignis") with { Pruefung = null, Ereignis = new([new("Beispiel", 1)], false, Zaehlweise.Summe, null) };
        Befund[] damals = [B(ereignis, "+W1"), B(Regel("DEF-001"), "+W1")], heute = [B(ereignis, "-W1"), B(Regel("DEF-001"), "-W1")];
        Assert.Equal([("DEF-001", Vergleichsstand.Neu), ("EVT-001", Vergleichsstand.NichtVergleichbar)], Bild(damals, heute, Gleich with { MindestensAnzahl = 5 }).Zeilen.Select(z => (z.RegelId, z.Stand)).Order());
        Assert.All(Bild(damals, heute, Gleich with { WarnfristTage = 1 }).Zeilen, z => Assert.Equal(Vergleichsstand.Neu, z.Stand));
    }

    [Fact]
    public void Eine_neue_Ausnahme_behebt_nichts()
    {
        var r = Regel("EVT-001", "ereignis") with { Pruefung = null, Ereignis = new([new("Beispiel", 1)], true, Zaehlweise.Summe, null) };
        Regelsatz Satz(params Ausnahme[] a) => new("1", [r], []) { Ausnahmen = a };
        Ausnahme Ausnahme(int id, string code = "0x1") => new("AUS-900", new("Beispiel", id), code, null, null, "https://example.com/a", new(2026, 12, 26));
        string? Beiwerk(Regelsatz s) => Assert.Single(Bewerter.Bewerte(s, [], new())).Beiwerk;
        Assert.Null(Beiwerk(Satz()));
        Assert.Null(Beiwerk(Satz(Ausnahme(2)))); // betrifft die Regel nicht
        Assert.NotNull(Beiwerk(Satz(Ausnahme(1))));
        Assert.NotEqual(Beiwerk(Satz(Ausnahme(1))), Beiwerk(Satz(Ausnahme(1, "0x2"))));
        Assert.Equal(Beiwerk(Satz(Ausnahme(1))), Beiwerk(Satz(Ausnahme(1) with { GeprueftAm = new(2027, 1, 1) })));

        var heute = B(r, "+W1");
        Befund Mit(Befund b, string? beiwerk) => b with { Ergebnis = b.Ergebnis with { Beiwerk = beiwerk } };
        var z = Zeile(Mit(B(r, "-W1"), "Y"), Mit(heute, "X"));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "Die Regel prüft heute anders als damals"), (z.Stand, z.Grund));
        Assert.Equal(Vergleichsstand.Behoben, Zeile(Mit(B(r, "-W1"), "X"), Mit(heute, "X")).Stand);
        // Eine Bewertung von früher hält die Ausnahmen nicht fest
        z = Zeile(B(r, "-W1"), Mit(heute, "X"));
        Assert.Equal((Vergleichsstand.NichtVergleichbar, "Es ist nicht für beide Bewertungen festgehalten, welche Ausnahmen oder Rollen galten"), (z.Stand, z.Grund));
        z = Zeile(B(r, "-W1"), Mit(B(r, "-W1"), "X"));
        Assert.Equal((Vergleichsstand.Unveraendert, ""), (z.Stand, z.Hinweis));
    }

    [Fact]
    public void Die_Liste_der_Rollen_gehoert_zur_Pruefung_wo_sie_zaehlt()
    {
        var satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln")) with { HoheRollen = new Dictionary<string, string> { ["a"] = "Rolle" } };
        Assert.Equal(["ENT-002", "ENT-008", "ENT-009", "ENT-016", "ENT-017", "ENT-020"], Bewerter.Bewerte(satz, [], new()).Where(e => e.Regel.Bereich == "entra" && e.Beiwerk is not null).Select(e => e.Regel.Id).Order());
    }

    [Fact]
    public void Ohne_Abweichung_zaehlt_nur()
    {
        var (a, b) = (Regel("DEF-001"), Regel("DEF-002"));
        var bild = Bild([B(a, "+W1"), B(b, "?W1")], [B(a, "+W1"), B(b, "+W1")]);
        Assert.Empty(bild.Zeilen);
        Assert.Equal((1, 1), (bild.Erfuellt, bild.OhneAussage));
    }
}

public sealed class VergleicheTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private Vergleiche V => new(_test.Db);

    public void Dispose() => _test.Dispose();

    private static readonly Regelsatz Satz = new("1.0", [.. Enumerable.Range(1, 2).Select(i => new Regel($"DEF-00{i}", $"Titel {i}", "defender", ["citrix-worker"], new([$"defender/R{i}"], Vergleich.Gleich, ["1"]), [], null,
        Schwere.Hoch, "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false))], []);

    private long Lege(string name, string? beginn, int r1 = 0, int r2 = 1, bool bewerten = true)
    {
        var id = new Aktenablage(_test.Db).Anlegen(name).Id;
        if (beginn is null) return id;
        new Importe(_test.Db).Importieren(id, SammlerZip.Lesen(new MemoryStream(new ZipBauer().Beginn(beginn).Bereich("CTX-W001", "defender", new { R1 = r1, R2 = r2 }).Bauen())), true);
        if (bewerten) new Bewertungen(_test.Db).Bewerten(id, Satz);
        else using (var v = _test.Db.Oeffnen()) v.Fuehre("DELETE FROM bewertung WHERE akte_id=$1", id);
        return id;
    }

    private const string Alt = "2025-12-01T09:00:00", Aelter = "2024-12-01T09:00:00", Neu = "2026-12-01T09:00:00";

    [Fact]
    public void Zur_Wahl_stehen_bewertete_Akten_mit_aelteren_Daten()
    {
        var heute = Lege("Muster AG", Neu);
        Lege("Leer AG", null);
        Lege("Unbewertet AG", Alt, bewerten: false);
        Lege("Später AG", "2026-12-20T09:00:00");
        var (a, b) = (Lege("Muster AG 2024", Aelter), Lege("Muster AG 2025", Alt));
        var fremd = Lege("Andere AG", Alt);
        var v = V.Lies(heute, null);
        Assert.Equal([(b, true), (a, true), (fremd, false)], v.Kandidaten.Select(k => (k.Id, k.Vorgeschlagen)));
        Assert.Equal(b, v.Mit?.Id);
        Assert.NotNull(v.Bild);
    }

    [Theory]
    [InlineData("Muster AG", "Muster AG 2025", true)]
    [InlineData("Muster AG (Stand 12.2025)", "muster ag stand", true)]
    [InlineData("Muster AG", "Muster AG, Nachkontrolle", true)]
    [InlineData("Muster", "Muster Bau AG", false)]
    [InlineData("Muster AG", "Muster GmbH", false)]
    [InlineData("2025", "2026", false)]
    [InlineData("Standort 1", "Standort 2", false)]
    [InlineData("Muster AG 1", "Muster AG 2", false)]
    [InlineData("Standort 1", "Standort 1 (2026-12-01)", true)]
    [InlineData("Muster AG 31.12.2026", "Muster AG 2025-11", true)]
    [InlineData("Muster AG 2026-03", "Muster AG 2025-11", true)]
    [InlineData("Muster AG 2026/03/01", "Muster AG 2025-11-30", true)]
    public void Aehnlicher_Name(string a, string b, bool gleich)
    {
        Assert.Equal(gleich, Vergleiche.GleicherKunde(a, b));
        Assert.Equal(gleich, Vergleiche.GleicherKunde(b, a));
    }

    [Fact]
    public void Ohne_passenden_Namen_waehlt_die_App_nicht_selbst()
    {
        var (heute, fremd) = (Lege("Muster AG", Neu), Lege("Andere AG", Alt));
        var v = V.Lies(heute, null);
        Assert.Equal((null, null), (v.Mit, v.Bild));
        Assert.Equal(fremd, V.Lies(heute, fremd).Mit?.Id);
    }

    [Fact]
    public void Vergleicht_und_aendert_nichts()
    {
        var (damals, heute) = (Lege("Muster AG 2025", Alt, 0, 1), Lege("Muster AG", Neu, 1, 0));
        foreach (var id in new[] { damals, heute }) new Aktenablage(_test.Db).SetzeStand(id, Aktenstand.Abgeschlossen);
        string Inhalt()
        {
            using var v = _test.Db.Oeffnen();
            return string.Join('\n', _test.Tabellen().Order().SelectMany(t => v.Lies($"SELECT * FROM {t}", r => t + string.Join("|", Enumerable.Range(0, r.FieldCount).Select(i => r.GetValue(i))))));
        }
        var vorher = Inhalt();
        Assert.Equal([("DEF-002", Vergleichsstand.Neu), ("DEF-001", Vergleichsstand.Behoben)], V.Lies(heute, null).Bild!.Zeilen.Select(z => (z.RegelId, z.Stand)));
        Assert.Equal(vorher, Inhalt());
    }

    [Fact]
    public void Unpassende_Akte_ist_abgelehnt()
    {
        var (heute, unbewertet) = (Lege("Muster AG", Neu), Lege("Muster AG 2025", Alt, bewerten: false));
        foreach (var mit in new[] { unbewertet, heute, 999 }) Assert.Equal(409, Assert.Throws<Abgelehnt>(() => V.Lies(heute, mit)).Status);
        Assert.Equal(404, Assert.Throws<Abgelehnt>(() => V.Lies(999, null)).Status);
        var leer = V.Lies(unbewertet, null);
        Assert.Equal((0, null), (leer.Kandidaten.Count, leer.Bild));
    }

    [Fact]
    public async Task Seite_bekommt_Worte_statt_Zahlen()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        var leer = await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/vergleich");
        Assert.Equal((0, JsonValueKind.Null), (leer.GetProperty("kandidaten").GetArrayLength(), leer.GetProperty("bild").ValueKind));
        Assert.Equal(HttpStatusCode.Conflict, (await c.GetAsync($"/api/akten/{id}/vergleich?mit={id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/akten/999/vergleich")).StatusCode);
    }
}
