using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Tests;

public sealed class ListenTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-listen-").FullName;

    private const string Gueltig = """
        termine:
          - id: SUP-001
            produkt: Beispiel 1
            programm: Beispiel*
            version_beginnt: "1."
            termin: 2027-03
            hinweis: Erfundener Hinweis
            quelle: https://learn.microsoft.com/erfunden
            stand_der_quelle: 2026-12-26
        ohne_termin:
          - name: Beispielfamilie
            programm: Beispiel*
        """;

    private const string Ballast = """
        dienste: [A, B]
        aufgaben: [C]
        quelle: https://learn.microsoft.com/erfunden
        stand_der_quelle: 2026-12-26
        """;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private const string Rollen = """
        rollen:
          - id: 62e90394-69f5-4237-9190-012177145e10
            name: Globaler Administrator
        quelle: https://learn.microsoft.com/erfunden
        stand_der_quelle: 2026-12-26
        """;

    private const string Codes = """
        codes:
          - art: bluescreen
            code: "0x9F"
            name: ERFUNDENER_FEHLER
            text: Erfundener Text.
            quelle: https://learn.microsoft.com/erfunden
            stand_der_quelle: 2026-12-26
        """;

    private const string Aufgaben = """
        aufgaben:
          - id: beispiel
            titel: Beispiel klären
            regeln: [DEF-001, "PRG-*"]
            aufwand: klein
            schritte: [Erfundener Schritt.]
          - id: anderes
            titel: Anderes klären
            regeln: [DEF-002, PRG-001]
            schritte: [Erfundener Schritt.]
        """;

    [Theory]
    [InlineData("titel: Beispiel klären", "titel:", "Feld fehlt: titel")]
    [InlineData("schritte: [Erfundener Schritt.]", "schritte: []", "Schritte fehlen")]
    [InlineData("regeln: [DEF-002", "regeln: [DEF-001", "DEF-001 gehört zu zwei Aufgaben")]
    [InlineData("id: anderes", "id: beispiel", "beispiel: ID ist doppelt")]
    [InlineData("aufwand: klein", "aufwand: riesig", "Unbekannter Aufwand: riesig")]
    public void Fehlerhafte_Aufgabe_bricht_das_Laden_ab(string alt, string neu, string grund)
    {
        Assert.Equal(2, Lade(Gueltig).Aufgaben.Count);
        var e = Assert.Throws<InvalidDataException>(() => Lade(Gueltig, aufgaben: Aufgaben.Replace(alt, neu)));
        Assert.Contains("aufgaben.yaml", e.Message);
        Assert.Contains(grund, e.Message);
    }

    [Theory]
    [InlineData("name: Globaler Administrator", "name:")]
    [InlineData("id: 62e90394", "id: x62e90394")]
    [InlineData("quelle: https", "quelle: http")]
    public void Rolle_ohne_Pflichtangabe_wird_abgelehnt(string alt, string neu) =>
        Assert.Contains("entra-rollen.yaml", Assert.Throws<InvalidDataException>(() => Lade(Gueltig, Ballast, Rollen.Replace(alt, neu))).Message);

    private Listen Lade(string termine, string ballast = Ballast, string rollen = Rollen, string codes = Codes, string aufgaben = Aufgaben)
    {
        File.WriteAllText(Path.Combine(_ordner, "support-ende.yaml"), termine);
        File.WriteAllText(Path.Combine(_ordner, "ballast.yaml"), ballast);
        File.WriteAllText(Path.Combine(_ordner, "entra-rollen.yaml"), rollen);
        File.WriteAllText(Path.Combine(_ordner, "codes.yaml"), codes);
        File.WriteAllText(Path.Combine(_ordner, "aufgaben.yaml"), aufgaben);
        return Listen.Laden(_ordner);
    }

    [Theory]
    [InlineData("bluescreen", "0x0000009f", "DRIVER_POWER_STATE_FAILURE")]
    [InlineData("bluescreen", "0x9F", "DRIVER_POWER_STATE_FAILURE")]
    [InlineData("bluescreen", "0x000000000000009F", "DRIVER_POWER_STATE_FAILURE")]
    [InlineData("absturz", "0xC0000005", "STATUS_ACCESS_VIOLATION")]
    [InlineData("absturz", "0xc0000374", "STATUS_HEAP_CORRUPTION")]
    [InlineData("absturz", "0x9F", null)]
    [InlineData("bluescreen", "0x12345", null)]
    [InlineData("bluescreen", "", null)]
    [InlineData("absturz", "System.IO.FileNotFoundException", null)]
    [InlineData("dienst", "1069", "ERROR_SERVICE_LOGON_FAILED")]
    [InlineData("dienst", "0x1069", null)]
    [InlineData("dienst", "99999", null)]
    [InlineData("richtlinie", "5", "ERROR_ACCESS_DENIED")]
    [InlineData("einstellung", "0x80070002", "ERROR_FILE_NOT_FOUND")]
    [InlineData("einstellung", "0x80070003", "ERROR_PATH_NOT_FOUND")]
    [InlineData("einstellung", "0x80070005", "ERROR_ACCESS_DENIED")]
    [InlineData("einstellung", "0x80070035", "ERROR_BAD_NETPATH")]
    [InlineData("netzanmeldung", "0xC000005E", "STATUS_NO_LOGON_SERVERS")]
    [InlineData("defender", "0x80508022", "ERR_MP_REBOOT_REQUIRED")]
    [InlineData("neustart", "Einschaltknopf", "PowerButtonTimestamp")]
    public void Code_findet_seine_Bedeutung(string art, string code, string? name) => Assert.Equal(name, Mitgeliefert().Code(art, code)?.Name);

    [Theory]
    [InlineData("    quelle: https://learn.microsoft.com/erfunden\n", "", "0x9F: Feld fehlt: quelle")]
    [InlineData("art: bluescreen", "art: anders", "0x9F: Unbekannte Art: anders")]
    [InlineData("\"0x9F\"", "9F", "9F: Code braucht die Form 0x9F")]
    [InlineData("art: bluescreen", "art: dienst", "0x9F: Code braucht die Form 1069")]
    [InlineData("art: bluescreen", "art: neustart", "0x9F: Code ist keine Angabe zu einem Neustart")]
    public void Fehlerhafter_Code_bricht_das_Laden_ab(string alt, string neu, string grund)
    {
        var yaml = Codes.ReplaceLineEndings("\n");
        Assert.Contains(alt, yaml);
        var e = Assert.Throws<InvalidDataException>(() => Lade(Gueltig, codes: yaml.Replace(alt, neu)));
        Assert.Contains("codes.yaml", e.Message);
        Assert.Contains(grund, e.Message);
    }

    [Fact]
    public void Neue_Codes_nennen_Titel_und_Schritte()
    {
        var neue = Mitgeliefert().Codes.Where(c => c.Art is not (Codeeintrag.Bluescreen or Codeeintrag.Absturz)).ToArray();
        Assert.Equal(["defender", "dienst", "einstellung", "netzanmeldung", "neustart", "richtlinie"], neue.Select(c => c.Art).Distinct().Order());
        Assert.All(neue, c => { Assert.NotEmpty(c.Titel); Assert.NotEmpty(c.Schritte); Assert.All(c.Schritte, s => Assert.EndsWith(".", s)); });
        Assert.Equal("Anmeldung des Dienstkontos fehlgeschlagen", Mitgeliefert().Code("dienst", "1069")!.Titel);
    }

    /// <summary>Auf einem gewöhnlichen Server gibt es weder Image noch Wartungsmodus von Citrix.</summary>
    [Fact]
    public void Codes_haben_eine_Fassung_fuer_Server()
    {
        Assert.All(Mitgeliefert().Codes, c =>
        {
            var s = c.FuerServer();
            Assert.Equal((c.Art, c.Code, c.Quelle, c.Titel.Length > 0, c.Schritte.Count > 0), (s.Art, s.Code, s.Quelle, s.Titel.Length > 0, s.Schritte.Count > 0));
            Assert.DoesNotMatch("Worker|Image|Wartungsmodus|Citrix|Sitzung", $"{s.Titel} {s.Text} {string.Join(' ', s.Schritte)}");
        });
        Assert.Contains("wer den Server zu diesem Zeitpunkt ausgeschaltet hat", Mitgeliefert().Code("neustart", "Einschaltknopf")!.FuerServer().Schritte[0]);
        Assert.Contains("«Bluescreen auf Servern»", Mitgeliefert().Code("neustart", "Bluescreen")!.FuerServer().Schritte[0]);
    }

    [Fact]
    public void Doppelter_Code_wird_abgelehnt()
    {
        var yaml = Codes.ReplaceLineEndings("\n");
        Assert.Contains("0x09F: Code ist doppelt", Assert.Throws<InvalidDataException>(() => Lade(Gueltig, codes: yaml + "\n" + yaml["codes:\n".Length..].Replace("0x9F", "0x09F"))).Message);
    }

    private static Listen Mitgeliefert() => Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen"));

    [Fact]
    public void Rollenliste_stimmt_mit_dem_Sammler_ueberein()
    {
        var rollen = Mitgeliefert().HoheRollen;
        Assert.Equal(14, rollen.Count);
        var skript = File.ReadAllText(Path.Combine(Start.Programm.Ordner, "sammler", "Sammler.ps1"));
        var beginn = skript.IndexOf("$script:HoheRollen =", StringComparison.Ordinal);
        var stelle = skript[skript.IndexOf("$script:GlobalerAdmin =", StringComparison.Ordinal)..skript.IndexOf("function ", beginn, StringComparison.Ordinal)];
        Assert.Equal(rollen.Select(r => r.Id).Order(), System.Text.RegularExpressions.Regex.Matches(stelle, "[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}").Select(m => m.Value).Order());
        Assert.Contains("Rollen Entra ID", Mitgeliefert().Veraltet(new DateOnly(2030, 1, 1), 180));
    }

    /// <summary>Ohne die Listen startet die App nicht. Die Pakete zählen ihre Ordner einzeln auf.</summary>
    [Theory]
    [InlineData("Dockerfile", "COPY {0}/ {0}/")]
    [InlineData(".dockerignore", "!{0}/")]
    [InlineData("installer/mac/bauen.sh", "$bau/programm/{0}\"")]
    public void Jedes_Paket_enthaelt_alle_mitgelieferten_Ordner(string datei, string eintrag)
    {
        var wurzel = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(wurzel.FullName, "Dockerfile"))) wurzel = wurzel.Parent!;
        var text = File.ReadAllText(Path.Combine(wurzel.FullName, datei));
        // Die Projektdatei gibt die Ordner vor, so fehlt auch ein neuer Ordner nicht unbemerkt.
        var projekt = File.ReadAllText(Path.Combine(wurzel.FullName, "src", "AssessmentAssistent", "AssessmentAssistent.csproj"));
        var ordner = System.Text.RegularExpressions.Regex.Matches(projekt, "LinkBase=\"([a-z]+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.Contains("anleitungen", ordner);
        Assert.All(ordner, o => Assert.Contains(string.Format(eintrag, o), text));
    }

    [Fact]
    public void Termin_nur_mit_Monat_endet_am_letzten_Tag()
    {
        var t = Assert.Single(Lade(Gueltig).Termine);
        Assert.Equal((2027, 3, null, new DateOnly(2027, 3, 31)), (t.Jahr, t.Monat, t.Tag, t.Letzter));
        Assert.Equal("Erfundener Hinweis", t.Hinweis);
        Assert.Equal(new DateOnly(2027, 1, 12), Assert.Single(Lade(Gueltig.Replace("2027-03", "2027-01-12")).Termine).Letzter);
    }

    [Theory]
    [InlineData("    quelle: https://learn.microsoft.com/erfunden\n", "", "Feld fehlt: quelle")]
    [InlineData("https://learn", "http://learn", "Quelle ist keine https-Adresse")]
    [InlineData("    stand_der_quelle: 2026-12-26", "", "Feld fehlt: stand_der_quelle")]
    [InlineData("termin: 2027-03", "termin: März", "Termin braucht die Form 2027-03 oder 2027-03-31")]
    [InlineData("    programm: Beispiel*\n    version", "    version", "Genau eines von")]
    [InlineData("programm: Beispiel*\n    version", "programm: Beispiel*\n    windows_build: 1\n    version", "Genau eines von")]
    [InlineData("hinweis:", "hinweiss:", "Unbekanntes Feld: hinweiss")]
    public void Fehlerhafter_Eintrag_bricht_das_Laden_ab(string alt, string neu, string grund)
    {
        var yaml = Gueltig.ReplaceLineEndings("\n");
        Assert.Contains(alt, yaml);
        var e = Assert.Throws<InvalidDataException>(() => Lade(yaml.Replace(alt, neu)));
        Assert.Contains("support-ende.yaml", e.Message);
        Assert.Contains("SUP-001", e.Message);
        Assert.Contains(grund, e.Message);
    }

    [Fact]
    public void Ballast_braucht_Quelle_und_Pruefdatum() =>
        Assert.Contains("ballast.yaml", Assert.Throws<InvalidDataException>(() => Lade(Gueltig, Ballast.Replace("quelle:", "xquelle:"))).Message);

    [Fact]
    public void Doppelte_ID_wird_abgelehnt() =>
        Assert.Contains("doppelt", Assert.Throws<InvalidDataException>(() => Lade(Gueltig.Replace("ohne_termin:", Gueltig[Gueltig.IndexOf("  - id", StringComparison.Ordinal)..Gueltig.IndexOf("ohne_termin", StringComparison.Ordinal)] + "ohne_termin:"))).Message);

    [Fact]
    public void Mitgelieferte_Listen_stammen_von_den_Herstellern()
    {
        var l = Mitgeliefert();
        Assert.All(l.Termine, t => Assert.Contains(new Uri(t.Quelle).Host, new[] { "learn.microsoft.com", "support.citrix.com", "www.citrix.com" }));
        Assert.Equal("learn.microsoft.com", new Uri(l.Ballast.Quelle).Host);
        Assert.Equal(46, l.Codes.Count);
        Assert.All(l.Codes, c => Assert.Equal("learn.microsoft.com", new Uri(c.Quelle).Host));
        Assert.Equal((31, 29), (l.Ballast.Dienste.Distinct().Count(), l.Ballast.Aufgaben.Distinct().Count()));
    }

    [Theory]
    [InlineData("Windows Server 2016", "2027-01-12")]
    [InlineData("Windows Server 2019", "2029-01-09")]
    [InlineData("Windows Server 2022", "2031-10-14")]
    [InlineData("Windows Server 2025", "2034-11-14")]
    [InlineData("Windows 10 22H2", "2025-10-14")]
    [InlineData("Windows 11 23H2", "2026-11-10")]
    [InlineData("Windows 11 24H2", "2027-10-12")]
    [InlineData("Windows 11 25H2", "2028-10-10")]
    [InlineData("Windows 11 26H1", "2029-03-13")]
    [InlineData("Windows 11 26H2", "2029-10-09")]
    [InlineData("Microsoft 365 Apps auf Windows Server 2016", "2025-10-14")]
    [InlineData("Microsoft 365 Apps auf Windows Server 2019", "2025-10-14")]
    [InlineData("Microsoft 365 Apps auf Windows Server 2022", "2026-10-31")]
    [InlineData("Microsoft 365 Apps auf Windows Server 2025", "2029-10-31")]
    [InlineData("Office 2016", "2025-10-14")]
    [InlineData("Office 2019", "2025-10-14")]
    [InlineData("Office LTSC 2021", "2026-10-13")]
    [InlineData("Klassisches Teams", "2025-07-01")]
    [InlineData("Citrix VDA 2203 LTSR", "2027-03-31")]
    [InlineData(".NET 6", "2024-11-12")]
    [InlineData(".NET 8", "2026-11-10")]
    [InlineData(".NET 9", "2026-11-10")]
    public void Mitgelieferter_Termin(string produkt, string termin) =>
        Assert.Equal(DateOnly.Parse(termin, CultureInfo.InvariantCulture), Assert.Single(Mitgeliefert().Termine, t => t.Produkt == produkt).Letzter);

    [Fact]
    public void Alte_Pruefdaten_werden_gemeldet()
    {
        var l = Lade(Gueltig);
        Assert.Empty(l.Veraltet(new(2027, 6, 24), 180));
        Assert.Equal(["SUP-001", "Liste Ballast", "Rollen Entra ID", "Liste Fehlercodes", "Voraussetzungen Teams", "Quellen Betrieb"], l.Veraltet(new(2027, 6, 25), 180));
    }

    [Fact]
    public async Task Seite_Regeln_meldet_auch_alte_Listen()
    {
        await using var app = new AppFactory { Listenordner = _ordner };
        foreach (var liste in new[] { "programme.yaml", "bekannte-namen.yaml" }) File.Copy(Path.Combine(Start.Programm.Ordner, "listen", liste), Path.Combine(_ordner, liste));
        Lade(Gueltig.Replace("2026-12-26", "2020-01-01"));
        var r = await app.Client().GetFromJsonAsync<JsonElement>("/api/regeln");
        Assert.Contains("SUP-001", r.GetProperty("veraltet").EnumerateArray().Select(x => x.GetString()));
    }
}
