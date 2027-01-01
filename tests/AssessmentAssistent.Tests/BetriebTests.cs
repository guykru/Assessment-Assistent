using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public class BetriebTests
{
    private static readonly Grenzwerte Grenzen = new();

    private static SystemDaten System(string name, string modus, string daten, string beginn = "2026-12-11T09:00:00", params (string Bereich, Bereichsstand Stand)[] staende) =>
        Umgebungsmuster.Worker(name, daten, staende) with { Modus = modus, Beginn = beginn };

    private static string Citrix(string anmeldung = "", string worker = "") => $$"""
        { "citrix": { "Von": "2026-11-11T00:00:00", "Bis": "2026-12-11T09:00:00", "Verschluesselt": true {{(anmeldung == "" ? "" : ", \"Anmeldung\": " + anmeldung)}} {{(worker == "" ? "" : $", \"Worker\": [{worker}]")}} } }
        """;
    private const string Anmeldung = """
        { "Anzahl": 3412, "MedianMs": 47000, "P90Ms": 82000, "Phasen": [{ "Name": "Brokering", "Anzahl": 3412, "MedianMs": 1240 }, { "Name": "Start der Maschine", "Anzahl": 0, "MedianMs": null }, { "Name": "Gruppenrichtlinien", "Anzahl": 3380, "MedianMs": 18600 }] }
        """;
    private static string Gpo(int anzahl, long median) => $$"""{ "anmeldung": { "TageGelesen": 14, "Anzahl": {{anzahl}}, "MedianMs": {{median}}, "Erweiterungen": [{ "Name": "Ordnerumleitung", "Anzahl": {{anzahl}}, "MedianMs": {{median / 2}} }] } }""";
    private static string Worker(string name, string gruppe, int sitzungen, string stunden, string cpuMax = "91", string speicherMax = "74") =>
        $$"""{ "Name": "{{name}}", "Gruppe": "{{gruppe}}", "SitzungenMax": {{sitzungen}}, "CpuMax": {{cpuMax}}, "SpeicherMax": {{speicherMax}}, "Stunden": [{{stunden}}] }""";
    private static string Stunde(int stunde, int anzahl, string cpu, string max, string speicher = "50", string speicherMax = "60") =>
        $$"""{ "Stunde": {{stunde}}, "Anzahl": {{anzahl}}, "Cpu": {{cpu}}, "CpuMax": {{max}}, "Speicher": {{speicher}}, "SpeicherMax": {{speicherMax}} }""";
    private static string Container(double frei, string verwaist = """{ "Anzahl": 17, "GroesseGB": 212 }""", int anzahl = 412) => FormattableString.Invariant($$"""
        { "container": { "Anzahl": {{anzahl}}, "GroesseGB": 4100, "Klassen": { "Bis5": 161, "Bis15": 148, "Bis30": 84, "Ueber30": 19 }, "Ohne90Tage": 58, "Verwaist": {{verwaist}}, "KontoNichtPruefbar": 3, "FreiGB": {{frei}}, "GesamtGB": 1000 } }
        """);

    [Fact]
    public void Citrix_geht_vor_Gruppenrichtlinien()
    {
        var a = Betrieb.Anmeldung([System("M1", "Verwaltungsserver", Citrix(Anmeldung)), System("W1", "Worker", Gpo(10, 70000))], Grenzen)!;
        Assert.Equal((false, 3412, 47.0, 82.0, "Gruppenrichtlinien", false), (a.NurGruppenrichtlinien, a.Anzahl, a.Median, a.Langsamste10!.Value, a.Laengste, a.Auffaellig));
        Assert.Equal([new("Brokering", 1.2), new("Start der Maschine", null), new("Gruppenrichtlinien", 18.6)], a.Phasen);
        Assert.True(Betrieb.Anmeldung([System("M1", "Verwaltungsserver", Citrix(Anmeldung))], Grenzen with { AnmeldungSekunden = 47 })!.Auffaellig);
    }

    /// <summary>Der Bericht darf nicht davon abhängen, in welcher Sprache Windows läuft.</summary>
    [Theory]
    [InlineData("de-CH")]
    [InlineData("sv-SE")] // Dort steht «ä» hinter «z»
    [InlineData("")]
    public void Gruppen_stehen_in_jeder_Sprache_gleich(string sprache)
    {
        var vorher = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(sprache);
            var worker = string.Join(", ", new[] { "ä", "Z", "b" }.Select((g, i) => Worker($"W{i}", g, 1, Stunde(9, 5, "10", "20"))));
            Assert.Equal(["b", "Z", "ä"], Betrieb.Auslastung([System("M1", "Verwaltungsserver", Citrix("", worker))])!.Gruppen.Select(g => g.Name));
        }
        finally { CultureInfo.CurrentCulture = vorher; }
    }

    /// <summary>Windows nennt die Dauer der Gruppenrichtlinien in ganzen Sekunden. 0 heisst also: unter einer Sekunde.</summary>
    [Fact]
    public void Null_Sekunden_heissen_unter_einer_Sekunde()
    {
        AssessmentAssistent.Berichte.Auswertungsteil Teil(long median) =>
            AssessmentAssistent.Berichte.Auswertungskapitel.Betrieb(Betriebsbild.Berechne([System("W1", "Worker", Gpo(4, median))], Grenzen), Grenzen, new HashSet<string>(), _ => 1).Single(t => t.Titel == "Anmeldedauer");
        Assert.StartsWith("Median unter 1 s für die Gruppenrichtlinien", Teil(0).Einleitung);
        Assert.Equal(["Ordnerumleitung", "unter 1 s"], Teil(0).Zeilen.Single());
        Assert.StartsWith("Median 1 s ", Teil(1000).Einleitung);
        var citrix = Citrix(Anmeldung.Replace("82000", "0").Replace("47000", "0"), Worker("W1", "Büro", 1, Stunde(9, 5, "10", "20")));
        Assert.DoesNotContain("Jede zehnte", AssessmentAssistent.Berichte.Auswertungskapitel.Betrieb(Betriebsbild.Berechne([System("V1", "Verwaltungsserver", citrix)], Grenzen), Grenzen, new HashSet<string>(), _ => 1).Single(t => t.Titel == "Anmeldedauer").Einleitung);
    }

    [Fact]
    public void Ohne_Citrix_nur_Gruppenrichtlinien()
    {
        SystemDaten[] systeme = [System("W1", "Worker", Gpo(30, 20000)), System("W2", "Worker", Gpo(10, 60000))];
        var a = Betrieb.Anmeldung(systeme, Grenzen)!;
        Assert.Equal((true, 40, 20.0, null, "Ordnerumleitung"), (a.NurGruppenrichtlinien, a.Anzahl, a.Median, a.Langsamste10, a.Laengste));
        Assert.Contains("Nur die Gruppenrichtlinien sind gemessen, die übrige Anmeldung fehlt: Citrix nicht gelesen", Betriebsbild.Berechne(systeme, Grenzen).Anmeldung.Luecken);
        Assert.Null(Betrieb.Anmeldung([System("W1", "Worker", """{ "anmeldung": { "TageGelesen": 14, "Anzahl": 0, "MedianMs": null, "Erweiterungen": [] } }""")], Grenzen));
    }

    [Fact]
    public void Mittel_aller_Worker_ist_nach_Stunden_gewichtet()
    {
        var a = Betrieb.Auslastung([System("M1", "Verwaltungsserver", Citrix("", Worker("W1", "Büro", 31, Stunde(9, 30, "60", "91")) + "," + Worker("W2", "Büro", 12, Stunde(9, 10, "20", "44"), "44", "79")))])!;
        Assert.Equal(new Stundenwert(9, 50, 91, 50, 60), a.Stunden[9]);
        Assert.Equal(new Gruppenzeile("Büro", 2, 31, 91, "W1", 79, "W2"), Assert.Single(a.Gruppen));
        Assert.Equal((new DateTime(2026, 11, 11), new DateTime(2026, 12, 11, 9, 0, 0)), (a.Von, a.Bis));
    }

    [Fact]
    public void Stunde_ohne_Werte_bleibt_leer()
    {
        var a = Betrieb.Auslastung([System("M1", "Verwaltungsserver", Citrix("", Worker("W1", "", 1, Stunde(9, 5, "10", "20", "null", "null"), "20", "null")))])!;
        Assert.Equal(24, a.Stunden.Count);
        Assert.Equal(new Stundenwert(3, null, null, null, null), a.Stunden[3]);
        Assert.Equal(new Stundenwert(9, 10, 20, null, null), a.Stunden[9]);
        Assert.Equal(new Gruppenzeile("ohne Gruppe", 1, 1, 20, "W1", null, ""), Assert.Single(a.Gruppen));
    }

    [Theory]
    [InlineData(200, false)]
    [InlineData(199, true)]
    public void Genau_20_Prozent_frei_ist_nicht_auffaellig(double frei, bool wenig)
    {
        var c = Betrieb.Container([System("M1", "Verwaltungsserver", Container(frei))])!;
        Assert.Equal((wenig, frei / 10), (c.WenigPlatz, c.FreiProzent));
        Assert.Equal([161, 148, 84, 19], c.Klassen.Select(k => k.Anzahl));
        Assert.Equal((412, 58, 17, 212.0, 3), (c.Anzahl, c.Ohne90Tage, c.Verwaist, c.VerwaistGB, c.KontoNichtPruefbar));
    }

    [Fact]
    public void Verwaist_null_heisst_nicht_pruefbar()
    {
        var c = Betrieb.Container([System("M1", "Verwaltungsserver", Container(500, "null"))])!;
        Assert.Equal((null, null), (c.Verwaist, c.VerwaistGB));
    }

    [Fact]
    public void Zwei_Verwaltungsserver_zaehlen_Container_nicht_doppelt()
    {
        SystemDaten[] systeme = [System("M1", "Verwaltungsserver", Container(500, anzahl: 400), "2026-12-12T09:00:00"), System("M2", "Verwaltungsserver", Container(500, anzahl: 390), "2026-12-01T09:00:00")];
        Assert.Equal(400, Betrieb.Container(systeme)!.Anzahl);
        Assert.Equal(400, Betrieb.Container([.. systeme.Reverse()])!.Anzahl);
    }

    [Fact]
    public void Neuster_Stand_ohne_Werte_verdeckt_aeltere_nicht()
    {
        SystemDaten[] systeme = [System("M1", "Verwaltungsserver", Citrix(Anmeldung), "2026-12-01T09:00:00"),
            System("M2", "Verwaltungsserver", """{ "gpo": {} }""", "2026-12-12T09:00:00", ("citrix", Umgebungsmuster.NichtGelesen("Leserolle in Citrix fehlt")))];
        Assert.Equal(3412, Betriebsbild.Berechne(systeme, Grenzen).Anmeldung.Inhalt!.Anzahl);
    }

    [Fact]
    public void Luecken_nennen_den_Grund()
    {
        var leer = Betriebsbild.Berechne([System("W1", "Worker", Umgebungsmuster.Version())], Grenzen);
        Assert.False(leer.Vorhanden);
        var b = Betriebsbild.Berechne([System("M1", "Verwaltungsserver", """{ "gpo": {} }""", "2026-12-11T09:00:00", ("citrix", Umgebungsmuster.NichtGelesen("Leserolle in Citrix fehlt")))], Grenzen);
        Assert.True(b.Vorhanden);
        Assert.Equal(["Citrix: Leserolle in Citrix fehlt"], b.Auslastung.Luecken);
        Assert.Equal(["Citrix: Leserolle in Citrix fehlt", "Gruppenrichtlinien: nicht gelesen"], b.Anmeldung.Luecken);
        Assert.Equal(["Freigabe der Container nicht gelesen"], b.Container.Luecken);
        // Fehlt nur die Auslastung, ist die Anmeldung vollständig
        b = Betriebsbild.Berechne([System("M1", "Verwaltungsserver", Citrix(Anmeldung), "2026-12-11T09:00:00", ("citrix", Umgebungsmuster.Teilweise("Keine Stundenwerte zur Auslastung gespeichert", "Worker")))], Grenzen);
        Assert.Empty(b.Anmeldung.Luecken);
        Assert.Null(b.Auslastung.Inhalt);
        Assert.Equal(["Citrix: Keine Stundenwerte zur Auslastung gespeichert"], b.Auslastung.Luecken);
    }

    /// <summary>Citrix behält je nach Lizenz nur wenige Tage. Gezeigt wird, was gelesen wurde.</summary>
    [Fact]
    public void Zeitraum_ist_der_wirklich_gelesene()
    {
        var daten = Citrix(Anmeldung.Replace("\"Anzahl\": 3412, \"MedianMs\": 47000", "\"Von\": \"2026-12-04T07:00:00\", \"Bis\": \"2026-12-10T08:00:00\", \"Anzahl\": 3412, \"MedianMs\": 47000"), Worker("W1", "Büro", 1, Stunde(9, 5, "10", "20")))
            .Replace("\"Verschluesselt\"", "\"AuslastungVon\": \"2026-12-01T00:00:00\", \"AuslastungBis\": \"2026-12-09T00:00:00\", \"Einzelplaetze\": 23, \"Verschluesselt\"");
        SystemDaten[] s = [System("M1", "Verwaltungsserver", daten)];
        var (a, l) = (Betrieb.Anmeldung(s, Grenzen)!, Betrieb.Auslastung(s)!);
        Assert.Equal((new DateTime(2026, 12, 4, 7, 0, 0), new DateTime(2026, 12, 10, 8, 0, 0)), (a.Von!.Value, a.Bis!.Value));
        Assert.Equal((new DateTime(2026, 12, 1), new DateTime(2026, 12, 9), 23), (l.Von, l.Bis, l.Einzelplaetze));
    }

    [Fact]
    public void Gleicher_Worker_in_anderer_Schreibweise_zaehlt_einmal()
    {
        SystemDaten[] s = [System("M1", "Verwaltungsserver", Citrix("", Worker("CTX-W1", "Büro", 1, Stunde(9, 5, "10", "20")))), System("M2", "Verwaltungsserver", Citrix("", Worker("ctx-w1", "Büro", 1, Stunde(9, 5, "10", "20"))))];
        Assert.Equal(1, Assert.Single(Betrieb.Auslastung(s)!.Gruppen).Worker);
    }

    /// <summary>Was angezeigt wird und was als auffällig gilt, darf sich nicht widersprechen.</summary>
    [Fact]
    public void Verglichen_wird_der_gerundete_Wert()
    {
        Assert.True(Betrieb.Anmeldung([System("M1", "Verwaltungsserver", Citrix(Anmeldung.Replace("47000", "59960")))], Grenzen)!.Auffaellig);
        Assert.False(Betrieb.Anmeldung([System("M1", "Verwaltungsserver", Citrix(Anmeldung.Replace("47000", "59940")))], Grenzen)!.Auffaellig);
        Assert.Equal(85, Assert.Single(Betrieb.Auslastung([System("M1", "Verwaltungsserver", Citrix("", Worker("W1", "Büro", 1, Stunde(9, 5, "10", "20"), "84.5")))])!.Gruppen).CpuMax);
    }

    [Theory]
    [InlineData("1e300")]
    [InlineData("-5")]
    [InlineData("1e999")]
    [InlineData("99999999999")]
    public void Unsinnige_Zahlen_lassen_die_Seiten_benutzbar(string zahl)
    {
        var betrieb = Citrix(Anmeldung.Replace("3412", zahl).Replace("47000", zahl).Replace("1240", zahl), Worker("W1", "Büro", 1, Stunde(9, 5, zahl, zahl), zahl, zahl).Replace("\"SitzungenMax\": 1", "\"SitzungenMax\": " + zahl));
        var container = Container(500).Replace("412", zahl).Replace("58", zahl).Replace("1000", zahl);
        SystemDaten[] s = [System("M1", "Verwaltungsserver", betrieb), System("M2", "Verwaltungsserver", container), System("W1", "Worker", Gpo(1, 2).Replace("1,", zahl + ",")), System("W2", "Worker", Gpo(1, 2).Replace("1,", zahl + ","))];
        var b = Betriebsbild.Berechne(s, Grenzen);
        JsonSerializer.Serialize(b); // Unendlich liesse sich nicht senden
        Assert.All(b.Auslastung.Inhalt!.Gruppen, g => Assert.Null(g.CpuMax));
        Assert.Null(b.Auslastung.Inhalt!.Stunden[9].CpuMax);
        Assert.True(b.Container.Inhalt!.Anzahl >= 0);
        Assert.True(b.Container.Inhalt!.FreiProzent is null or (>= 0 and <= 100));
        Betrieb.Anmeldung([.. s.Skip(2)], Grenzen);
    }

    /// <summary>Leere Karten ohne ein Wort sehen aus wie «alles in Ordnung».</summary>
    [Fact]
    public void Ohne_Inhalt_steht_immer_ein_Satz_da()
    {
        var b = Betriebsbild.Berechne([System("M1", "Verwaltungsserver", Citrix(), "2026-12-11T09:00:00")], Grenzen);
        Assert.Equal(["Citrix: Für den Zeitraum gibt es keine Werte"], b.Auslastung.Luecken);
        Assert.Equal("keine Werte", b.Auslastung.Kurz);
        Assert.Equal(("keine Werte", "nicht gelesen"), (b.Anmeldung.Kurz, b.Container.Kurz));
        Assert.NotEmpty(b.Anmeldung.Luecken);
        b = Betriebsbild.Berechne([System("M1", "Verwaltungsserver", """{ "gpo": {} }""", "2026-12-11T09:00:00", ("citrix", Umgebungsmuster.NichtGelesen("Leserolle in Citrix fehlt")))], Grenzen);
        Assert.Equal(("nicht gelesen", "nicht gelesen"), (b.Auslastung.Kurz, b.Anmeldung.Kurz));
    }

    [Fact]
    public async Task Seite_bekommt_alles_und_die_Abwahl()
    {
        await using var app = new AppFactory();
        var c = app.Client();
        var id = (await (await c.PostAsJsonAsync("/api/akten", new { name = "Muster AG" })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        string Teil(string json, string name) => JsonDocument.Parse(json).RootElement.GetProperty(name).GetRawText();
        var zip = new ZipBauer().Modus("Verwaltungsserver").Bereich("M1", "citrix", Teil(Citrix(Anmeldung, Worker("W1", "Büro", 31, Stunde(9, 30, "60", "91"))), "citrix")).Bereich("M1", "container", Teil(Container(140), "container"));
        (await c.PostAsync($"/api/akten/{id}/import", new ByteArrayContent(zip.Bauen()))).EnsureSuccessStatusCode();
        (await c.PutAsJsonAsync($"/api/akten/{id}/auswertungen/auslastung/bericht", new { imBericht = false })).EnsureSuccessStatusCode();
        var b = await c.GetFromJsonAsync<JsonElement>($"/api/akten/{id}/betrieb");
        Assert.True(b.GetProperty("vorhanden").GetBoolean());
        Assert.Equal("Citrix: " + Umgebungsbild.AlterSammler, b.GetProperty("fehlschlaege").GetProperty("luecken")[0].GetString());
        Assert.StartsWith("https://docs.citrix.com/", b.GetProperty("quellen").GetProperty("fehlschlaege").GetProperty("quelle").GetString());
        Assert.Equal((true, false, true), (An("anmeldung"), An("auslastung"), An("container")));
        Assert.Equal("bis 5 GB", b.GetProperty("container").GetProperty("inhalt").GetProperty("klassen")[0].GetProperty("name").GetString());
        Assert.Equal(24, b.GetProperty("auslastung").GetProperty("inhalt").GetProperty("stunden").GetArrayLength());
        Assert.StartsWith("https://learn.microsoft.com/", b.GetProperty("quellen").GetProperty("container").GetProperty("quelle").GetString());
        bool An(string name) => b.GetProperty(name).GetProperty("imBericht").GetBoolean();
    }
}
