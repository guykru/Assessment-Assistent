using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Alle Namen und Zeiten sind erfunden.</summary>
public sealed class ZusammenhangTests
{
    private const string Citrix = "Citrix Desktop Service", Netlogon = "NETLOGON", Kernel = "Microsoft-Windows-Kernel-Power", Defender = "Microsoft-Windows-Windows Defender", Dienste = "Service Control Manager", Trojaner = "Trojan:Win32/Beispiel.A";
    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));

    private sealed class Worker(string name)
    {
        private readonly List<object> _gruppen = [];
        private string? _start;
        private string[] _doppelt = [];
        private object? _laeufe;
        private static string[] Zeiten(string[] uhrzeiten) => [.. uhrzeiten.Select(u => u.Contains('T') ? u : $"2026-12-26T{(u.Length == 5 ? u + ":00" : u)}")];

        public Worker Am(string quelle, int id, string[] um, string programm = "", string code = "", string grund = "", string fund = "", string einstufung = "", int? anzahl = null)
        {
            _gruppen.Add(new { Quelle = quelle, Id = id, Stufe = "Fehler", Programm = programm, Modul = "", Code = code, Textklasse = "", Anzahl = anzahl ?? um.Length, Grund = grund, Name = fund, Einstufung = einstufung,
                Erste = Zeiten(um)[0], Letzte = Zeiten(um)[^1], Zeitpunkte = Zeiten(um).Reverse() });
            return this;
        }

        /// <summary>So schrieb der Sammler 1.8.</summary>
        public Worker NurGezaehlt(string quelle, int id, params string[] um) { _gruppen.Add(new { Quelle = quelle, Id = id, Stufe = "Fehler", Programm = "", Modul = "", Code = "", Textklasse = "", Anzahl = um.Length, Zeitpunkte = Zeiten(um) }); return this; }
        public Worker Gestartet(string um) { _start = $"2026-12-26T{um}:00"; return this; }

        public Worker Doppelt(string stunde) { _doppelt = [$"2026-12-26T{stunde}:00:00"]; return this; }

        /// <summary>Aktualisierungen der Richtlinien, neuste zuerst.</summary>
        public Worker Aktualisiert(params string[] um) { _laeufe = new { Gelesen = true, Grund = "", AeltesterEintrag = um[0].Contains('T') ? um[0] : "2026-12-26T00:00:00", Zeitpunkte = Zeiten(um).Reverse() }; return this; }

        public SystemDaten Daten()
        {
            var ids = Satz.Regeln.Where(r => r.Ereignis is not null).SelectMany(r => r.Ereignis!.Ereignisse).Distinct();
            var ereignis = JsonSerializer.SerializeToElement(new
            {
                TageGewaehlt = 14, LetzterStart = _start, DoppelteStunden = _doppelt, Richtlinienlaeufe = _laeufe, Protokolle = new[] { new { Name = "System", Lesbar = true, Grund = "", AeltesterEintrag = "2026-12-01T08:00:00", TageGelesen = 14 } },
                Quellen = ids.Select(e => new { e.Quelle, Protokoll = "System", Ids = new[] { e.Id }, Gelesen = true, Grund = "" }), Gruppen = _gruppen, Weitere = Array.Empty<object>(),
            });
            return new(name, "Worker", new Dictionary<string, Bereichsstand> { ["ereignis"] = new("gelesen", "", []) }, new Dictionary<string, JsonElement> { ["ereignis"] = ereignis });
        }
    }

    private static Worker W(int nr) => new($"CTX-W00{nr}");
    private static Ergebnis Ergebnis(string regel, params Worker[] worker) => Bewerter.Bewerte(Satz, [.. worker.Select(w => w.Daten())], new()).Single(e => e.Regel.Id == regel);
    private static Zusammenhangsbild? Bild(string regel, params Worker[] worker) => Ergebnis(regel, worker).Zusammenhang;

    [Fact]
    public void Netz_fehlt_kurz_vor_der_Registrierung()
    {
        var bild = Bild("EVT-050", W(2).Gestartet("06:01").Am(Citrix, 1022, ["05:00", "06:04", "09:00"]).Am(Netlogon, 5719, ["06:02", "08:55"]))!;
        var a = Assert.Single(bild.Ausloeser);
        Assert.Equal(("EVT-031", "Kein Netz zum Domänencontroller", 2, 3, "CTX-W002"), (a.RegelId, a.Titel, a.Treffer, a.Bekannt, a.System));
        Assert.Equal([("08:55", "NETLOGON 5719", false), ("09:00", "", true)], a.Ablauf.Select(s => ($"{s.Zeit:HH:mm}", s.Ereignis, s.Selbst)));
        Assert.Equal([1, 1, 0], bild.Vorfaelle.Select(v => v.Davor.Count)); // neuste zuerst
    }

    private static readonly string[] Laeufe = ["05:10", "06:50", "08:25", "10:05", "11:50", "13:30", "15:05"];
    private static readonly string[] Danach = ["06:51", "08:26", "10:06", "11:51", "13:31", "15:06"];

    [Fact]
    public void Dienst_endet_kurz_nach_der_Aktualisierung_der_Richtlinien()
    {
        var e = Ergebnis("EVT-022", W(1).Aktualisiert(Laeufe).Am(Dienste, 7034, Danach, "Beispieldienst"), W(2).Aktualisiert(Laeufe).Am(Dienste, 7034, [.. Danach[..4], "14:40"], "Beispieldienst"), W(3).Am(Dienste, 7034, ["09:00"], "Anderer Dienst"));
        Assert.Equal([Musterart.Richtlinien, Musterart.Abstand], Assert.Single(e.Auffaellig!).Muster!.Select(m => m.Art));
        var b = e.Zusammenhang!.Richtlinien!;
        Assert.Equal(("Beispieldienst", 10, 11, 100), (Assert.Single(b.Programme), b.Treffer, b.Vergleichbar, b.Minuten));
        Assert.Equal(("04:00", "16:00"), ($"{b.Von:HH:mm}", $"{b.Bis:HH:mm}"));
        Assert.Equal([("CTX-W001", 7, 6), ("CTX-W002", 7, 5)], b.Systeme.Select(s => (s.System, s.Laeufe.Count, s.Ereignisse.Count)));
        Assert.True(b.Systeme[0].Laeufe[0] < b.Systeme[0].Laeufe[1]); // älteste zuerst, wie im Zeitstrahl
    }

    /// <summary>Richtlinien stellen Dienste ein, aber keine Abstürze. Dort bleibt es bei der Beobachtung.</summary>
    [Fact]
    public void Absturz_kurz_nach_der_Aktualisierung_ist_nur_ein_Muster()
    {
        var e = Ergebnis("EVT-002", W(1).Aktualisiert(Laeufe).Am("Application Error", 1000, Danach, "beispiel.exe", anzahl: 12));
        if (e.Auffaellig is not { Count: > 0 }) e = Ergebnis("EVT-001", W(1).Aktualisiert(Laeufe).Am("Application Error", 1000, Danach, "OUTLOOK.EXE", anzahl: 12));
        Assert.Contains(Musterart.Richtlinien, Assert.Single(e.Auffaellig!).Muster!.Select(m => m.Art));
        Assert.Null(e.Zusammenhang?.Richtlinien);
    }

    /// <summary>Ein ZIP mit unsinnigen Zeiten darf den Import nicht abbrechen. Sie gelten als kein Datum und tragen keinen Bezug.</summary>
    [Theory]
    [InlineData("9999-12-31T")]
    [InlineData("0001-01-01T")]
    public void Zeiten_am_Rand_des_Kalenders(string tag)
    {
        string[] laeufe = [.. new[] { "00:00:00", "08:00:00", "16:00:00", "23:30:00" }.Select(z => tag + z)];
        if (tag[0] == '0') laeufe = [.. laeufe[..1], "0001-01-01T00:31:00", "0001-01-01T01:02:00"];
        var danach = laeufe.Select(z => z[..^2] + "20").ToArray();
        var e = Ergebnis("EVT-022", W(1).Aktualisiert(laeufe).Am(Dienste, 7034, danach, "Beispieldienst", anzahl: 12));
        Assert.Equal(Status.Abweichend, e.Status);
        Assert.Null(e.Zusammenhang?.Richtlinien);
    }

    /// <summary>«alle rund 90 Minuten» gilt nur, wenn es für jeden genannten Dienst stimmt.</summary>
    [Fact]
    public void Abstand_nur_wenn_alle_Dienste_denselben_haben()
    {
        string[] gross = [.. new[] { "2026-12-26T00:00", "2026-12-26T10:00", "2026-12-26T20:00", "2026-12-27T06:00", "2026-12-27T16:00", "2026-12-28T02:00" }.Select(z => z + ":00")];
        string[] klein = [.. Enumerable.Range(0, 7).Select(i => new DateTime(2026, 12, 29, 5, 0, 0).AddMinutes(90 * i).ToString("s"))];
        string[] laeufe = [.. gross, .. klein];
        int Minuten(string[] zweiter) => Ergebnis("EVT-022", W(1).Aktualisiert(laeufe).Am(Dienste, 7034, klein, "Dienst A", anzahl: 12).Am(Dienste, 7034, zweiter, "Dienst B", anzahl: 11)).Zusammenhang!.Richtlinien!.Minuten;
        Assert.Equal(90, Minuten(klein));
        Assert.Equal(0, Minuten(gross));
    }

    [Fact]
    public void Hoechstens_fuenf_Systeme_im_Zeitstrahl() =>
        Assert.Equal(5, Ergebnis("EVT-022", [.. Enumerable.Range(1, 7).Select(i => W(i).Aktualisiert(Laeufe).Am(Dienste, 7034, Danach, "Beispieldienst"))]).Zusammenhang!.Richtlinien!.Systeme.Count);

    [Fact]
    public void Bewertung_von_frueher_ohne_Muster_laesst_sich_lesen()
    {
        var optionen = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Assert.Null(JsonSerializer.Deserialize<Auffaelligkeit>("{\"programm\":\"a\",\"modul\":\"\",\"code\":\"\",\"anzahl\":3,\"worker\":1}", optionen)!.Muster);
        Assert.Null(JsonSerializer.Deserialize<Zusammenhangsbild>("{\"ausloeser\":[],\"vorfaelle\":[],\"funde\":[],\"einzelheitenFehlen\":false}", optionen)!.Richtlinien);
    }

    [Fact]
    public void Ablauf_nennt_den_Start()
    {
        var a = Bild("EVT-050", W(2).Gestartet("06:01").Am(Citrix, 1022, ["06:04"]).Am(Netlogon, 5719, ["06:02"]), W(3).Am(Citrix, 1022, ["05:04"]).Am(Netlogon, 5719, ["05:02"]))!.Ausloeser.Single();
        Assert.Equal(["Worker gestartet", "Kein Netz zum Domänencontroller", "VDA kann sich bei keinem Delivery Controller registrieren"], a.Ablauf.Select(s => s.Text));
    }

    [Theory]
    [InlineData("06:00:00", 2)]
    [InlineData("05:59:59", 0)]
    [InlineData("06:10:01", 0)] // danach
    public void Hoechstens_zehn_Minuten_davor(string netz, int treffer)
    {
        var bild = Bild("EVT-050", W(1).Am(Citrix, 1022, ["06:10"]).Am(Netlogon, 5719, [netz]), W(2).Am(Citrix, 1022, ["06:10"]).Am(Netlogon, 5719, [netz]));
        Assert.Equal(treffer, bild?.Ausloeser.Sum(a => a.Treffer) ?? 0);
    }

    /// <summary>Bei der Umstellung auf Winterzeit steht «02:05» für zwei verschiedene Zeitpunkte.</summary>
    [Theory]
    [InlineData("06", 0)]
    [InlineData("07", 2)]
    public void In_der_doppelten_Stunde_wird_nicht_verglichen(string stunde, int treffer)
    {
        var bild = Bild("EVT-050", W(1).Doppelt(stunde).Am(Citrix, 1022, ["06:10"]).Am(Netlogon, 5719, ["06:05"]), W(2).Doppelt(stunde).Am(Citrix, 1022, ["06:10"]).Am(Netlogon, 5719, ["06:05"]));
        Assert.Equal(treffer, bild?.Ausloeser.Sum(a => a.Treffer) ?? 0);
        Assert.Equal(treffer / 2, Ergebnis("EVT-050", W(1).Doppelt(stunde).Gestartet("06:01").Am(Citrix, 1022, ["06:04"])).Vorkommen!.Single().NachStart);
    }

    [Fact]
    public void Anderer_Worker_zaehlt_nicht() => Assert.Null(Bild("EVT-050", W(1).Am(Citrix, 1022, ["06:04", "07:04"]), W(2).Am(Netlogon, 5719, ["06:02", "07:02"])));

    [Fact]
    public void Worker_ohne_beide_Meldungen_stuetzen_den_Verdacht()
    {
        var a = Bild("EVT-050", W(1).Am(Citrix, 1022, ["06:04", "07:04"]).Am(Netlogon, 5719, ["06:02", "07:02"]), W(2).Am(Netlogon, 5719, ["06:02"]), W(3))!.Ausloeser.Single();
        Assert.Equal(["CTX-W003"], a.OhneBeide);
    }

    /// <summary>Ein abgewählter oder gescheiterter Bereich darf die Bewertung der ganzen Akte nicht abbrechen.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("EVT-020")]
    public void Worker_ohne_gelesene_Ereignisse_bricht_nichts_ab(string? regel)
    {
        var ohne = new SystemDaten("CTX-W009", "Worker", new Dictionary<string, Bereichsstand> { ["ereignis"] = new(Bereichsstand.NichtGelesen, "Kein Zugriff", []) }, new Dictionary<string, JsonElement>());
        var mit = regel is null ? W(1).Am(Citrix, 1022, ["06:04", "07:04"]).Am(Netlogon, 5719, ["06:02", "07:02"])
            : W(1).Am(Kernel, 41, ["06:04", "07:04"]).Am("Microsoft-Windows-Resource-Exhaustion-Detector", 2004, ["06:02", "07:02"]);
        var e = Bewerter.Bewerte(Satz, [mit.Daten(), W(3).Daten(), ohne], new()).Single(e => e.Regel.Id == (regel ?? "EVT-050"));
        Assert.Equal(["CTX-W003"], Assert.Single(e.Zusammenhang!.Ausloeser).OhneBeide);
    }

    [Fact]
    public void Paare_haengen_am_Ereignis_und_nicht_an_der_ID_der_Regel()
    {
        var satz = Satz with { Regeln = [.. Satz.Regeln.Where(r => r.Ereignis is not null).Select(r => r with { Id = "DEMO-" + r.Id })] };
        var e = Bewerter.Bewerte(satz, [W(1).Am(Citrix, 1022, ["06:04"]).Am(Netlogon, 5719, ["06:02"]).Daten()], new()).Single(e => e.Regel.Id == "DEMO-EVT-050");
        Assert.Equal("DEMO-EVT-031", Assert.Single(e.Zusammenhang!.Vorfaelle.Single().Davor).RegelId);
    }

    [Fact]
    public void Ein_einzelner_Treffer_steht_nur_beim_Zeitpunkt()
    {
        var bild = Bild("EVT-050", W(1).Am(Citrix, 1022, ["06:04"]).Am(Netlogon, 5719, ["06:02"]))!;
        Assert.Empty(bild.Ausloeser);
        Assert.Equal(new Verweis("EVT-031", "Kein Netz zum Domänencontroller"), Assert.Single(Assert.Single(bild.Vorfaelle).Davor));
    }

    [Fact]
    public void Weniger_als_die_Haelfte_ist_kein_Ausloeser() =>
        Assert.Empty(Bild("EVT-050", W(1).Am(Citrix, 1022, ["06:04", "07:04", "08:04", "09:04", "10:04"]).Am(Netlogon, 5719, ["06:02", "07:02"]))!.Ausloeser);

    [Fact]
    public void Nur_feste_Paare_zaehlen() => Assert.Null(Bild("EVT-022", W(1).Am(Dienste, 7034, ["06:04", "07:04"], "Beispieldienst").Am(Netlogon, 5719, ["06:02", "07:02"])));

    [Theory]
    [InlineData("06:06", 1)]
    [InlineData("06:07", 0)]
    [InlineData("06:00", 1)] // der Dienst, der den Start meldet, läuft nicht als Erster
    [InlineData("05:59", 0)]
    public void Kurz_nach_dem_Start(string um, int anzahl) => Assert.Equal(anzahl, Assert.Single(Ergebnis("EVT-023", W(1).Am("EventLog", 6005, ["06:01"]).Am(Dienste, 7000, [um], "Beispieldienst", "1053")).Vorkommen!).NachStart);

    [Fact]
    public void Neustart_nennt_wie_es_dazu_kam()
    {
        var bild = Bild("EVT-020", W(1).Am(Kernel, 41, ["07:31"], grund: "Einschaltknopf").Am(Kernel, 41, ["03:12"], grund: "keine Angabe").Am("EventLog", 6008, ["03:13", "07:32", "12:00"]).Am("Microsoft-Windows-Resource-Exhaustion-Detector", 2004, ["07:25"]),
            W(3).Am(Kernel, 41, ["09:40", "14:05"], code: "0x0000009F", grund: "Bluescreen"))!;
        // 12:00 meldet nur 6008
        Assert.Equal([("CTX-W003", "14:05", "Bluescreen"), ("CTX-W001", "12:00", ""), ("CTX-W003", "09:40", "Bluescreen"), ("CTX-W001", "07:31", "Einschaltknopf"), ("CTX-W001", "03:12", "keine Angabe")], bild.Vorfaelle.Select(v => (v.System, $"{v.Zeit:HH:mm}", v.Grund)));
        Assert.Equal("EVT-024", Assert.Single(bild.Vorfaelle.SelectMany(v => v.Davor)).RegelId);
        Assert.Empty(bild.Ausloeser); // 2 von 5
    }

    [Fact]
    public void Bluescreen_nach_dem_Neustart_gemeldet_gehoert_dazu()
    {
        var bild = Bild("EVT-020", W(3).Am(Kernel, 41, ["09:40", "14:05"], grund: "keine Angabe").Am("Microsoft-Windows-WER-SystemErrorReporting", 1001, ["09:42", "14:06"], code: "0x0000009f"))!;
        var a = Assert.Single(bild.Ausloeser);
        Assert.Equal(("EVT-021", 2, 2), (a.RegelId, a.Treffer, a.Bekannt));
        Assert.All(bild.Vorfaelle, v => Assert.Equal(("Bluescreen", "0x0000009f"), (v.Grund, v.Code)));
    }

    private static Worker MitFund(int nr, params (int Id, string Um, string Aktion)[] schritte) =>
        schritte.Aggregate(W(nr), (w, s) => w.Am(Defender, s.Id, [s.Um], grund: s.Aktion, code: s.Id is 1119 ? "0x80508022" : "", fund: Trojaner, einstufung: "schwerwiegend"));

    [Theory]
    [InlineData(true, "1116 10:00", "1117 10:01 Quarantäne")]
    [InlineData(true, "1116 10:00", "1117 10:00 Entfernen")]
    [InlineData(true, "1119 10:00 Entfernen", "1116 10:00", "1117 10:05 Bereinigen")]
    [InlineData(false, "1116 10:00")]
    [InlineData(false, "1116 10:00", "1117 10:01 Quarantäne", "1116 11:00")]
    [InlineData(false, "1116 10:00", "1117 10:01 Zulassen")]
    [InlineData(false, "1116 10:00", "1117 10:01 Blockieren")]
    [InlineData(false, "1116 10:00", "1119 10:01 Entfernen")]
    [InlineData(false, "1116 10:00", "1117 10:01 Quarantäne", "1119 10:01 Entfernen")]
    public void Fund_gilt_erst_nach_einer_gelungenen_Aktion_als_bereinigt(bool bereinigt, params string[] schritte)
    {
        var bild = Bild("EVT-040", MitFund(1, [.. schritte.Select(s => s.Split(' ')).Select(t => (int.Parse(t[0]), t[1], t.Length > 2 ? t[2] : ""))]))!;
        Assert.Equal(bereinigt, Assert.Single(bild.Funde).Bereinigt);
    }

    [Theory]
    [InlineData(true, "Entfernen", "1116 10:00", "1119 10:01 Entfernen")]
    [InlineData(false, "Quarantäne", "1116 10:00", "1117 10:01 Quarantäne", "1116 11:00")]
    [InlineData(false, "", "1116 10:00")]
    public void Offener_Fund_sagt_ob_die_Aktion_scheiterte(bool gescheitert, string aktion, params string[] schritte)
    {
        var fund = Assert.Single(Bild("EVT-040", MitFund(1, [.. schritte.Select(s => s.Split(' ')).Select(t => (int.Parse(t[0]), t[1], t.Length > 2 ? t[2] : ""))]))!.Funde);
        Assert.Equal((gescheitert, aktion), (fund.Gescheitert, fund.Aktion));
    }

    [Fact]
    public void Offene_Funde_stehen_zuoberst_mit_Aktion_und_Code()
    {
        var bild = Bild("EVT-040", MitFund(1, (1116, "10:00", ""), (1117, "10:01", "Quarantäne")), MitFund(2, (1116, "09:00", ""), (1119, "09:01", "Entfernen")).Am(Defender, 1116, ["08:00"], einstufung: "niedrig"))!;
        Assert.Equal([(false, "CTX-W002", "Entfernen", "0x80508022"), (true, "CTX-W001", "Quarantäne", "")], bild.Funde.Select(f => (f.Bereinigt, string.Join(",", f.Worker), f.Aktion, f.Code)));
        Assert.Equal((Trojaner, "schwerwiegend"), (bild.Funde[0].Name, bild.Funde[0].Einstufung));
    }

    [Fact]
    public void Aelterer_Sammler_hat_nur_gezaehlt()
    {
        var e = Ergebnis("EVT-040", W(1).NurGezaehlt(Defender, 1116, "10:00"));
        Assert.Equal(Status.Abweichend, e.Status);
        Assert.True(e.Zusammenhang!.EinzelheitenFehlen);
        Assert.Empty(e.Zusammenhang.Funde);
        Assert.False(Bild("EVT-040", MitFund(1, (1116, "10:00", "")))!.EinzelheitenFehlen);
        Assert.Null(Bild("EVT-050", W(1).NurGezaehlt(Citrix, 1022, "10:00"))); // dort gibt es keine Einzelheiten
    }

    [Fact]
    public void Aelterer_Sammler_behauptet_nichts_zur_Art_des_Neustarts()
    {
        var bild = Bild("EVT-020", W(1).NurGezaehlt(Kernel, 41, "03:12", "09:40").Am("Microsoft-Windows-WER-SystemErrorReporting", 1001, ["09:41"], code: "0x0000009F"))!;
        Assert.True(bild.EinzelheitenFehlen);
        Assert.Equal(["Bluescreen", "nicht gelesen"], bild.Vorfaelle.Select(v => v.Grund));
    }

    [Fact]
    public void Einzelheiten_aendern_weder_Status_noch_Anzahl()
    {
        var ohne = Ergebnis("EVT-023", W(1).NurGezaehlt(Dienste, 7000, "06:00", "07:00", "08:00"));
        var mit = Ergebnis("EVT-023", W(1).Am(Dienste, 7000, ["06:00", "07:00"], code: "1069").Am(Dienste, 7000, ["08:00"], code: "1053").Am(Dienste, 7001, ["09:00"], code: "1068", fund: "Anderer Dienst"));
        Assert.Equal((ohne.Status, ohne.Gelesen, ohne.Betroffen), (mit.Status, mit.Gelesen, mit.Betroffen));
        Assert.Equal([("1053", 1), ("1069", 2)], mit.Vorkommen!.Select(v => (v.Code, v.Anzahl)).Order()); // 7001 meldet dasselbe Problem
    }

    [Fact]
    public void Neustart_zaehlt_41_und_6008_nur_einmal()
    {
        var v = Assert.Single(Ergebnis("EVT-020", W(1).Am(Kernel, 41, ["07:31"], grund: "Einschaltknopf").Am("EventLog", 6008, ["07:32"])).Vorkommen!);
        Assert.Equal((1, "Einschaltknopf"), (v.Anzahl, v.Grund));
    }

    private const string Fehler1000 = "Application Error", Net = ".NET Runtime", NichtGefunden = "System.IO.FileNotFoundException";

    [Fact]
    public void Absturz_nennt_den_NET_Fehler_kurz_davor()
    {
        var w = W(1).Am(Fehler1000, 1000, ["10:00:30", "11:00", "12:00"], "beispiel.exe", "0xE0434352").Am(Net, 1026, ["10:00:28", "11:01", "12:01:01"], "Beispiel.exe", NichtGefunden).Am(Net, 1026, ["12:00"], "anderes.exe", "System.Exception");
        var v = Assert.Single(Ergebnis("EVT-001", w).Vorkommen!);
        Assert.Equal((2, NichtGefunden), (v.Dotnet, v.Dotnetfehler)); // 12:01:01 liegt mehr als 1 Minute daneben
        Assert.Equal((0, ""), Ergebnis("EVT-002", w).Vorkommen!.Select(x => (x.Dotnet, x.Dotnetfehler)).Single());
    }

    [Fact]
    public void Doppelt_gemeldeter_Absturz_verweist_auf_den_anderen_Befund()
    {
        var e = Ergebnis("EVT-002", W(1).Am(Fehler1000, 1000, ["10:00", "11:00"], "beispiel.exe").Am(Net, 1026, ["10:00", "11:00"], "beispiel.exe", NichtGefunden), W(2));
        Assert.Equal((Status.Erfuellt, "2-mal auf 1 Worker, steht bei «Programm stürzt ab»"), (e.Status, e.Gelesen));
        Assert.Equal(["2-mal, steht bei «Programm stürzt ab»", "kein Ereignis"], e.Einzeln.Select(x => x.Gelesen));
        var w = Assert.Single(e.Weggelassen!);
        Assert.Equal((2, "CTX-W001", "EVT-001", "Programm stürzt ab", ""), (w.Anzahl, Assert.Single(w.Systeme), w.RegelId, w.Titel, w.Quelle));
    }

    [Fact]
    public void Zu_langsamer_Dienst_loest_den_gescheiterten_Start_desselben_Dienstes_aus()
    {
        var a = Assert.Single(Bild("EVT-023", W(1).Am(Dienste, 7009, ["06:00", "07:00"], "Beispieldienst").Am(Dienste, 7000, ["06:01", "07:01"], "Beispieldienst", "1053"))!.Ausloeser);
        Assert.Equal(("EVT-027", 2), (a.RegelId, a.Treffer));
    }

    [Fact]
    public void Bewertung_von_frueher_bleibt_lesbar()
    {
        var e = Ergebnis("EVT-050", W(1).Am(Citrix, 1022, ["06:04"]).Am(Netlogon, 5719, ["06:02"]));
        var text = JsonSerializer.Serialize(e with { Zusammenhang = null });
        Assert.DoesNotContain("Zusammenhang", text);
        Assert.Single(JsonSerializer.Deserialize<Ergebnis>(JsonSerializer.Serialize(e))!.Zusammenhang!.Vorfaelle);
    }
}
