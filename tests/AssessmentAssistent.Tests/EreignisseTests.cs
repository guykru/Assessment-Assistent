using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

public sealed class EreignisseTests
{
    private const string Fehler = "Fehler", Absturz = "Application Error", Net = ".NET Runtime";

    /// <summary>Ein erfundener Worker mit dem, was der Sammler über seine Ereignisse schreibt.</summary>
    private sealed class Worker(string name)
    {
        private readonly List<object> _gruppen = [], _weitere = [];
        private readonly List<(string Quelle, string Protokoll, int[] Ids, bool Gelesen, string Grund)> _quellen =
        [
            (Absturz, "Application", [1000], true, ""), (Net, "Application", [1026], true, ""), ("Windows Error Reporting", "Application", [1001], true, ""),
            ("Microsoft-Windows-Kernel-Power", "System", [41], true, ""), ("EventLog", "System", [6008], true, ""), ("NETLOGON", "System", [5719], true, ""),
            ("Microsoft-FSLogix-Apps", "FSLogix", [26], true, ""), ("Ntfs", "System", [55], true, ""), ("Microsoft-Windows-Ntfs", "System", [55], true, ""),
        ];
        private readonly Dictionary<string, double?> _tage = new() { ["Application"] = 14, ["System"] = 14, ["FSLogix"] = 14 };
        private object? _version, _defender;
        private int _gewaehlt = 14;
        private string _aeltester = "2026-12-03T08:00:00";
        private bool _seitStart;

        public Worker Gruppe(string quelle, int id, int anzahl, string programm = "", string modul = "", string code = "", string textklasse = "", string stufe = Fehler)
        {
            _gruppen.Add(new { Quelle = quelle, Id = id, Stufe = stufe, Programm = programm, Modul = modul, Code = code, Textklasse = textklasse, Anzahl = anzahl });
            return this;
        }

        public Worker Weiteres(string quelle, int id, int anzahl, string stufe = Fehler, string protokoll = "Application")
        {
            _weitere.Add(new { Quelle = quelle, Id = id, Protokoll = protokoll, Stufe = stufe, Anzahl = anzahl });
            return this;
        }

        public Worker Protokoll(string name, bool lesbar, string grund) { _stand[name] = (lesbar, grund); return this; }
        private readonly Dictionary<string, (bool Lesbar, string Grund)> _stand = [];

        public Worker Quelle(string quelle, int id) { _quellen.Add((quelle, "Application", [id], true, "")); return this; }

        public Worker OhneQuelle(string quelle, string grund)
        {
            var i = _quellen.FindIndex(q => q.Quelle == quelle);
            _quellen[i] = _quellen[i] with { Gelesen = false, Grund = grund };
            return this;
        }

        public Worker Abgeschnitten(string quelle)
        {
            var i = _quellen.FindIndex(q => q.Quelle == quelle);
            _quellen[i] = _quellen[i] with { Grund = "Abgeschnitten nach 5000 Einträgen" };
            return this;
        }

        public Worker Defender(string modus) { _defender = new { Zustand = new { AMRunningMode = modus } }; return this; }

        public Worker Zeitraum(string protokoll, double? tage) { _tage[protokoll] = tage; return this; }

        public Worker Beginnt(string protokoll, string zeit) { _beginn[protokoll] = zeit; return this; }
        private readonly Dictionary<string, string> _beginn = [];

        public Worker Gelesen(int gewaehlt, double tage)
        {
            _gewaehlt = gewaehlt;
            foreach (var p in _tage.Keys) _tage[p] = tage;
            return this;
        }

        /// <summary>Das Protokoll reicht nur bis zum letzten Start. Ein Abbild mit alten Einträgen erkennt der Sammler, ein leeres die App am ältesten Eintrag.</summary>
        public Worker NurSeitStart(double tage, bool alteEintraege = true)
        {
            (_seitStart, _aeltester) = (alteEintraege, alteEintraege ? _aeltester : "2026-12-24T03:09:00");
            return Gelesen(14, tage);
        }

        public Worker Geraet(bool? inEntra, bool? inDomaene) { _version = new { Geraet = new { InEntra = inEntra, InDomaene = inDomaene } }; return this; }
        public Worker Windows(string build, string art = "Server") { _version = new { Windows = new { Build = build, InstallationType = art } }; return this; }

        public SystemDaten Daten(bool umgekehrt = false)
        {
            if (umgekehrt) { _gruppen.Reverse(); _weitere.Reverse(); }
            var bereiche = new Dictionary<string, Bereichsstand> { ["ereignis"] = new(Bereichsstand.Gelesen, "", []) };
            var daten = new Dictionary<string, JsonElement>
            {
                ["ereignis"] = JsonSerializer.SerializeToElement(new
                {
                    TageGewaehlt = _gewaehlt, LetzterStart = "2026-12-24T03:10:00",
                    Protokolle = _tage.Select(p => new { Name = p.Key, Lesbar = _stand.GetValueOrDefault(p.Key, (true, "")).Item1, Grund = _stand.GetValueOrDefault(p.Key, (true, "")).Item2, AeltesterEintrag = p.Value is null ? null : _beginn.GetValueOrDefault(p.Key, _aeltester), TageGelesen = p.Value, SeitStart = _seitStart }),
                    Quellen = _quellen.Select(q => new { q.Quelle, q.Protokoll, q.Ids, q.Gelesen, q.Grund }),
                    Gruppen = _gruppen, Weitere = _weitere,
                }),
            };
            if (_version is not null) { bereiche["version"] = new(Bereichsstand.Gelesen, "", []); daten["version"] = JsonSerializer.SerializeToElement(_version); }
            if (_defender is not null) { bereiche["defender"] = new(Bereichsstand.Gelesen, "", []); daten["defender"] = JsonSerializer.SerializeToElement(_defender); }
            return new(name, "Worker", bereiche, daten);
        }
    }

    private static Worker W(int nr) => new($"CTX-W{nr:000}");

    private static Regel Regel(Ereignisbedingung ereignis, string id = "EVT-001") => new(id, "Titel", "ereignis", ["citrix-worker"], null, [], null, Schwere.Hoch,
        "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), true, ereignis);

    private static Ereignisbedingung Bei(string quelle, int id, bool abEinem = false) => new([new(quelle, id)], abEinem, Zaehlweise.Summe, null);
    private static readonly Ereignisbedingung Neustart =
        new([new("Microsoft-Windows-Kernel-Power", 41), new("EventLog", 6008)], false, Zaehlweise.Hoechste, null);

    private static readonly Ausnahme[] Ausnahmen =
    [
        new("AUS-001", new("Microsoft-FSLogix-Apps", 26), null, "Gruppen-SIDs des Computers", Geraeteart.NurEntra, "https://example.com/a", new(2026, 12, 26)),
        new("AUS-002", new("NETLOGON", 5719), "0xC00000E5", null, Geraeteart.Server2025, "https://example.com/b", new(2026, 12, 26)),
    ];

    private static Regelsatz Satz(params Regel[] regeln) => new("1.0", regeln, []) { Ausnahmen = Ausnahmen };

    private static Ergebnis Eines(Ereignisbedingung b, params Worker[] worker) => Eines(b, new Schwellen(), worker);
    private static Ergebnis Eines(Ereignisbedingung b, Schwellen schwellen, params Worker[] worker) =>
        Assert.Single(Bewerter.Bewerte(Satz(Regel(b)), [.. worker.Select(w => w.Daten())], schwellen));

    private static Worker Outlook(int nr, int anzahl, string modul = "beispiel-addin.dll", string code = "0xC0000005") =>
        W(nr).Gruppe(Absturz, 1000, anzahl, "OUTLOOK.EXE", modul, code);

    // Ereignisse ausserhalb der festen Liste: Die Regel nennt das Protokoll
    private static readonly Ereignisbedingung Entfernt = Bei("disk", 157) with { Protokoll = "System" };
    private const string Abgeschnitten = "Weitere Warnungen und Fehler: Abgeschnitten nach 20000 Einträgen";

    [Fact]
    public void Weitere_Warnungen_zaehlen_mit_Protokoll()
    {
        var e = Eines(Entfernt, W(1).Weiteres("disk", 157, 12, "Warnung", "System"), W(2));
        Assert.Equal((Status.Abweichend, "12-mal auf 1 Worker"), (e.Status, e.Gelesen));
        Assert.Equal([Status.Abweichend, Status.Erfuellt], e.Einzeln.Select(x => x.Status));
        Assert.Equal((Status.Erfuellt, "kein Ereignis"), (Eines(Entfernt, W(1)).Status, Eines(Entfernt, W(1)).Gelesen));
        // Ohne Protokoll in der Regel bleibt es wie bisher, ein anderes Protokoll zählt nicht
        Assert.Equal(Status.NichtPruefbar, Eines(Bei("disk", 157), W(1).Weiteres("disk", 157, 12, "Warnung", "System")).Status);
        Assert.Equal(Status.Erfuellt, Eines(Entfernt, W(1).Weiteres("disk", 157, 12, "Warnung")).Status);
        SystemDaten[] daten = [W(1).Weiteres("disk", 157, 12, "Warnung", "System").Daten()];
        Assert.Empty(Ereignisse.OhneGeprueft(Satz(Regel(Entfernt)), daten));
        Assert.Equal(["System"], Ereignisse.Lesestand(Entfernt, daten).Protokolle);
    }

    [Theory]
    [InlineData(true, Abgeschnitten)]
    [InlineData(false, "Zugriff verweigert")]
    public void Weitere_Warnungen_mit_Luecke_sind_nie_erfuellt(bool lesbar, string grund)
    {
        var e = Eines(Entfernt, W(1).Protokoll("System", lesbar, grund));
        Assert.Equal((Status.NichtPruefbar, grund), (e.Status, e.Einzeln[0].Grund));
        Assert.Equal(Status.Abweichend, Eines(Entfernt, W(1).Protokoll("System", lesbar, grund).Weiteres("disk", 157, 12, "Warnung", "System")).Status);
        // Was der Sammler einzeln liest, betrifft die Kürzung nicht
        Assert.Equal(Status.Erfuellt, Eines(Bei("NETLOGON", 5719) with { Protokoll = "System" }, W(1).Protokoll("System", lesbar, grund)).Status);
    }

    [Fact]
    public void Altes_ZIP_ohne_Protokolle_ist_nicht_pruefbar()
    {
        var alt = W(1).Daten();
        alt = alt with { Daten = new Dictionary<string, JsonElement> { ["ereignis"] = JsonDocument.Parse("""{ "TageGewaehlt": 14, "Quellen": [], "Gruppen": [] }""").RootElement } };
        var e = Assert.Single(Bewerter.Bewerte(Satz(Regel(Entfernt)), [alt], new()));
        Assert.Equal((Status.NichtPruefbar, "disk 157 wurde nicht gelesen"), (e.Status, e.Einzeln[0].Grund));
    }

    [Fact]
    public void Drei_Worker_genuegen()
    {
        var e = Eines(Bei(Absturz, 1000), Outlook(1, 1), Outlook(2, 1), Outlook(3, 1), W(4));
        Assert.Equal((Status.Abweichend, 3, 4), (e.Status, e.Betroffen, e.Geprueft));
        Assert.Equal("OUTLOOK.EXE, auffällig in Verbindung mit beispiel-addin.dll: 3-mal auf 3 Workern", e.Gelesen);
        Assert.Equal([new("OUTLOOK.EXE", "beispiel-addin.dll", "0xC0000005", 3, 3)], e.Auffaellig!);
        Assert.Equal([("CTX-W001", Status.Abweichend, "1-mal"), ("CTX-W002", Status.Abweichend, "1-mal"), ("CTX-W003", Status.Abweichend, "1-mal"), ("CTX-W004", Status.Erfuellt, "kein Ereignis")],
            e.Einzeln.Select(x => (x.System, x.Status, x.Gelesen)));
    }

    [Fact]
    public void Zehn_auf_einem_Worker_genuegen()
    {
        var e = Eines(Bei(Absturz, 1000), Outlook(1, 10), W(2));
        Assert.Equal((Status.Abweichend, 1, "OUTLOOK.EXE, auffällig in Verbindung mit beispiel-addin.dll: 10-mal auf 1 Worker"), (e.Status, e.Betroffen, e.Gelesen));
    }

    [Fact]
    public void Darunter_kein_Befund()
    {
        var e = Eines(Bei(Absturz, 1000), Outlook(1, 5), Outlook(2, 4));
        Assert.Equal((Status.Erfuellt, 0, "9-mal auf 2 Workern, unter der Schwelle"), (e.Status, e.Betroffen, e.Gelesen));
        Assert.Empty(e.Auffaellig!);
    }

    [Fact]
    public void Ohne_Ereignis_erfuellt()
    {
        var e = Eines(Bei(Absturz, 1000), W(1), W(2));
        Assert.Equal((Status.Erfuellt, "kein Ereignis", "", 2), (e.Status, e.Gelesen, e.Grund, e.Geprueft));
    }

    [Fact]
    public void Andere_Module_zaehlen_nicht_zusammen()
    {
        var e = Eines(Bei(Absturz, 1000), Outlook(1, 5, "a.dll"), Outlook(2, 5, "b.dll"));
        Assert.Equal((Status.Erfuellt, "höchstens 5-mal auf 1 Worker, unter der Schwelle"), (e.Status, e.Gelesen));
    }

    [Fact]
    public void Verschiedene_Codes_zaehlen_zusammen_und_der_haeufigste_steht_da()
    {
        var e = Eines(Bei(Absturz, 1000), Outlook(1, 5, code: "0xC0000409"), Outlook(2, 3, code: "0xC0000005"), Outlook(3, 2, code: "0xC0000005"));
        Assert.Equal([new("OUTLOOK.EXE", "beispiel-addin.dll", "0xC0000005", 10, 3)], e.Auffaellig!);
    }

    [Fact]
    public void Geaenderte_Schwelle_gilt()
    {
        Assert.Equal(Status.Erfuellt, Eines(Bei(Absturz, 1000), Outlook(1, 5)).Status);
        Assert.Equal(Status.Abweichend, Eines(Bei(Absturz, 1000), new Schwellen(MindestensAnzahl: 5), Outlook(1, 5)).Status);
    }

    [Fact]
    public void Ab_einem_genuegt_ein_einziges() => Assert.Equal(Status.Abweichend, Eines(Bei("Ntfs", 55, abEinem: true), W(1).Gruppe("Ntfs", 55, 1), W(2)).Status);

    [Fact]
    public void Haeufigstes_zuerst_und_weitere_werden_genannt()
    {
        var e = Eines(Bei(Absturz, 1000), Outlook(1, 12, "b.dll").Gruppe(Absturz, 1000, 20, "x.exe").Gruppe(Absturz, 1000, 12, "OUTLOOK.EXE", "a.dll"));
        Assert.Equal(["x.exe", "OUTLOOK.EXE a.dll", "OUTLOOK.EXE b.dll"], e.Auffaellig!.Select(a => $"{a.Programm} {a.Modul}".Trim()));
        Assert.Equal("x.exe: 20-mal auf 1 Worker und 2 weitere", e.Gelesen);
    }

    [Fact]
    public void Kurzer_Zeitraum_steht_dabei()
    {
        var e = Eines(Bei(Absturz, 1000), W(1), W(2).Zeitraum("Application", 9.4), W(3).Zeitraum("System", 2));
        Assert.Equal((Status.Erfuellt, "CTX-W002: gelesen 9 von 14 Tagen"), (e.Status, e.Grund));
    }

    [Theory]
    [InlineData(0.5, "weniger als 1")]
    [InlineData(1.0, "1")]
    public void Weniger_als_ein_Tag_ist_nicht_null(double tage, string text) =>
        Assert.Equal($"CTX-W001: gelesen {text} von 14 Tagen", Eines(Bei(Absturz, 1000), W(1).Zeitraum("Application", tage)).Grund);

    private static readonly Schwellen AbSieben = new(MindestensTage: 7);

    [Theory]
    [InlineData(30, 6.9, Status.NichtPruefbar, "1 System nicht prüfbar: zu wenig gelesen: 6 von 30 Tagen")]
    [InlineData(30, 0.5, Status.NichtPruefbar, "1 System nicht prüfbar: zu wenig gelesen: weniger als 1 von 30 Tagen")]
    [InlineData(30, 7.0, Status.Erfuellt, "CTX-W001: gelesen 7 von 30 Tagen")]
    [InlineData(3, 3.0, Status.Erfuellt, "")]
    [InlineData(3, 2.9, Status.NichtPruefbar, "1 System nicht prüfbar: zu wenig gelesen: 2 von 3 Tagen")]
    public void Kein_Ereignis_zaehlt_erst_ab_sieben_Tagen(int gewaehlt, double tage, Status status, string grund)
    {
        var e = Eines(Bei(Absturz, 1000), AbSieben, W(1).Gelesen(gewaehlt, tage));
        Assert.Equal((status, grund), (e.Status, e.Grund));
    }

    [Fact]
    public void Was_gefunden_wurde_zaehlt_auch_bei_kurzem_Zeitraum()
    {
        Assert.Equal(Status.Abweichend, Eines(Bei("Ntfs", 55, abEinem: true), AbSieben, W(1).Gelesen(30, 0.5).Gruppe("Ntfs", 55, 1)).Status);
        Assert.Equal(Status.Abweichend, Eines(Bei(Absturz, 1000), AbSieben, Outlook(1, 1).Gelesen(30, 0.5), Outlook(2, 1), Outlook(3, 1)).Status);
        Assert.Equal(Status.NichtPruefbar, Eines(Bei(Absturz, 1000), AbSieben, Outlook(1, 2).Gelesen(30, 0.5)).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Worker_mit_Protokollen_seit_dem_Neustart_zaehlen_zusammen(bool alteEintraege)
    {
        Worker[] Viele(int anzahl) => [.. Enumerable.Range(1, anzahl).Select(i => W(i).NurSeitStart(1, alteEintraege))];
        var genug = Eines(Bei(Absturz, 1000), AbSieben, Viele(7));
        Assert.Equal((Status.Erfuellt, 7, "Protokolle von 7 Workern nur seit dem letzten Neustart, zusammen 7 Tage gelesen"), (genug.Status, genug.Geprueft, genug.Grund));
        var zuWenig = Eines(Bei(Absturz, 1000), AbSieben, Viele(6));
        Assert.Equal((Status.NichtPruefbar, "6 Systeme nicht prüfbar: zu wenig gelesen: Protokolle nur seit dem letzten Neustart, zusammen 6 statt 7 Tage"), (zuWenig.Status, zuWenig.Grund));
    }

    [Fact]
    public void Nur_Worker_mit_Protokollen_seit_dem_Neustart_zaehlen_zusammen()
    {
        // Ein gewöhnlicher Worker braucht seine 7 Tage selbst und hilft den anderen nicht
        var e = Eines(Bei(Absturz, 1000), AbSieben, W(1).Gelesen(14, 6), W(2).NurSeitStart(1), W(3));
        Assert.Equal([Status.NichtPruefbar, Status.NichtPruefbar, Status.Erfuellt], e.Einzeln.Select(x => x.Status));
        // Was sich nicht lesen liess, zählt nicht mit
        Worker[] sieben = [.. Enumerable.Range(1, 7).Select(i => W(i).NurSeitStart(1))];
        sieben[6].OhneQuelle(Absturz, "Kein Zugriff");
        Assert.Equal(0, Eines(Bei(Absturz, 1000), AbSieben, sieben).Geprueft);
    }

    [Fact]
    public void Es_zaehlt_nur_das_Protokoll_der_Regel() =>
        Assert.Equal(Status.Erfuellt, Eines(Bei(Absturz, 1000), AbSieben, W(1).Zeitraum("System", 1)).Status);

    [Fact]
    public void Bericht_nennt_die_Mindestdauer_nur_wenn_sie_galt()
    {
        Assert.Equal("Schwelle für Ereignisse: Ab 3 Workern oder 10-mal, «kein Ereignis» erst ab 7 gelesenen Tagen, Erfahrungswert fleXunite", AssessmentAssistent.Berichte.Berichtstexte.Schwelle(AbSieben));
        Assert.Equal("Schwelle für Ereignisse: Ab 3 Workern oder 10-mal, Erfahrungswert fleXunite", AssessmentAssistent.Berichte.Berichtstexte.Schwelle(new()));
    }

    [Fact]
    public void Bericht_nennt_weniger_als_einen_Tag()
    {
        static string Kurz(double tage) => AssessmentAssistent.Berichte.Berichtstexte.Zeitraum(new(3, 14, 1, tage, [], new()));
        Assert.Equal("14 Tage gewählt, 1 Worker reicht weniger weit zurück, am kürzesten weniger als 1 Tag", Kurz(0.5));
        Assert.Equal("14 Tage gewählt, aus 14 Abenden, 30.11. bis 13.12.2026, 2 Worker nicht durchgehend gelesen, am wenigsten 11 Tage",
            AssessmentAssistent.Berichte.Berichtstexte.Zeitraum(new(3, 14, 2, 11.2, [], new(), Verlauf: new(14, new(2026, 11, 30), new(2026, 12, 13)))));
        Assert.Equal("aus 2 Abenden, 31.12.2026 bis 01.01.2027", new Abendspanne(2, new(2026, 12, 31), new(2027, 1, 1)).Text);
        Assert.EndsWith("am kürzesten 1 Tag", Kurz(1.0));
    }

    [Fact]
    public void Protokoll_nicht_lesbar()
    {
        var e = Eines(Bei(Absturz, 1000), W(1), W(2).OhneQuelle(Absturz, "Kein Zugriff"));
        Assert.Equal((Status.NichtPruefbar, "1 System nicht prüfbar: Kein Zugriff", 1), (e.Status, e.Grund, e.Geprueft));
    }

    [Fact]
    public void Bereich_nicht_gelesen()
    {
        var ohne = new SystemDaten("CTX-W002", "Worker", new Dictionary<string, Bereichsstand> { ["ereignis"] = new(Bereichsstand.NichtGelesen, "Kein Zugriff", []) }, new Dictionary<string, JsonElement>());
        var e = Assert.Single(Bewerter.Bewerte(Satz(Regel(Bei(Absturz, 1000))), [W(1).Daten(), ohne], new()));
        Assert.Equal((Status.NichtPruefbar, "1 System nicht prüfbar: Kein Zugriff"), (e.Status, e.Grund));
    }

    [Fact]
    public void Treffer_trotz_Luecke()
    {
        var e = Eines(Bei(Absturz, 1000), Outlook(1, 10), W(2).OhneQuelle(Absturz, "Kein Zugriff"));
        Assert.Equal((Status.Abweichend, "1 System nicht prüfbar: Kein Zugriff", 1, 1), (e.Status, e.Grund, e.Betroffen, e.Geprueft));
    }

    [Fact]
    public void Fehlt_nur_eine_von_zwei_gleichwertigen_Quellen_ist_das_keine_Luecke()
    {
        const string fehlt = "Quelle auf diesem System nicht vorhanden";
        var b = new Ereignisbedingung([new("Ntfs", 55), new("Microsoft-Windows-Ntfs", 55)], true, Zaehlweise.Summe, null);
        Assert.Equal(Status.Erfuellt, Eines(b, W(1).OhneQuelle("Ntfs", fehlt)).Status);
        Assert.Equal(Status.NichtPruefbar, Eines(b, W(1).OhneQuelle("Ntfs", fehlt).OhneQuelle("Microsoft-Windows-Ntfs", fehlt)).Status);
        Assert.Equal(Status.NichtPruefbar, Eines(b, W(1).OhneQuelle("Ntfs", "Kein Zugriff")).Status);
    }

    [Fact]
    public void Neustart_nicht_doppelt()
    {
        var e = Eines(Neustart, W(1).Gruppe("Microsoft-Windows-Kernel-Power", 41, 4, stufe: "Kritisch").Gruppe("EventLog", 6008, 4),
            W(2).Gruppe("Microsoft-Windows-Kernel-Power", 41, 5, stufe: "Kritisch").Gruppe("EventLog", 6008, 5));
        Assert.Equal((Status.Erfuellt, "9-mal auf 2 Workern, unter der Schwelle"), (e.Status, e.Gelesen));
    }

    [Fact]
    public void Net_Absturz_nicht_doppelt()
    {
        var b = new Ereignisbedingung([new(Net, 1026)], true, Zaehlweise.Summe, new(Absturz, 1000));
        var e = Eines(b, W(1).Gruppe(Absturz, 1000, 3, "beispiel.exe").Gruppe(Net, 1026, 3, "Beispiel.exe"), W(2).Gruppe(Net, 1026, 2, "beispiel.exe"));
        Assert.Equal([new("beispiel.exe", "", "", 2, 1)], e.Auffaellig!);
    }

    private static IReadOnlyList<OhneRegel> Offen(Regelsatz satz, params Worker[] worker) => Ereignisse.OhneGeprueft(satz, [.. worker.Select(w => w.Daten())]);

    [Fact]
    public void Fehlerbericht_zaehlt_nicht()
    {
        var w = W(1).Gruppe("Windows Error Reporting", 1001, 30, stufe: "Information");
        Assert.Empty(Offen(Satz(), w));
        Assert.Equal(Status.Erfuellt, Eines(Bei(Absturz, 1000), w).Status);
    }

    [Fact]
    public void Ohne_Regel_haeufigstes_zuerst()
    {
        var w1 = Outlook(1, 3).Weiteres("Application Hang", 1002, 4).Weiteres("B-Dienst", 1, 2).Weiteres("A-Dienst", 1, 2, "Warnung");
        var w2 = W(2).Weiteres("Application Hang", 1002, 3);
        Assert.Equal([new("Application Hang", 1002, Fehler, 7, 2), new("A-Dienst", 1, "Warnung", 2, 1), new("B-Dienst", 1, Fehler, 2, 1)], Offen(Satz(Regel(Bei(Absturz, 1000))), w1, w2));
        // Entfällt eine Regel, erscheint ihr Ereignis von selbst
        Assert.Contains(new(Absturz, 1000, Fehler, 3, 1), Offen(Satz(), w1, w2));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, null, false)]
    [InlineData(null, false, false)]
    public void FSLogix_harmlos_nur_ohne_Domaene(bool? inEntra, bool? inDomaene, bool harmlos)
    {
        var w = W(1).Gruppe("Microsoft-FSLogix-Apps", 26, 5, textklasse: "Gruppen-SIDs des Computers").Geraet(inEntra, inDomaene);
        Assert.Equal(harmlos ? 0 : 1, Offen(Satz(), w).Count);
        Assert.Single(Offen(Satz(), W(1).Gruppe("Microsoft-FSLogix-Apps", 26, 5, textklasse: "nicht eingeordnet").Geraet(inEntra, inDomaene)));
    }

    [Theory]
    [InlineData("10.0.26100.4000", "Server", "0xC00000E5", true)]
    [InlineData("10.0.26100.4000", "Client", "0xC00000E5", false)]
    [InlineData("10.0.20348.2849", "Server", "0xC00000E5", false)]
    [InlineData("10.0.26100.4000", "Server", "0xC000005E", false)]
    public void Netlogon_harmlos_nur_auf_2025(string build, string art, string code, bool harmlos)
    {
        var e = Eines(Bei("NETLOGON", 5719, abEinem: true), W(1).Gruppe("NETLOGON", 5719, 5, code: code).Windows(build, art));
        Assert.Equal(harmlos ? Status.Erfuellt : Status.Abweichend, e.Status);
        Assert.Equal(harmlos ? "5-mal auf 1 Worker, laut Hersteller harmlos" : "5-mal auf 1 Worker", e.Gelesen);
        Assert.Equal(harmlos ? "https://example.com/b" : null, e.Weggelassen?.Single().Quelle);
    }

    [Fact]
    public void Harmloses_bleibt_sichtbar_auch_wenn_zu_wenig_gelesen_ist()
    {
        var e = Eines(Bei("NETLOGON", 5719, abEinem: true), AbSieben, W(1).Gelesen(14, 2).Gruppe("NETLOGON", 5719, 3, code: "0xC00000E5").Windows("10.0.26100.4000"), W(2));
        Assert.Equal((Status.NichtPruefbar, "3-mal auf 1 Worker, laut Hersteller harmlos"), (e.Status, e.Gelesen));
        Assert.Equal(["3-mal, laut Hersteller harmlos", "kein Ereignis"], e.Einzeln.Select(x => x.Gelesen));
        Assert.Null(Eines(Bei("NETLOGON", 5719), W(1)).Weggelassen);
    }

    /// <summary>Windows läuft oft schon Stunden, bis ein Worker mit seinem Abbild fertig ist: Dann beginnen alle Protokolle fast gleichzeitig, aber lange nach dem gemeldeten Start.</summary>
    [Theory]
    [InlineData("2026-12-24T06:00:00", "2026-12-24T06:08:00", true)]
    [InlineData("2026-12-24T06:00:00", "2026-12-24T06:11:00", false)]
    [InlineData("2026-12-20T06:00:00", "2026-12-20T06:01:00", false)] // vor dem Start
    public void Fast_gleichzeitig_beginnende_Protokolle_beginnen_mit_dem_Neustart(string anwendung, string system, bool seitStart)
    {
        var s = W(1).Gelesen(14, 2).Beginnt("Application", anwendung).Beginnt("System", system).Beginnt("FSLogix", "2026-12-24T06:30:00").Daten();
        Assert.Equal(seitStart, Assert.Single(Ereignisse.Zeitraeume([s])).SeitStart);
        Assert.Equal(seitStart, Assert.Single(Ereignisse.Lesestand(Bei(Absturz, 1000), [s]).Systeme).SeitStart);
        Assert.Equal(seitStart, Assert.Single(Ereignisse.Lesestand(Bei("Microsoft-FSLogix-Apps", 26), [s]).Systeme).SeitStart);
    }

    [Fact]
    public void Reihenfolge_ist_egal()
    {
        Worker[] Neu() => [Outlook(1, 5, "a.dll", "1").Gruppe(Absturz, 1000, 5, "OUTLOOK.EXE", "a.dll", "2").Weiteres("X", 1, 2).Weiteres("Y", 1, 2),
            Outlook(2, 10, "b.dll").Zeitraum("Application", 3), W(3).OhneQuelle(Absturz, "Kein Zugriff"), W(4).OhneQuelle(Absturz, "Anderer Grund")];
        SystemDaten[] vor = [.. Neu().Select(w => w.Daten())], zurueck = [.. Neu().Select(w => w.Daten(umgekehrt: true)).Reverse()];
        var satz = Satz(Regel(Bei(Absturz, 1000)));
        Assert.Equal(JsonSerializer.Serialize(Bewerter.Bewerte(satz, vor, new())), JsonSerializer.Serialize(Bewerter.Bewerte(satz, zurueck, new())));
        Assert.Equal(Ereignisse.OhneGeprueft(satz, vor), Ereignisse.OhneGeprueft(satz, zurueck));
        Assert.Equal(Ereignisse.Zeitraeume(vor), Ereignisse.Zeitraeume(zurueck));
    }

    [Fact]
    public void Zeitraum_nennt_das_kuerzeste_Protokoll()
    {
        var z = Assert.Single(Ereignisse.Zeitraeume([W(1).Zeitraum("System", 9.4).Zeitraum("FSLogix", null).Daten()]));
        Assert.Equal(new("CTX-W001", new(2026, 12, 3, 8, 0, 0), new(2026, 12, 24, 3, 10, 0), 9.4, 14), z);
    }

    /// <summary>PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert.</summary>
    [Fact]
    public void Liste_mit_einem_Eintrag_ohne_Klammern()
    {
        var daten = JsonDocument.Parse("""
            { "TageGewaehlt": 14, "LetzterStart": null, "Protokolle": { "Name": "Application", "Lesbar": true, "AeltesterEintrag": null, "TageGelesen": 1.2, "SeitStart": true, "VorStart": 3 },
              "Quellen": { "Quelle": "Application Error", "Protokoll": "Application", "Ids": 1000, "Gelesen": true, "Grund": "" },
              "Gruppen": { "Quelle": "Application Error", "Id": 1000, "Stufe": "Fehler", "Programm": "x.exe", "Modul": "", "Code": "", "Textklasse": "", "Anzahl": 12 }, "Weitere": null }
            """).RootElement;
        var s = new SystemDaten("CTX-W001", "Worker", new Dictionary<string, Bereichsstand> { ["ereignis"] = new(Bereichsstand.Gelesen, "", []) }, new Dictionary<string, JsonElement> { ["ereignis"] = daten });
        var e = Assert.Single(Bewerter.Bewerte(Satz(Regel(Bei(Absturz, 1000))), [s], new()));
        Assert.Equal((Status.Abweichend, "x.exe: 12-mal auf 1 Worker"), (e.Status, e.Gelesen));
        Assert.Equal([new(Absturz, 1000, Fehler, 12, 1)], Ereignisse.OhneGeprueft(Satz(), [s]));
        Assert.Equal([new("CTX-W001", null, null, 1.2, 14, SeitStart: true) { VorStart = 3 }], Ereignisse.Zeitraeume([s]));
    }

    [Fact]
    public void Lesestand_nennt_nur_die_Protokolle_der_Regel()
    {
        SystemDaten[] worker = [W(1).Zeitraum("Application", 9.4).Zeitraum("System", 2).Daten(), new("CTX-W002", "Worker", new Dictionary<string, Bereichsstand>(), new Dictionary<string, JsonElement>())];
        var stand = Ereignisse.Lesestand(Bei(Absturz, 1000), worker);
        Assert.Equal(["Application"], stand.Protokolle);
        Assert.Equal(("CTX-W001", 9.4), (stand.Systeme.Single(z => z.System == "CTX-W001").System, stand.Systeme.Single(z => z.System == "CTX-W001").TageGelesen));
        Assert.Null(stand.Systeme.SingleOrDefault(z => z.System == "CTX-W002"));
    }

    [Fact]
    public void Abgeschnittene_Quelle_ohne_Muster_ist_keine_Entwarnung()
    {
        var e = Eines(Bei(Absturz, 1000), W(1).Abgeschnitten(Absturz), W(2));
        Assert.Equal((Status.NichtPruefbar, "1 System nicht prüfbar: Abgeschnitten nach 5000 Einträgen"), (e.Status, e.Grund));
        Assert.Equal(Status.Abweichend, Eines(Bei(Absturz, 1000), Outlook(1, 10).Abgeschnitten(Absturz)).Status);
    }

    [Fact]
    public void Leeres_Protokoll_reicht_null_Tage_zurueck()
    {
        var e = Eines(Bei(Absturz, 1000), W(1).Zeitraum("Application", null));
        Assert.Equal((Status.Erfuellt, "CTX-W001: gelesen weniger als 1 von 14 Tagen"), (e.Status, e.Grund));
    }

    /// <summary>Von weiteren Workern liest der Sammler nur Ereignisse, also nicht, ob das Gerät ein Server 2025 ist.</summary>
    [Fact]
    public void Vielleicht_harmlos_ist_kein_Befund()
    {
        var netlogon = Bei("NETLOGON", 5719, abEinem: true);
        var e = Eines(netlogon, W(1), W(2).Gruppe("NETLOGON", 5719, 5, code: "0xC00000E5"));
        Assert.Equal((Status.NichtPruefbar, 0, "1 System nicht prüfbar: Vielleicht harmlos, Angaben zu Windows wurden nicht gelesen"), (e.Status, e.Betroffen, e.Grund));
        Assert.Equal(Status.Abweichend, Eines(netlogon, W(2).Gruppe("NETLOGON", 5719, 5, code: "0xC000005E")).Status);
        Assert.Single(Offen(Satz(), W(2).Gruppe("NETLOGON", 5719, 5, code: "0xC00000E5")));
    }

    [Theory]
    [InlineData("Passive Mode", Status.NichtAnwendbar)]
    [InlineData("EDR Block Mode", Status.NichtAnwendbar)]
    [InlineData("Normal", Status.Abweichend)]
    [InlineData("Not running", Status.Abweichend)]
    [InlineData(null, Status.NichtPruefbar)]
    public void Defender_aus_zaehlt_nicht_neben_einem_anderen_Virenschutz(string? modus, Status erwartet)
    {
        const string quelle = "Microsoft-Windows-Windows Defender";
        var regel = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln")).Regeln.Single(r => r.Id == "EVT-043");
        var (mit, ohne) = (W(1).Gruppe(quelle, 5001, 1), W(1));
        foreach (var w in new[] { mit, ohne })
        {
            foreach (var id in new[] { 3002, 5001, 5008, 5010, 5012 }) w.Quelle(quelle, id);
            if (modus is not null) w.Defender(modus);
        }
        Assert.Equal(erwartet, Assert.Single(Bewerter.Bewerte(Satz(regel), [mit.Daten()], new())).Status);
        Assert.Equal(erwartet == Status.NichtAnwendbar ? erwartet : Status.Erfuellt, Assert.Single(Bewerter.Bewerte(Satz(regel), [ohne.Daten()], new())).Status);
    }

    [Fact]
    public void Riesige_Anzahl_laeuft_nicht_ueber()
    {
        var e = Eines(Bei(Absturz, 1000), Outlook(1, int.MaxValue).Gruppe(Absturz, 1000, int.MaxValue, "x.exe"), Outlook(2, int.MaxValue));
        Assert.Equal((Status.Abweichend, int.MaxValue), (e.Status, e.Auffaellig![0].Anzahl));
        Assert.Equal(int.MaxValue, Assert.Single(Offen(Satz(), W(1).Weiteres("X", 1, int.MaxValue), W(2).Weiteres("X", 1, int.MaxValue))).Anzahl);
    }
}
