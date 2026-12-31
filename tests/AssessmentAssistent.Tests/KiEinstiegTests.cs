using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

/// <summary>Was der Reiter «KI» zeigt. Alle Daten sind erfunden.</summary>
public sealed class KiEinstiegTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly KiEinstieg _k;
    private readonly long _id;

    public KiEinstiegTests()
    {
        _k = new(_test.Db);
        _id = new Aktenablage(_test.Db).Anlegen("Muster AG").Id;
    }

    public void Dispose() => _test.Dispose();

    private static Regel Regel(int nr, Schwere schwere) => new($"EVT-00{nr}", $"Titel {nr}", "ereignis", ["citrix-worker"], null, [], null,
        schwere, "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false, new([new("Beispiel", nr)], true, Zaehlweise.Summe, null));

    /// <param name="mal">So oft kommen die Ereignisse 1, 2 und so weiter vor.</param>
    private void Bewerte(params int[] mal)
    {
        var zip = new ZipBauer().Bereich("CTX-W001", "defender", new { R1 = 0 }).Bereich("CTX-W001", "ereignis", new
        {
            TageGewaehlt = 14, LetzterStart = "2026-12-24T03:10:00",
            Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-03T08:00:00", TageGelesen = 14 } },
            Quellen = Enumerable.Range(1, 4).Select(id => new { Quelle = "Beispiel", Protokoll = "Application", Ids = new[] { id }, Gelesen = true, Grund = "" }),
            Gruppen = mal.Select((anzahl, i) => new { Quelle = "Beispiel", Id = i + 1, Stufe = "Fehler", Programm = "", Modul = "", Code = "", Anzahl = anzahl, Letzte = "2026-12-26T08:00:00" }).Where(g => g.Anzahl > 0),
            Weitere = Array.Empty<object>(),
        });
        new Importe(_test.Db).Importieren(_id, SammlerZip.Lesen(new MemoryStream(zip.Bauen())), true);
        new Bewertungen(_test.Db).Bewerten(_id, new("1.0", [new("DEF-001", "Einstellung", "defender", ["citrix-worker"], new(["defender/R1"], Vergleich.Gleich, ["1"]), [], null, Schwere.Hoch, "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), false),
            Regel(1, Schwere.Tief), Regel(2, Schwere.Hoch), Regel(3, Schwere.Hoch), Regel(4, Schwere.Mittel)], []));
    }

    /// <summary>Nur was die Liste braucht. Der Inhalt der Analyse spielt hier keine Rolle.</summary>
    private void Analyse(string regelId) => _test.Db.Schreiben(v =>
    {
        var nr = v.Einfuegen("INSERT INTO ki_uebertragung(akte_id, funktion, am, inhalt, ergebnis) VALUES($1, 'Analyse', '2026-12-27T10:00:00Z', '', 'beantwortet')", _id);
        return v.Fuehre("INSERT INTO ki_analyse(akte_id, regel_id, ki_uebertragung_id, daten_vom, angaben, namen, antwort, modell, am) VALUES($1, $2, $3, '2026-12-26T08:00:00', '[]', '[]', '{\"Zusammenfassung\":\"\",\"Ursachen\":[],\"Fehlt\":[]}', 'Beispiel', $4)",
            _id, regelId, nr, new DateTime(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc).AlsText());
    });

    private string[] Ids => [.. _k.Befunde(_id).Select(b => b.RegelId)];

    [Fact]
    public void Ohne_Daten_leer() => Assert.Empty(_k.Befunde(_id));

    [Fact]
    public void Nur_abweichende_Befunde_zu_Ereignissen()
    {
        Bewerte(0, 7);
        Assert.Equal(new KiBefund("EVT-002", "Titel 2", Schwere.Hoch, Status.Abweichend, 7, 1, false, true, false, null), Assert.Single(_k.Befunde(_id)));
    }

    [Fact]
    public void Nach_Schwere_dann_Anzahl()
    {
        Bewerte(90, 7, 12, 30);
        Assert.Equal(["EVT-003", "EVT-002", "EVT-004", "EVT-001"], Ids);
    }

    [Fact]
    public void Akzeptierter_steht_nur_mit_Analyse_da()
    {
        Bewerte(0, 7, 12);
        new Bearbeitungen(_test.Db).Akzeptieren(_id, "EVT-003", "Grund");
        Assert.Equal(["EVT-002"], Ids);
        Analyse("EVT-003");
        Assert.Equal(["EVT-002", "EVT-003"], Ids); // Akzeptiertes steht hinten
        Assert.True(_k.Befunde(_id)[1] is { Akzeptiert: true, Moeglich: true, AnalyseVom: not null });
    }

    [Fact]
    public void Analyse_bleibt_auffindbar_wenn_der_Befund_nicht_mehr_abweicht()
    {
        Bewerte(0, 7, 12);
        Analyse("EVT-003");
        Bewerte(0, 7);
        Assert.Equal(["EVT-002", "EVT-003"], Ids);
        Assert.True(_k.Befunde(_id)[1] is { Moeglich: false, Status: Status.Erfuellt, Anzahl: 0 });
    }

    [Fact]
    public void Kopf_zaehlt_was_sich_analysieren_laesst()
    {
        int Kopf() => new Uebersicht(_test.Db).Kopf(_id).Ki;
        Assert.Equal(0, Kopf());
        Bewerte(5, 7, 12);
        Assert.Equal(3, Kopf());
        new Bearbeitungen(_test.Db).Akzeptieren(_id, "EVT-003", "Grund");
        Analyse("EVT-003");
        Assert.Equal(2, Kopf());
    }

    [Fact]
    public async Task Endpunkt_nennt_den_Stand_ohne_den_Schluessel()
    {
        await using var app = new AppFactory { KiAblage = new() { Wert = NachgestellteKi.Schluessel } };
        var c = app.Client();
        await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" });
        await c.PostAsync("/api/akten/1/import", new ByteArrayContent(new ZipBauer().Bereich("CTX-W001", "ereignis", new
        {
            TageGewaehlt = 14, Protokolle = Array.Empty<object>(), Quellen = Array.Empty<object>(), Gruppen = Array.Empty<object>(),
            Weitere = new[] { new { Quelle = "Application Hang", Id = 1002, Protokoll = "Application", Stufe = "Fehler", Anzahl = 5 } },
        }).Bauen()));
        var text = await c.GetStringAsync("/api/akten/1/ki");
        Assert.DoesNotContain(NachgestellteKi.Schluessel, text);
        var ki = JsonSerializer.Deserialize<JsonElement>(text);
        Assert.Equal((true, true, false), (ki.GetProperty("schluesselVorhanden").GetBoolean(), ki.GetProperty("schluesselAenderbar").GetBoolean(), ki.GetProperty("demo").GetBoolean()));
        Assert.Equal(0, ki.GetProperty("befunde").GetArrayLength());
        Assert.Equal("Application Hang", Assert.Single(ki.GetProperty("ereignisse").EnumerateArray()).GetProperty("quelle").GetString());
        Assert.Empty(app.Ki.Anfragen);
    }
}
