using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Mehrere Abende desselben Systems. Alle Daten sind erfunden.</summary>
public sealed class EreignisverlaufTests
{
    private static readonly DateTime Ende = new(2026, 12, 13, 20, 0, 0);
    private const string Absturz = "Application Error";

    /// <summary>Ein Lauf um 20:00, dessen Protokolle «stunden» zurückreichen.</summary>
    private static Abend Lauf(DateTime bis, double stunden, DateTime[] zeiten, bool mitStunden = true, bool gelesen = true, string grund = "", int? anzahl = null, DateTime? start = null, bool seitStart = false, string programm = "outlook.exe")
    {
        var von = bis.AddHours(-stunden);
        DateTime[] sortiert = [.. zeiten.OrderDescending()];
        var gruppe = new Dictionary<string, object?>
        {
            ["Quelle"] = Absturz, ["Id"] = 1000, ["Protokoll"] = "Application", ["Stufe"] = "Fehler", ["Programm"] = programm, ["Modul"] = "", ["Code"] = "", ["Textklasse"] = "",
            ["Anzahl"] = anzahl ?? zeiten.Length, ["AnzahlBenutzer"] = 2, ["MaxMillisekunden"] = 0, ["Erste"] = sortiert.LastOrDefault(), ["Letzte"] = sortiert.FirstOrDefault(),
            ["Name"] = "", ["Grund"] = "", ["Einstufung"] = "", ["Zeitpunkte"] = sortiert.Take(20),
        };
        if (mitStunden) gruppe["JeStunde"] = zeiten.GroupBy(z => z.ToString("yyyy-MM-ddTHH")).ToDictionary(g => g.Key, g => g.Count());
        return new(bis.ToString("s"), JsonSerializer.SerializeToElement(new
        {
            TageGewaehlt = 14, Von = bis.AddDays(-14), Bis = bis, LetzterStart = start, DoppelteStunden = Array.Empty<string>(),
            Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = von, TageGelesen = Math.Round(stunden / 24, 1), SeitStart = seitStart, VorStart = 0 } },
            Quellen = new[] { new { Quelle = Absturz, Protokoll = "Application", Ids = new[] { 1000 }, Gelesen = gelesen, Grund = grund } },
            Gruppen = zeiten.Length == 0 ? [] : new[] { gruppe }, Weitere = Array.Empty<object>(), Addins = Array.Empty<object>(),
            Richtlinienlaeufe = new { Gelesen = true, Grund = "", AeltesterEintrag = von, Zeitpunkte = new[] { bis.AddHours(-1) } },
        }));
    }

    private static DateTime Tag(int zurueck, int stunde, int minute = 0) => Ende.Date.AddDays(-zurueck).AddHours(stunde).AddMinutes(minute);
    private static JsonElement Zusammen(int tage, params Abend[] abende) => Ereignisverlauf.Zusammen(abende, Ereignisverlauf.Ab(Ende, tage), tage);
    private static JsonElement Gruppe(JsonElement d) => d.GetProperty("Gruppen").EnumerateArray().Single();
    private static int Anzahl(JsonElement d) => d.GetProperty("Gruppen").EnumerateArray().Sum(g => g.GetProperty("Anzahl").GetInt32());
    private static double Gelesen(JsonElement d) => d.GetProperty("Protokolle")[0].GetProperty("TageGelesen").GetDouble();
    private static SystemDaten System(JsonElement d) => new("CTX-W001", "Worker", new Dictionary<string, Bereichsstand> { ["ereignis"] = new("gelesen", "", []) }, new Dictionary<string, JsonElement> { ["ereignis"] = d }) { Beginn = Ende.ToString("s") };
    private static Regel Regel { get; } = new("EVT-901", "Test", "ereignis", ["citrix-worker"], null, [], null, Schwere.Mittel, "", "", "https://example.com", new(2026, 12, 1), false,
        new([new(Absturz, 1000)], false, Zaehlweise.Summe, null));
    private static Ergebnis Pruefe(JsonElement d) => Ereignisse.Pruefe(Regel, new("test", [Regel], []), [System(d)], new() { MindestensTage = 7 });

    private static Abend[] Jeden(int abende, double stunden, Func<int, DateTime[]> zeiten) => [.. Enumerable.Range(0, abende).Select(i => Lauf(Ende.AddDays(-i), stunden, zeiten(i)))];

    [Fact]
    public void Geloeschte_Protokolle_zaehlen_zusammen()
    {
        var d = Zusammen(14, Jeden(14, 19, i => [Tag(i, 9), Tag(i, 14, 30)]));
        Assert.Equal(28, Anzahl(d));
        Assert.Equal(Math.Round(14 * 19 / 24.0, 1), Gelesen(d));
        Assert.Equal(20, Gruppe(d).GetProperty("Zeitpunkte").GetArrayLength());
        Assert.Equal(14, Gruppe(d).GetProperty("JeTag").EnumerateObject().Count(t => t.Value.GetInt32() == 2));
        Assert.Equal(Tag(13, 9), Gruppe(d).GetProperty("Erste").GetDateTime());
        Assert.Equal(Tag(0, 14, 30), Gruppe(d).GetProperty("Letzte").GetDateTime());
        Assert.Equal(14, Ereignisverlauf.Gelesen(new("2026-12-01T20:00:00", d)).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ueberschneidende_Abende_zaehlen_nichts_doppelt(bool mitStunden)
    {
        DateTime[] alle = [Tag(8, 9), Tag(6, 9), Tag(6, 9, 5), Tag(5, 12), Tag(3, 15)];
        var d = Zusammen(14, [.. Enumerable.Range(0, 3).Select(i => Lauf(Ende.AddDays(-i), 14 * 24, alle, mitStunden))]);
        Assert.Equal(5, Anzahl(d));
        Assert.Equal(14, Gelesen(d));
        Assert.Single(Ereignisverlauf.Gelesen(new("2026-12-01T20:00:00", d)));
    }

    [Fact]
    public void In_derselben_Stunde_gilt_die_hoechste_Zahl()
    {
        DateTime[] sechs = [.. Enumerable.Range(0, 6).Select(i => Tag(1, 19, i * 5))];
        Assert.Equal(6, Anzahl(Zusammen(14, Lauf(Tag(1, 19, 10), 10, sechs[..2]), Lauf(Ende, 30, sechs))));
    }

    [Fact]
    public void Derselbe_Zeitpunkt_steht_nur_einmal_da()
    {
        var d = Zusammen(14, Lauf(Ende, 48, [Tag(1, 9), Tag(1, 9)]), Lauf(Ende.AddDays(-1), 48, [Tag(1, 9), Tag(1, 9)]));
        Assert.Equal(2, Anzahl(d));
        Assert.Equal(2, Gruppe(d).GetProperty("Zeitpunkte").GetArrayLength());
    }

    [Fact]
    public void Ein_fehlender_Abend_ist_eine_Luecke()
    {
        var d = Zusammen(14, [.. Jeden(5, 19, _ => []).Where((_, i) => i != 2)]);
        Assert.Equal(Math.Round(4 * 19 / 24.0, 1), Gelesen(d));
        Assert.DoesNotContain(Ereignisverlauf.Gelesen(new("2026-12-01T20:00:00", d)), z => z.Von.Date == Tag(2, 0));
    }

    [Fact]
    public void Kein_Ereignis_gilt_erst_ab_sieben_wirklich_gelesenen_Tagen()
    {
        Assert.Equal(Status.Erfuellt, Pruefe(Zusammen(14, Jeden(7, 24, _ => []))).Status);
        var wenig = Pruefe(Zusammen(14, Jeden(7, 19, _ => [])));
        Assert.Equal(Status.NichtPruefbar, wenig.Status);
        Assert.Contains("5 von 14 Tagen", wenig.Einzeln[0].Grund);
        Assert.Equal(Status.Erfuellt, Pruefe(Zusammen(7, Lauf(Ende, 14 * 24, []), Lauf(Ende.AddDays(-1), 14 * 24, []))).Status);
    }

    [Fact]
    public void Was_vor_dem_Zeitraum_liegt_zaehlt_nicht()
    {
        var d = Zusammen(7, Lauf(Ende, 14 * 24, [Tag(10, 9), Tag(2, 9)]), Lauf(Ende.AddDays(-12), 19, [Tag(12, 9)]));
        Assert.Equal(1, Anzahl(d));
        Assert.Equal(Tag(2, 9), Gruppe(d).GetProperty("Erste").GetDateTime());
        Assert.Equal(7, Gelesen(d));
    }

    [Fact]
    public void Aelterer_Sammler_ohne_Stunden_zaehlt_ganz_solange_sich_nichts_ueberschneidet()
    {
        DateTime[] Viele(int i) => [.. Enumerable.Range(0, 30).Select(m => Tag(i, 8, m))];
        var d = Zusammen(14, [.. Enumerable.Range(0, 3).Select(i => Lauf(Ende.AddDays(-i), 19, Viele(i), mitStunden: false))]);
        Assert.Equal(90, Anzahl(d));
        Assert.Equal([30, 30, 30], Gruppe(d).GetProperty("JeTag").EnumerateObject().Select(t => t.Value.GetInt32()));
    }

    [Fact]
    public void Aelterer_Sammler_ueberschneidend_gilt_nur_der_neuere()
    {
        DateTime[] viele = [.. Enumerable.Range(0, 30).Select(m => Tag(3, 8, m))];
        Assert.Equal(30, Anzahl(Zusammen(14, [.. Enumerable.Range(0, 3).Select(i => Lauf(Ende.AddDays(-i), 14 * 24, viele, mitStunden: false))])));
        // Gemischt, in beiden Richtungen
        Assert.Equal(30, Anzahl(Zusammen(14, Lauf(Ende, 14 * 24, viele), Lauf(Ende.AddDays(-1), 14 * 24, viele, mitStunden: false))));
        Assert.Equal(30, Anzahl(Zusammen(14, Lauf(Ende, 14 * 24, viele, mitStunden: false), Lauf(Ende.AddDays(-1), 14 * 24, viele))));
        // Die Seite sagt es
        Assert.Equal([Ende.AddDays(-1)], Ereignisverlauf.Ueberschnitten(Zusammen(14, Lauf(Ende, 14 * 24, viele), Lauf(Ende.AddDays(-1), 14 * 24, viele, mitStunden: false))));
        Assert.Empty(Ereignisverlauf.Ueberschnitten(Zusammen(14, Lauf(Ende, 14 * 24, viele), Lauf(Ende.AddDays(-1), 14 * 24, viele))));
    }

    [Fact]
    public void Aelterer_Sammler_vor_dem_Zeitraum_zaehlt_nur_was_sicher_darin_liegt()
    {
        DateTime[] viele = [.. Enumerable.Range(0, 30).Select(i => Tag(12 - i / 3, 8, i))];
        var d = Zusammen(7, Lauf(Ende, 14 * 24, viele, mitStunden: false), Lauf(Ende.AddDays(-1), 1, []));
        Assert.InRange(Anzahl(d), 1, viele.Count(z => z >= Ereignisverlauf.Ab(Ende, 7)));
    }

    [Fact]
    public void Reihenfolge_spielt_keine_Rolle()
    {
        var abende = Jeden(6, 30, i => [Tag(i, 9), Tag(i, 19, 30)]);
        Assert.Equal(Zusammen(14, abende).GetRawText(), Zusammen(14, [.. abende.Reverse()]).GetRawText());
    }

    [Fact]
    public void Verschiedene_Programme_bleiben_getrennt()
    {
        var d = Zusammen(14, Lauf(Ende, 19, [Tag(0, 9)]), Lauf(Ende.AddDays(-1), 19, [Tag(1, 9)], programm: "excel.exe"));
        Assert.Equal(2, d.GetProperty("Gruppen").GetArrayLength());
    }

    [Fact]
    public void Quelle_nur_teilweise_gelesen_verkuerzt_die_Dauer()
    {
        var abende = Jeden(8, 24, _ => []);
        for (var i = 0; i < 5; i++) abende[i] = Lauf(Ende.AddDays(-i), 24, [], gelesen: false, grund: "Zugriff verweigert");
        var e = Pruefe(Zusammen(14, abende));
        Assert.Equal(Status.NichtPruefbar, e.Status);
        Assert.Contains("3 von 14 Tagen", e.Einzeln[0].Grund);
    }

    [Fact]
    public void Abgeschnittener_Abend_bleibt_eine_Luecke()
    {
        var abende = Jeden(8, 24, _ => []);
        abende[3] = Lauf(Ende.AddDays(-3), 24, [], grund: "Abgeschnitten nach 5000 Einträgen");
        Assert.Equal(Status.NichtPruefbar, Pruefe(Zusammen(14, abende)).Status);
    }

    [Fact]
    public void Worker_mit_neuen_Protokollen_nach_jedem_Start_kennen_alle_Starts()
    {
        var abende = Enumerable.Range(0, 4).Select(i => Lauf(Ende.AddDays(-i), 40, [Tag(i, 3, 5)], start: Tag(i, 3), seitStart: true)).ToArray();
        var d = Zusammen(14, abende);
        Assert.Equal(Math.Round(4 * 17 / 24.0, 1), Gelesen(d));
        Assert.True(d.GetProperty("Protokolle")[0].GetProperty("SeitStart").GetBoolean());
        Assert.Equal(4, Ereignisse.LetzteStarts(System(d)).Count());
        Assert.Equal(4, Zusammenhang.NachStart([System(d)])("CTX-W001", [.. Enumerable.Range(0, 4).Select(i => Tag(i, 3, 5))]));
    }

    [Fact]
    public void Seit_dem_Beheben_zaehlt_genau_und_nur_gelesene_Zeit()
    {
        DateTime[] Viele(int i) => [.. Enumerable.Range(0, 30).Select(m => Tag(i, 8, m))];
        var d = Zusammen(14, Jeden(6, 19, Viele));
        var n = Ereignisse.Seit(Pruefe(d), [], System(d), Tag(3, 0), new() { MindestensTage = 7 });
        Assert.Equal((90 + 30, false), (n.Anzahl, n.Mindestens));
        Assert.Equal(Math.Round((3 * 19 + 19) / 24.0, 1), n.Tage);
    }

    [Fact]
    public void Umstellung_auf_Winterzeit_zaehlt_nichts_doppelt()
    {
        var bis = new DateTime(2026, 10, 25, 20, 0, 0);
        DateTime[] zweimal = [new(2026, 10, 25, 2, 10, 0), new(2026, 10, 25, 2, 10, 0)];
        var d = Ereignisverlauf.Zusammen([Lauf(bis, 24, zweimal), Lauf(bis.AddDays(1), 48, zweimal)], Ereignisverlauf.Ab(bis.AddDays(1), 14), 14);
        Assert.Equal(2, Anzahl(d));
    }

    [Fact]
    public void Unbrauchbare_Stunden_aus_einem_ZIP_brechen_nichts_ab()
    {
        var kaputt = JsonSerializer.SerializeToElement(new { Anzahl = 3, JeStunde = new Dictionary<string, object> { ["gestern"] = 3 } });
        Assert.Null(Ereignisverlauf.JeStunde(kaputt));
        Assert.Null(Ereignisverlauf.JeStunde(JsonSerializer.SerializeToElement(new { Anzahl = 3, JeStunde = new Dictionary<string, object> { ["2026-12-10T14"] = 2 } })));
        Assert.Null(Ereignisverlauf.JeStunde(JsonSerializer.SerializeToElement(new { Anzahl = 3, JeStunde = new Dictionary<string, object> { ["2026-12-10T14"] = "x" } })));
    }
}
