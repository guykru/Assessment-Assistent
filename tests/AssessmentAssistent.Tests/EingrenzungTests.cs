using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Alle Namen und Zahlen sind erfunden.</summary>
public sealed class EingrenzungTests
{
    private const string Archiv = "beispiel-archiv.dll", Windows = "ntdll.dll", Speicher = "0xC0000005";
    private static readonly Schwellen AbSieben = new(MindestensTage: 7);

    private sealed class Worker(string name)
    {
        private readonly List<object> _gruppen = [], _addins = [], _programme = [];
        private double _tage = 14;
        private bool _seitStart, _ohneVersion, _alt;

        public Worker Absturz(string modul, int anzahl, string erster = "2026-12-15T10:12:00", string code = Speicher, string programm = "OUTLOOK.EXE", string modulVersion = "", params string[] zeitpunkte)
        {
            _gruppen.Add(new { Quelle = "Application Error", Id = 1000, Stufe = "Fehler", Programm = programm, Modul = modul, Code = code, Textklasse = "", Anzahl = anzahl, AnzahlBenutzer = 2,
                Erste = erster, Letzte = "2026-12-26T08:51:00", ProgrammVersion = "16.0.18526", ModulVersion = modulVersion, Name = "", Datei = "", Grund = "", Zeitpunkte = zeitpunkte });
            return this;
        }

        public Worker Laedt(string name, string progId, string datei, string version = "", string hersteller = "")
        {
            _gruppen.Add(new { Quelle = "Outlook", Id = 45, Stufe = "Information", Programm = progId, Modul = "", Code = "", Textklasse = "", Anzahl = 5, Name = name, Datei = datei, Grund = "" });
            if (version.Length > 0) _addins.Add(new { Datei = datei, Version = version, Hersteller = hersteller });
            return this;
        }

        public Worker Abgeschaltet(string name, string progId, int anzahl, string grund)
        {
            _gruppen.Add(new { Quelle = "Outlook", Id = 59, Stufe = "Warnung", Programm = progId, Modul = "", Code = "", Textklasse = "", Anzahl = anzahl, Name = name, Datei = "", Grund = grund });
            return this;
        }

        public Worker Programm(string name, string version, string hersteller, string am) { _programme.Add(new { Name = name, Version = version, Hersteller = hersteller, Bit32 = false, InstalliertAm = am }); return this; }
        public Worker Gelesen(double tage, bool seitStart = false) { (_tage, _seitStart) = (tage, seitStart); return this; }
        public Worker Gewaehlt(int tage) { _gewaehlt = tage; return this; }
        private int _gewaehlt = 14;

        public Worker NetFehler(params string[] zeitpunkte)
        {
            _gruppen.Add(new { Quelle = ".NET Runtime", Id = 1026, Stufe = "Fehler", Programm = "OUTLOOK.EXE", Modul = "", Code = "System.IO.FileNotFoundException", Textklasse = "", Anzahl = zeitpunkte.Length, Zeitpunkte = zeitpunkte });
            return this;
        }

        public Worker OhneVersion() { _ohneVersion = true; return this; }
        public Worker Office(string version) { _office = version; return this; }
        private string _office = "16.0.18526";

        /// <summary>So schrieb der Sammler vor den neuen Feldern.</summary>
        public Worker VonFrueher() { _alt = true; return this; }

        public SystemDaten Daten()
        {
            var daten = new Dictionary<string, JsonElement>();
            object Ereignisse(object gruppen) => new
            {
                TageGewaehlt = _gewaehlt, Bis = "2026-12-26T09:00:00", LetzterStart = "2026-12-24T03:10:00",
                Protokolle = new[] { new { Name = "Application", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-03T08:00:00", TageGelesen = _tage, SeitStart = _seitStart } },
                Quellen = new object[] { new { Quelle = "Application Error", Protokoll = "Application", Ids = new[] { 1000 }, Gelesen = true, Grund = "" }, new { Quelle = "Outlook", Protokoll = "Application", Ids = new[] { 45, 59 }, Gelesen = true, Grund = "" } },
                Gruppen = gruppen, Addins = _addins, Weitere = Array.Empty<object>(),
            };
            var ereignis = JsonSerializer.SerializeToNode(Ereignisse(_gruppen))!.AsObject();
            if (_alt)
            {
                ereignis.Remove("Addins");
                foreach (var g in ereignis["Gruppen"]!.AsArray()) foreach (var f in new[] { "ProgrammVersion", "ModulVersion", "Name", "Datei", "Grund", "Zeitpunkte" }) g!.AsObject().Remove(f);
            }
            daten["ereignis"] = JsonSerializer.SerializeToElement(ereignis);
            if (!_ohneVersion) daten["version"] = JsonSerializer.SerializeToElement(new { Windows = new { Build = "10.0.20348.2700", InstallationType = "Server" }, Office = new { VersionToReport = _office }, Programme = _programme });
            return new(name, "Worker", daten.Keys.ToDictionary(k => k, _ => new Bereichsstand(Bereichsstand.Gelesen, "", [])), daten);
        }
    }

    private static Worker W(int nr) => new($"CTX-W{nr:000}");
    private static Worker MitArchiv(Worker w, string version, string am = "2026-12-14") =>
        w.Laedt("Beispiel Archiv", "Beispiel.Archiv", Archiv, version, "Beispiel Software AG").Programm("Beispiel Archiv für Outlook", version, "Beispiel Software AG", am);

    private static Worker[] Bild4(string am = "2026-12-14") =>
    [
        MitArchiv(W(1), "3.1.0", am).Absturz(Archiv, 6).Absturz(Windows, 2, "2026-12-17T08:00:00").Abgeschaltet("Beispiel Archiv", "Beispiel.Archiv", 2, "Absturz"),
        MitArchiv(W(2), "3.1.0", am).Absturz(Archiv, 5, "2026-12-16T08:00:00").Absturz(Windows, 1, "2026-12-18T08:00:00"),
        MitArchiv(W(3), "3.0.4", "2026-10-01"), MitArchiv(W(4), "3.0.4", "2026-10-01"),
    ];

    private static Eingrenzungsbild? Eingrenzen(params Worker[] worker) => Eingrenzung.Outlook([.. worker.Select(w => w.Daten())]);
    private static IEnumerable<string> Texte(IEnumerable<Hinweis> hinweise) => hinweise.Select(h => $"{h.Art}: {h.Text}");

    [Fact]
    public void Add_in_mit_direkten_Hinweisen_ist_verdaechtig()
    {
        var bild = Eingrenzen(Bild4())!;
        var v = Assert.Single(bild.Verdaechtige);
        Assert.Equal(("OUTLOOK.EXE", "Beispiel Archiv", Archiv, "3.1.0", "Beispiel Software AG"), (bild.Programm, v.Name, v.Datei, v.Version, v.Hersteller));
        Assert.Equal(
        [
            "Direkt: 11 von 14 Abstürzen nennen die Datei dieses Add-ins, Code 0xC0000005 (Speicherzugriffsfehler).",
            "Direkt: Outlook hat das Add-in 2-mal abgeschaltet, Grund: Absturz.",
            "Indirekt: Nur die Worker mit Version 3.1.0 stürzen ab. Die mit 3.0.4 nicht.",
            "Indirekt: Version 3.1.0 kam am 14.12.2026, der erste Absturz am 15.12.2026.",
        ], Texte(v.Hinweise));
        Assert.Equal(["Offen: 3 von 14 Abstürzen nennen ntdll.dll. Das gehört zu Windows und zeigt die Ursache oft nicht."], Texte(bild.Offen));
        Assert.Equal([new("CTX-W001", 8, "3.1.0", "16.0.18526", "20348.2700"), new("CTX-W002", 6, "3.1.0", "16.0.18526", "20348.2700"),
            new("CTX-W003", 0, "3.0.4", "16.0.18526", "20348.2700"), new("CTX-W004", 0, "3.0.4", "16.0.18526", "20348.2700")], bild.Vergleich);
        Assert.Equal(("", "Beispiel Archiv"), (bild.OhneVergleich, bild.VergleichAddin));
        Assert.Equal(["Add-in auf einem Worker abschalten und beobachten, ob Outlook weiter abstürzt.", "Hören die Abstürze auf: auf 3.0.4 zurück oder beim Hersteller eine neuere Version holen.",
            "Sonst Office aktualisieren und das nächste Add-in prüfen.", "Bleibt es offen: Speicherabbild für den Hersteller erstellen."], bild.Schritte);
    }

    [Fact]
    public void Ohne_direkten_Hinweis_bleibt_die_Ursache_offen()
    {
        static Worker Pdf(Worker w) => w.Laedt("Muster PDF", "Muster.Pdf", "muster-pdf.dll", "2.4", "Muster Software");
        static Worker Notiz(Worker w) => w.Laedt("Beispiel Notiz", "Beispiel.Notiz", "notiz.dll", "1.0", "Beispiel");
        var bild = Eingrenzen(Notiz(Pdf(W(1))).Absturz(Windows, 7), Notiz(Pdf(W(2))).Absturz(Windows, 5), Notiz(W(3)), Notiz(W(4)))!;
        Assert.Empty(bild.Verdaechtige);
        Assert.Equal(["Offen: Alle Abstürze nennen ntdll.dll. Das gehört zu Windows und ist laut Microsoft oft nur das Opfer eines anderen Moduls.",
            "Keiner: Outlook hat kein Add-in wegen eines Absturzes abgeschaltet.", "Indirekt: Ein Unterschied: «Muster PDF» lädt nur auf den Workern mit Abstürzen."], Texte(bild.Offen));
        Assert.Equal("Muster PDF", bild.VergleichAddin);
        Assert.Equal([("CTX-W001", 7, "2.4"), ("CTX-W002", 5, "2.4"), ("CTX-W003", 0, "fehlt"), ("CTX-W004", 0, "fehlt")], bild.Vergleich.Select(z => (z.System, z.Abstuerze, z.Addin)));
        Assert.Equal(["«Muster PDF» auf einem Worker abschalten und beobachten.", "Ohne Besserung: Outlook im abgesicherten Modus starten, dort laden keine Add-ins.",
            "Stürzt es auch so ab, liegt es nicht an einem Add-in: Office reparieren oder aktualisieren.", "Bleibt es offen: Speicherabbild erstellen."], bild.Schritte);
    }

    [Fact]
    public void Modul_ohne_protokolliertes_Add_in_ist_kein_Verdacht()
    {
        var bild = Eingrenzen(W(1).Absturz(Archiv, 10), W(2))!;
        Assert.Empty(bild.Verdaechtige);
        Assert.Contains(bild.Offen, h => h.Text.StartsWith("Add-ins nicht protokolliert", StringComparison.Ordinal));
        Assert.Contains("Offen: Alle Abstürze nennen beispiel-archiv.dll. Zu dieser Datei ist kein Add-in protokolliert.", Texte(bild.Offen));
    }

    [Fact]
    public void Add_in_eines_anderen_Workers_wird_erkannt()
    {
        // Stürzt Outlook beim Laden ab, schreibt es dort kein Ereignis 45
        var v = Assert.Single(Eingrenzen(W(1).Absturz("BEISPIEL-ARCHIV.DLL", 10, modulVersion: "3.1.0"), MitArchiv(W(2), "3.0.4"))!.Verdaechtige);
        Assert.Equal(("Beispiel Archiv", "3.1.0"), (v.Name, v.Version));
    }

    [Theory]
    [InlineData("2026-12-08", true)]
    [InlineData("2026-12-07", false)]
    [InlineData("2026-12-16", false)]
    [InlineData("", false)]
    public void Installation_zaehlt_hoechstens_sieben_Tage_vor_dem_ersten_Absturz(string am, bool zaehlt) =>
        Assert.Equal(zaehlt, Assert.Single(Eingrenzen([.. Bild4(am).Select(w => w.Gelesen(20))])!.Verdaechtige).Hinweise.Any(h => h.Text.Contains("kam am", StringComparison.Ordinal)));

    [Fact]
    public void Installation_vor_dem_gelesenen_Zeitraum_sagt_nichts() // Der erste gelesene Absturz muss nicht der erste sein
        => Assert.DoesNotContain(Assert.Single(Eingrenzen([.. Bild4("2026-12-11").Select(w => w.Gelesen(14))])!.Verdaechtige).Hinweise, h => h.Text.Contains("kam am", StringComparison.Ordinal));

    [Fact]
    public void Alle_Worker_mit_Abstuerzen_ergeben_keinen_Vergleich()
    {
        var bild = Eingrenzen([.. Bild4().Select(w => w.Absturz(Archiv, 1))])!;
        Assert.Equal("Kein Worker ohne Abstürze", bild.OhneVergleich);
        Assert.Empty(bild.Vergleich);
        Assert.DoesNotContain(Assert.Single(bild.Verdaechtige).Hinweise, h => h.Text.StartsWith("Nur die Worker", StringComparison.Ordinal));
    }

    [Fact]
    public void Kurz_gelesener_Worker_zaehlt_nicht_zum_Vergleich()
    {
        var w = Bild4();
        w[2].Gelesen(2);
        Assert.Equal(["CTX-W001", "CTX-W002", "CTX-W004"], Eingrenzen(w)!.Vergleich.Select(z => z.System));
        w[3].Gelesen(2);
        Assert.Equal("Worker ohne Abstürze sind zu kurz gelesen", Eingrenzen(w)!.OhneVergleich);
    }

    [Fact]
    public void Worker_mit_Protokollen_seit_dem_Neustart_vergleichen_zusammen()
    {
        var ruhig = Enumerable.Range(3, 7).Select(i => MitArchiv(W(i), "3.0.4").Gelesen(1, seitStart: true)).ToArray();
        Assert.Equal(9, Eingrenzen([.. Bild4()[..2], .. ruhig])!.Vergleich.Count);
        Assert.Equal("Worker ohne Abstürze sind zu kurz gelesen", Eingrenzen([.. Bild4()[..2], .. ruhig[..6]])!.OhneVergleich);
    }

    [Fact]
    public void Zwei_Add_ins_mit_direktem_Hinweis_erscheinen_beide()
    {
        var bild = Eingrenzen(MitArchiv(W(1), "3.1.0").Laedt("Muster PDF", "Muster.Pdf", "muster-pdf.dll").Absturz("muster-pdf.dll", 3).Absturz(Archiv, 9))!;
        Assert.Equal(["Beispiel Archiv", "Muster PDF"], bild.Verdaechtige.Select(v => v.Name));
        Assert.Equal("Add-ins einzeln auf einem Worker abschalten, zuerst «Beispiel Archiv», und beobachten, ob Outlook weiter abstürzt.", bild.Schritte[0]);
    }

    [Fact]
    public void Add_in_mit_NET_wird_nie_ueber_mscoree_verdaechtigt()
    {
        var bild = Eingrenzen(W(1).Laedt("Muster NET", "Muster.Net", "Mscoree.dll", "10.0", "Microsoft").Laedt("Zweites NET", "Zweites.Net", "Mscoree.dll").Absturz("mscoree.dll", 10), W(2))!;
        Assert.Empty(bild.Verdaechtige);
        var v = Assert.Single(Eingrenzen(W(1).Laedt("Muster NET", "Muster.Net", "Mscoree.dll", "10.0", "Microsoft").Absturz("mscoree.dll", 10).Abgeschaltet("Muster NET", "Muster.Net", 1, "Absturz"), W(2))!.Verdaechtige);
        Assert.Equal(("Muster NET", "", ""), (v.Name, v.Datei, v.Version));
    }

    [Fact]
    public void Abschaltung_ohne_klaren_Grund_ist_kein_Verdacht()
    {
        var bild = Eingrenzen(MitArchiv(W(1), "3.1.0").Absturz(Windows, 10).Abgeschaltet("Beispiel Archiv", "Beispiel.Archiv", 2, "nicht eingeordnet").Abgeschaltet("Muster PDF", "Muster.Pdf", 2, "langsam"), W(2))!;
        Assert.Empty(bild.Verdaechtige);
        Assert.Contains("Offen: Outlook hat «Beispiel Archiv» 2-mal abgeschaltet. Ob wegen eines Absturzes, ist nicht erkennbar.", Texte(bild.Offen));
        Assert.DoesNotContain(bild.Offen, h => h.Art == Hinweisart.Keiner || h.Text.Contains("Muster PDF", StringComparison.Ordinal));
    }

    [Fact]
    public void Nicht_lesbare_Abschaltung_ist_keine_Entwarnung()
    {
        var bild = Eingrenzen(MitArchiv(W(1), "3.1.0").Absturz(Windows, 10).Abgeschaltet("", "", 3, ""), W(2))!;
        Assert.Contains("Offen: Outlook hat 3-mal ein Add-in abgeschaltet. Welches und warum, ist nicht erkennbar.", Texte(bild.Offen));
        Assert.DoesNotContain(bild.Offen, h => h.Art == Hinweisart.Keiner);
    }

    [Fact]
    public void Nicht_lesbare_Meldung_heisst_nicht_dass_Add_ins_fehlen()
    {
        var bild = Eingrenzen(W(1).Absturz(Windows, 10).Laedt("", "", ""), W(2))!;
        Assert.Contains("Offen: Outlook hat seine Add-ins gemeldet, der Text war aber nicht lesbar.", Texte(bild.Offen));
    }

    [Fact]
    public void Fehlende_Dateinamen_werden_genannt()
    {
        var bild = Eingrenzen(W(1).Laedt("Beispiel Archiv", "Beispiel.Archiv", "").Absturz(Archiv, 10), W(2))!;
        Assert.Contains("Offen: Alle Abstürze nennen beispiel-archiv.dll. Die Dateinamen der Add-ins fehlen, deshalb bleibt offen, ob sie zu einem gehört. Mit Sammler 1.11 oder neuer neu lesen.", Texte(bild.Offen));
        bild = Eingrenzen(W(1).Laedt("Beispiel Archiv", "Beispiel.Archiv", "").Laedt("Muster PDF", "Muster.Pdf", "muster-pdf.dll").Absturz(Archiv, 10), W(2))!;
        Assert.Contains("Offen: Alle Abstürze nennen beispiel-archiv.dll. Zu dieser Datei ist kein Add-in protokolliert, bei 1 Add-in fehlt aber der Dateiname.", Texte(bild.Offen));
    }

    [Fact]
    public void NET_Fehler_kurz_vor_dem_Absturz_weist_auf_NET_im_Prozess()
    {
        var bild = Eingrenzen(MitArchiv(W(1), "3.1.0").Absturz(Windows, 3, zeitpunkte: ["2026-12-26T08:51:02", "2026-12-20T07:00:00", "2026-12-15T10:12:00"]).NetFehler("2026-12-26T08:51:00", "2026-12-15T10:12:30"), W(2))!;
        Assert.Contains("Offen: Bei 2 von 3 Abstürzen meldete .NET innert 1 Minute einen Fehler (System.IO.FileNotFoundException). In Outlook lief also .NET-Code, etwa ein Add-in. Welches, bleibt offen.", Texte(bild.Offen));
        bild = Eingrenzen(W(1).Absturz("KERNELBASE.dll", 2, code: "0xE0434352"), W(2))!;
        Assert.Contains("Offen: Bei 2 von 2 Abstürzen steht der Code 0xE0434352 für einen Fehler in .NET. In Outlook lief also .NET-Code, etwa ein Add-in. Welches, bleibt offen.", Texte(bild.Offen));
    }

    /// <summary>Der Sammler nennt höchstens die letzten 20 Zeitpunkte je Eintrag.</summary>
    [Fact]
    public void NET_Fehler_neben_vielen_Abstuerzen_nennt_die_letzten()
    {
        string[] zeiten = [.. Enumerable.Range(1, 20).Select(i => $"2026-12-{i:00}T08:00:00")];
        Assert.Contains(Texte(Eingrenzen(W(1).Absturz(Windows, 140, zeitpunkte: zeiten).NetFehler(zeiten[..5]), W(2))!.Offen), t => t.StartsWith("Offen: Bei 5 von den letzten 20 Abstürzen meldete .NET", StringComparison.Ordinal));
        Assert.Contains(Texte(Eingrenzen(W(1).Absturz(Windows, 12, zeitpunkte: zeiten[..12]).NetFehler(zeiten[..5]), W(2))!.Offen), t => t.StartsWith("Offen: Bei 5 von 12 Abstürzen meldete .NET", StringComparison.Ordinal));
    }

    [Fact]
    public void Vergleich_braucht_immer_sieben_Tage()
    {
        var w = Bild4();
        foreach (var x in w) x.Gelesen(3).Gewaehlt(3);
        Assert.Equal("Worker ohne Abstürze sind zu kurz gelesen", Eingrenzen(w)!.OhneVergleich);
    }

    [Fact]
    public void Andere_Version_von_Office_ist_ein_Unterschied()
    {
        var bild = Eingrenzen(W(1).Office("16.0.18600").Absturz(Windows, 10), W(2), W(3))!;
        Assert.Contains("Indirekt: Ein Unterschied: Office 16.0.18600 läuft nur auf den Workern mit Abstürzen.", Texte(bild.Offen));
    }

    [Fact]
    public void Zip_von_einem_aelteren_Sammler_geht_ohne_die_neuen_Angaben()
    {
        var bild = Eingrenzen([.. Bild4().Select(w => w.VonFrueher())])!;
        Assert.Empty(bild.Verdaechtige);
        Assert.Contains("Offen: Outlook hat «Beispiel.Archiv» 2-mal abgeschaltet. Ob wegen eines Absturzes, ist nicht erkennbar.", Texte(bild.Offen));
        Assert.Equal(4, bild.Vergleich.Count);
    }

    [Fact]
    public void Worker_nur_mit_Ereignissen_hat_keine_Versionen()
    {
        var w = Bild4();
        w[1].OhneVersion();
        Assert.Equal(new("CTX-W002", 6, "3.1.0", "", ""), Eingrenzen(w)!.Vergleich[1]);
    }

    [Fact]
    public void Ohne_Absturz_von_Outlook_keine_Eingrenzung() => Assert.Null(Eingrenzen(MitArchiv(W(1), "3.1.0").Absturz(Archiv, 20, programm: "beispiel.exe"), W(2)));

    private static Ergebnis Ergebnis(Ereignisbedingung b, params Worker[] worker) => Assert.Single(Bewerter.Bewerte(new("1.0", [new("EVT-001", "Titel", "ereignis", ["citrix-worker"], null, [], null, Schwere.Hoch,
        "Weil.", "Tun.", "https://example.com/quelle", new(2026, 12, 26), true, b)], []), [.. worker.Select(w => w.Daten())], AbSieben));
    private static readonly Ereignisbedingung Absturzregel = new([new("Application Error", 1000)], false, Zaehlweise.Summe, null);

    [Fact]
    public void Ergebnis_traegt_Eingrenzung_und_Vorkommen()
    {
        var e = Ergebnis(Absturzregel, W(1).Absturz("a.dll", 2, zeitpunkte: ["2026-12-26T08:51:00", "2026-12-15T10:12:00"]).Absturz("a.dll", 1, "2026-12-14T07:00:00", modulVersion: "2.0", zeitpunkte: ["2026-12-20T07:00:00"]), W(2));
        Assert.Equal(Status.Erfuellt, e.Status); // unter der Schwelle, die Eingrenzung steht trotzdem da
        Assert.NotNull(e.Eingrenzung);
        var v = Assert.Single(e.Vorkommen!);
        Assert.Equal(("CTX-W001", "OUTLOOK.EXE", "a.dll", Speicher, 3, 2), (v.System, v.Programm, v.Modul, v.Code, v.Anzahl, v.Benutzer));
        Assert.Equal((new DateTime(2026, 12, 14, 7, 0, 0), new DateTime(2026, 12, 26, 8, 51, 0)), (v.Erstes, v.Letztes));
        Assert.Equal([26, 20, 15], v.Zeitpunkte.Select(z => z.Day));
    }

    [Fact]
    public void Ohne_Ereignis_schreibt_das_Ergebnis_keine_neuen_Felder()
    {
        var text = JsonSerializer.Serialize(Ergebnis(Absturzregel, W(1)));
        Assert.DoesNotContain("Eingrenzung", text);
        Assert.DoesNotContain("Vorkommen", text);
        Assert.NotNull(JsonSerializer.Deserialize<Ergebnis>(JsonSerializer.Serialize(Ergebnis(Absturzregel, Bild4())))!.Eingrenzung);
    }
}
