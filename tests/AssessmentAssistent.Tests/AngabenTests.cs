using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;

namespace AssessmentAssistent.Tests;

/// <summary>Alle Namen, Zeiten und Versionen sind erfunden.</summary>
public sealed class AngabenTests
{
    private const string Kunde = "Muster Treuhand AG", Netlogon = "NETLOGON", Dienste = "Service Control Manager", Absturz = "Application Error", Kernel = "Microsoft-Windows-Kernel-Power";
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
    private static readonly IReadOnlyDictionary<string, string> Bekannte = BekannteNamen.Lade(Path.Combine(Programm.Ordner, "listen"), Satz.Ereignisquellen);

    private sealed class System(string name, string modus = "Worker")
    {
        private readonly List<object> _gruppen = [], _addins = [], _programme = [];
        private double _tage = 14;
        private string[] _doppelt = [], _abende = [];
        private string _office = "16.0.17928", _windows = "10.0.20348.2700";
        private string? _start;

        /// <param name="um">«HH:mm» am 26.12.2026 oder ein ganzer Zeitpunkt.</param>
        public System Am(string quelle, int id, string[] um, string programm = "", string modul = "", string code = "", string grund = "", string name = "", string datei = "", string version = "", string modulversion = "", int benutzer = 0, int? anzahl = null, string stufe = "Fehler")
        {
            string[] zeiten = [.. um.Select(u => u.Length == 5 ? $"2026-12-26T{u}:00" : u).Order(StringComparer.Ordinal)];
            _gruppen.Add(new { Quelle = quelle, Id = id, Stufe = stufe, Programm = programm, Modul = modul, Code = code, Textklasse = "", Anzahl = anzahl ?? um.Length, AnzahlBenutzer = benutzer, Grund = grund, Name = name, Datei = datei, Einstufung = "",
                ProgrammVersion = version, ModulVersion = modulversion, Erste = zeiten.FirstOrDefault(), Letzte = zeiten.LastOrDefault(), Zeitpunkte = zeiten.Reverse() });
            return this;
        }

        public System Laedt(string addin, string progId, string datei, string version)
        {
            Am("Outlook", 45, [], progId, name: addin, datei: datei, anzahl: 5, stufe: "Information");
            _addins.Add(new { Datei = datei, Version = version, Hersteller = "Beispiel Software" });
            return this;
        }

        public System Installiert(string was, string version, string am) { _programme.Add(new { Name = was, Version = version, Hersteller = "Beispiel Software", Bit32 = false, InstalliertAm = am }); return this; }
        public System AnAbenden(params string[] tage) { _abende = [.. tage.Select(t => $"2026-12-{t}T18:00:00")]; return this; }
        public System Gelesen(double tage) { _tage = tage; return this; }
        public System Doppelt(string stunde) { _doppelt = [$"2026-12-26T{stunde}:00:00"]; return this; }
        public System Gestartet(string um) { _start = $"2026-12-26T{um}:00"; return this; }
        public System Versionen(string office, string windows) { (_office, _windows) = (office, windows); return this; }

        public SystemDaten Daten() => new(name, modus, new Dictionary<string, Bereichsstand> { ["ereignis"] = new("gelesen", "", []), ["version"] = new("gelesen", "", []) }, new Dictionary<string, JsonElement>
        {
            ["ereignis"] = JsonSerializer.SerializeToElement(new
            {
                TageGewaehlt = 14, Bis = "2026-12-26T18:00:00", LetzterStart = _start, DoppelteStunden = _doppelt, Abende = _abende, Protokolle = new[] { new { Name = "System", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-12T08:00:00", TageGelesen = _tage } },
                Quellen = Satz.Regeln.Where(r => r.Ereignis is not null).SelectMany(r => r.Ereignis!.Ereignisse).Append(new("Outlook", 45)).Distinct().Select(e => new { e.Quelle, Protokoll = "System", Ids = new[] { e.Id }, Gelesen = true, Grund = "" }),
                Gruppen = _gruppen, Addins = _addins, Weitere = Array.Empty<object>(),
            }),
            ["version"] = JsonSerializer.SerializeToElement(new { Windows = new { Build = _windows, InstallationType = "Server" }, Office = new { VersionToReport = _office }, Programme = _programme }),
        });
    }

    private static System W(int nr) => new($"CTX-W{nr:000}");

    private static (Ergebnis Befund, Angabenquelle Quelle) Bewerte(string regel, params System[] systeme)
    {
        SystemDaten[] daten = [.. systeme.Select(s => s.Daten())];
        return (Bewerter.Bewerte(Satz, daten, new(1, 1)).Single(e => e.Regel.Id == regel), new(Kunde, daten, Satz, Bekannte));
    }

    private static Angabenbild Bild(string regel, params System[] systeme) => Mit([], regel, systeme);
    private static Angabenbild Mit(string[] frei, string regel, params System[] systeme)
    {
        var (befund, quelle) = Bewerte(regel, systeme);
        return Angaben.Bilde(befund, quelle, frei.ToHashSet());
    }

    private static string Text(Angabenbild b) => string.Join('\n', b.Angaben.Select(a => a.Text));

    private static System[] Outlook() =>
    [
        W(1).Am(Absturz, 1000, ["08:14", "09:11", "10:02", "11:40"], "OUTLOOK.EXE", "dokuplus.dll", "0xC0000005", version: "16.0.17928", modulversion: "4.2.0", benutzer: 3).Laedt("DokuPlus", "DokuPlus.Addin", "dokuplus.dll", "4.2.0").Installiert("DokuPlus für Outlook", "4.2.0", "2026-12-25"),
        W(2).Am(Absturz, 1000, ["08:30", "13:00"], "OUTLOOK.EXE", "dokuplus.dll", "0xC0000005", version: "16.0.17928", modulversion: "4.2.0", benutzer: 2).Laedt("DokuPlus", "DokuPlus.Addin", "dokuplus.dll", "4.2.0").Installiert("DokuPlus für Outlook", "4.2.0", "2026-12-25"),
        W(3).Am(Absturz, 1000, ["2026-12-24T16:02:00"], "OUTLOOK.EXE", "dokuplus.dll", "0xC0000005", version: "16.0.17928", modulversion: "4.2.0", benutzer: 1).Laedt("DokuPlus", "DokuPlus.Addin", "dokuplus.dll", "4.2.0"),
        W(4).Laedt("Microsoft Exchange Add-in", "UmOutlookAddin.FormRegionAddin", "UmOutlookAddin.dll", "15.0"),
    ];

    [Fact]
    public void Mehrere_Abende_stehen_bei_den_Protokollen()
    {
        var text = Text(Bild("EVT-001", [.. Outlook().Select(w => w.AnAbenden("24", "25", "26"))]));
        Assert.Contains("waren an einem Abend bis zu 3 Benutzer betroffen.", text);
        Assert.Contains(", zusammengezählt aus 3 Abenden, 24.12. bis 26.12.2026. Dazwischen können Stunden fehlen.", text);
        Assert.DoesNotContain("Abend", Text(Bild("EVT-001", Outlook())));
    }

    [Fact]
    public void Ein_Absturz_mit_Addin_ergibt_die_Saetze_in_fester_Reihenfolge()
    {
        var b = Bild("EVT-001", Outlook());
        Assert.Equal(
        [
            "Befund: Outlook stürzt ab. Ereignis: Application Error 1000.",
            "7 Ereignisse auf 3 von 4 Workern, vom 24.12.2026 16:02 bis 26.12.2026 13:00. Je Worker und Programm waren bis zu 3 Benutzer betroffen.",
            "7-mal: Programm OUTLOOK.EXE, Version 16.0.17928, Modul Modul A, Version 4.2.0, Code 0xC0000005.",
            "Worker 1: 4 Ereignisse, am 26.12.2026 11:40, 26.12.2026 10:02, 26.12.2026 09:11, 26.12.2026 08:14.",
            "Worker 2: 2 Ereignisse, am 26.12.2026 13:00, 26.12.2026 08:30.",
            "Worker 3: 1 Ereignis, am 24.12.2026 16:02.",
            "Keine solchen Ereignisse auf Worker 4.",
            "Modul A gehört zu Add-in A, Version 4.2.0.",
            "Add-in A, Version 4.2.0, installiert am 25.12.2026 auf Worker 1, Worker 2.",
            "Add-ins in Outlook auf Workern mit Abstürzen: Add-in A.",
            "Add-ins in Outlook auf Workern ohne Abstürze: Microsoft Exchange Add-in.",
            "Office 16.0.17928, Windows 10.0.20348.2700 auf Worker 1, Worker 2, Worker 3, Worker 4.",
            "Protokolle: 14 Tage auf Worker 1, Worker 2, Worker 3, Worker 4.",
        ], b.Angaben.Select(a => a.Text));
        Assert.Equal(Enumerable.Range(1, 13), b.Angaben.Select(a => a.Nr));
        Assert.Contains(new Ersatz("DokuPlus", "Add-in A", Namensart.Addin, true, false), b.Namen);
    }

    /// <summary>Der Zustand der Systeme ist nicht Teil der Zustimmung und geht deshalb nicht mit.</summary>
    [Fact]
    public void Zustand_geht_nicht_an_die_KI()
    {
        SystemDaten[] ohne = [W(1).Am(Absturz, 1000, ["08:00", "09:00"], "beispiel.exe", "beispiel.dll", "0xc0000005").Daten(), W(2).Daten()];
        SystemDaten[] mit = [.. ohne.Select(s => s with
        {
            Bereiche = new Dictionary<string, Bereichsstand>(s.Bereiche) { ["zustand"] = new("gelesen", "", []) },
            Daten = new Dictionary<string, JsonElement>(s.Daten) { ["zustand"] = JsonDocument.Parse("""{ "GelesenAm": "2026-12-26T18:00:00", "Systemlaufwerk": "C:", "Laufwerke": [{ "Buchstabe": "C:", "GroesseMB": 1000, "FreiMB": 30 }], "ArbeitsspeicherMB": 4096 }""").RootElement },
        })];
        string Aus(SystemDaten[] daten, bool hinweis)
        {
            var befund = Bewerter.Bewerte(Satz, daten, new(1, 1)).Single(e => e.Regel.Id == "EVT-001");
            Assert.Equal(hinweis, befund.Zustandsbezug is not null);
            return Text(Angaben.Bilde(befund, new(Kunde, daten, Satz, Bekannte), new HashSet<string>()));
        }
        Assert.Equal(Aus(ohne, false), Aus(mit, true));
    }

    [Fact]
    public void Freigegebene_Namen_stehen_im_Klartext()
    {
        var b = Mit(["DokuPlus", "dokuplus.dll", "CTX-W001"], "EVT-001", Outlook());
        Assert.Contains("dokuplus.dll gehört zu DokuPlus, Version 4.2.0.", b.Angaben.Select(a => a.Text));
        Assert.DoesNotContain("CTX", Text(b));
    }

    [Fact]
    public void Freier_Text_in_Feldern_fuer_Versionen_Codes_und_Gruende_geht_nicht_mit()
    {
        const string frei = "Erika im Treuhandbuero";
        var b = Bild("EVT-001", W(1).Am(Absturz, 1000, [.. Enumerable.Range(10, 12).Select(m => $"08:{m}")], "OUTLOOK.EXE", "ntdll.dll", frei, frei, frei, frei, frei, frei).Versionen(frei, frei));
        Assert.Contains("12-mal: Programm OUTLOOK.EXE, Modul ntdll.dll.", b.Angaben.Select(a => a.Text));
        Assert.DoesNotContain("Erika", Text(b));
        Assert.DoesNotContain(b.Namen, n => n.Name == frei);
    }

    [Fact]
    public void Der_Titel_stammt_aus_den_mitgelieferten_Regeln_nicht_aus_der_Akte()
    {
        var (befund, quelle) = Bewerte("EVT-031", W(1).Am(Netlogon, 5719, ["08:00", "09:00"]));
        var fremd = befund with { Regel = befund.Regel with { Titel = "Erika meldet einen Fehler" } };
        Assert.StartsWith("Befund: Kein Netz zum Domänencontroller. Ereignisse: Microsoft-Windows-GroupPolicy 1129, NETLOGON 5719", Angaben.Bilde(fremd, quelle, new HashSet<string>()).Angaben[0].Text);
    }

    [Fact]
    public void Sechzig_Worker_ergeben_hoechstens_vierzig_Angaben()
    {
        var b = Bild("EVT-022", [.. Enumerable.Range(1, 60).Select(i => W(i).Am(Dienste, 7034, ["08:00", "09:00", "10:00"], $"Beispieldienst {i % 9}").Am(Netlogon, 5719, ["07:55", "08:55"]).Gelesen(i % 14 + 1).Versionen($"16.0.{i}", $"10.0.{i}"))]);
        Assert.InRange(b.Angaben.Count, 20, 40);
        Assert.Contains("49 weitere Worker mit zusammen 147 Ereignissen.", b.Angaben.Select(a => a.Text));
        Assert.All(b.Angaben, a => Assert.InRange(a.Text.Length, 5, 700));
    }

    [Fact]
    public void Ein_anderes_Ereignis_kurz_davor_zaehlt_ab_zweimal()
    {
        static System Dienst(int nr) => W(nr).Am(Dienste, 7034, ["08:00", "10:00", "12:00"], "Citrix Desktop Service");
        static string[] Davor(params System[] s) => [.. Bild("EVT-022", s).Angaben.Select(a => a.Text).Where(t => t.Contains("davor"))];

        Assert.Equal(["Höchstens 10 Minuten davor trat 2-mal auf Worker 1 auf: Kein Netz zum Domänencontroller (NETLOGON 5719). Die 10 Minuten sind ein Erfahrungswert."], Davor(Dienst(1).Am(Netlogon, 5719, ["07:50", "09:55", "11:49"])));
        Assert.Empty(Davor(Dienst(1).Am(Netlogon, 5719, ["07:50", "09:49"])));
        Assert.Empty(Davor(Dienst(1).Am(Netlogon, 5719, ["08:01", "10:01"])));
        Assert.Empty(Davor(Dienst(1), W(2).Am(Netlogon, 5719, ["07:55", "09:55"])));
        Assert.Empty(Davor(Dienst(1).Am(Netlogon, 5719, ["07:55", "09:55"]).Doppelt("10")));
    }

    [Fact]
    public void Muster_und_Gruende_stehen_als_Satz_da()
    {
        var b = Text(Bild("EVT-022", W(1).Am(Dienste, 7034, ["08:03", "2026-12-25T07:00:00"], "Muster Dienst").Am("EventLog", 6005, ["2026-12-25T06:58:00"], stufe: "Information").Gestartet("08:00")));
        Assert.Contains("Dienst A: In 2 von 2 Fällen höchstens 5 Minuten nach dem Start des Systems.", b);
        Assert.Contains("Grund Bluescreen", Text(Bild("EVT-020", W(1).Am(Kernel, 41, ["08:00"], code: "0x0000009F", grund: "Bluescreen"))));
    }

    [Fact]
    public void Namen_haben_je_nach_Ereignis_eine_andere_Bedeutung()
    {
        var richtlinie = Bild("EVT-032", W(1).Am("Group Policy Drive Maps", 4098, ["08:00", "09:00"], "Drive Maps", code: "0x80070005", grund: "Benutzer", name: "Laufwerke Bern"));
        Assert.Contains("Bereich Drive Maps", Text(richtlinie));
        Assert.Equal(new Ersatz("Laufwerke Bern", "Richtlinie A", Namensart.Richtlinie, false, false), richtlinie.Namen.First(n => n.Art == Namensart.Richtlinie));

        var fund = Bild("EVT-040", W(1).Am("Microsoft-Windows-Windows Defender", 1116, ["08:00"], name: "Trojan:Win32/Erika.A"));
        Assert.DoesNotContain("Erika", Text(fund));
    }

    [Fact]
    public void Nur_Befunde_zu_Ereignissen_mit_Vorkommen_lassen_sich_analysieren()
    {
        Assert.True(Angaben.Moeglich(Bewerte("EVT-031", W(1).Am(Netlogon, 5719, ["08:00"])).Befund));
        Assert.False(Angaben.Moeglich(Bewerte("EVT-031", W(1)).Befund));
        Assert.All(Bewerter.Bewerte(Satz, [W(1).Daten()], new()).Where(e => e.Regel.Ereignis is null), e => Assert.False(Angaben.Moeglich(e)));
    }

    [Fact]
    public void Die_Pruefsumme_haengt_an_Text_und_Zuordnung()
    {
        var gleich = Bild("EVT-001", Outlook()).Pruefsumme;
        Assert.Equal(gleich, Bild("EVT-001", Outlook()).Pruefsumme);
        Assert.NotEqual(gleich, Mit(["DokuPlus"], "EVT-001", Outlook()).Pruefsumme);
        Assert.NotEqual(Bild("EVT-031", W(1).Am(Netlogon, 5719, ["08:00"])).Pruefsumme, Bild("EVT-031", W(1).Am(Netlogon, 5719, ["08:00", "08:05"])).Pruefsumme);
        Assert.NotEqual(Bild("EVT-031", W(1).Am(Netlogon, 5719, ["08:00"])).Pruefsumme, Bild("EVT-031", W(2).Am(Netlogon, 5719, ["08:00"])).Pruefsumme);
    }

    [Theory]
    [InlineData("192.168.10.5", false)]
    [InlineData("10.0.0.2", false)]
    [InlineData("0041.79.555.12.34", false)]
    [InlineData("10.0.20348.1", true)]
    [InlineData("4.2.0", true)]
    public void Eine_Adresse_ist_keine_Version(string version, bool bleibt) =>
        Assert.Equal(bleibt, Text(Bild("EVT-001", W(1).Am(Absturz, 1000, ["08:00", "09:00", "10:00", "11:00"], "OUTLOOK.EXE", "ntdll.dll", "0xC0000005", version: version))).Contains(version, StringComparison.Ordinal));

    [Fact]
    public void Kein_Name_aus_der_Demo_Akte_steht_in_den_Angaben()
    {
        using var test = new TestDatenbank();
        DemoDaten.Fuellen(test.Db);
        var geprueft = 0;
        foreach (var akte in new Aktenablage(test.Db).Alle())
        {
            using var v = test.Db.Oeffnen();
            if (Bewertungen.Aktuelle(v, akte.Id) is not { } bewertung) continue;
            var systeme = Importe.Daten(v, akte.Id);
            var quelle = new Angabenquelle(akte.Name, systeme, DemoDaten.Regeln(), Bekannte);
            foreach (var befund in bewertung.Ergebnisse.Where(Angaben.Moeglich))
            {
                var bild = Angaben.Bilde(befund, quelle, befund.Vorkommen!.SelectMany(x => new[] { x.Programm, x.Modul, x.Name, x.System }).ToHashSet());
                var text = Text(bild);
                var flach = new string([.. text.ToLowerInvariant().Where(char.IsLetterOrDigit)]);
                foreach (var s in systeme.Where(s => s.Modus != "EntraId")) Assert.DoesNotContain(new string([.. s.System.ToLowerInvariant().Where(char.IsLetterOrDigit)]), flach);
                foreach (var w in new[] { "muster", "example", "erika", "adm@", "\\" }) Assert.DoesNotContain(w, text, StringComparison.OrdinalIgnoreCase);
                Assert.InRange(bild.Angaben.Count, 3, 40);
                geprueft++;
            }
        }
        Assert.True(geprueft >= 5, $"nur {geprueft} Befunde");
    }
}
