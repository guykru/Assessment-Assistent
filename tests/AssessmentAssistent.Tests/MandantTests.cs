using System.Text.Json;
using System.Text.Json.Nodes;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Bedingter Zugriff und Rollen aus Entra ID. Alle Namen sind erfunden.</summary>
public sealed class MandantTests
{
    private static readonly IReadOnlyDictionary<string, string> Rollen =
        Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen")).HoheRollen.ToDictionary(r => r.Id, r => r.Name);
    private const string Global = "62e90394-69f5-4237-9190-012177145e10", Helpdesk = "729827e3-9c14-49f7-bb1b-9608f156bbb8";

    private static JsonObject Entra(bool? standards, params JsonObject[] richtlinien) => new()
    {
        ["Sicherheitsstandards"] = standards, ["Richtlinien"] = new JsonArray([.. richtlinien]), ["Sms"] = false, ["Anruf"] = false, ["Umstellung"] = "migrationComplete",
    };

    /// <summary>Mehrstufige Anmeldung für alle, ohne Vorbehalt. Die Tests ändern einzelne Felder.</summary>
    private static JsonObject Richtlinie(string name = "MFA", params (string Feld, JsonNode? Wert)[] anders)
    {
        var r = (JsonObject)JsonNode.Parse("""
            { "Zustand": "enabled", "Alle": true, "Rollen": [], "OhneRollen": [], "Benutzer": 0, "Gruppen": 0, "Gaeste": false, "OhneBenutzer": 0, "OhneGruppen": 0, "OhneGaeste": false,
              "AlleAnwendungen": true, "OhneAnwendungen": 0, "Programme": ["all"], "Verfahren": [], "Bedingungen": [], "Verknuepfung": "OR", "Verlangt": ["mfa"], "Staerke": false }
            """)!;
        r["Name"] = name;
        foreach (var (feld, wert) in anders) r[feld] = wert;
        return r;
    }

    private static JsonArray Liste(params string[] texte) => new([.. texte.Select(t => (JsonNode)t)]);

    private static JsonObject Zuweisung(string? name, string rolle = Global, string art = "Benutzer", bool? aktiv = true, bool? gast = false, bool? sync = false, bool ganz = true, bool abrufbar = false) => new()
    {
        ["Rolle"] = rolle, ["Art"] = art, ["Name"] = name, ["Aktiv"] = aktiv, ["Gast"] = gast, ["Synchronisiert"] = sync, ["Abrufbar"] = abrufbar, ["Mandantweit"] = ganz,
    };

    private static JsonObject Inhaber(params JsonObject[] zuweisungen) => new() { ["AbrufbareGelesen"] = true, ["Zuweisungen"] = new JsonArray([.. zuweisungen.Select(z => z.DeepClone())]) };

    private static JsonElement Werte(JsonObject? entra, JsonObject? rollen = null, Bereichsstand? stand = null)
    {
        var (bereiche, daten) = (new Dictionary<string, Bereichsstand>(), new Dictionary<string, JsonElement>());
        void Mit(string name, JsonObject? inhalt, Bereichsstand s)
        {
            bereiche[name] = s;
            if (inhalt is not null) daten[name] = JsonSerializer.SerializeToElement(inhalt);
        }
        Mit("entra", entra, stand ?? new(entra is null ? Bereichsstand.NichtGelesen : Bereichsstand.Gelesen, entra is null ? "Die Zustimmung fehlt" : "", []));
        Mit("entra-rollen", rollen, new(rollen is null ? Bereichsstand.NichtGelesen : Bereichsstand.Gelesen, rollen is null ? "Die Zustimmung fehlt" : "", []));
        var d = Mandant.Ergaenze(new("Mandant", "EntraId", bereiche, daten), Rollen);
        Assert.Equal(Bereichsstand.Gelesen, d.Bereiche["mandant"].Status);
        return d.Daten["mandant"];
    }

    private static string Text(JsonElement e) => e.ValueKind == JsonValueKind.Object ? "Offen: " + e.GetProperty("Offen").GetString() : e.ToString();
    private static string Wert(JsonElement m, string feld) => Text(m.GetProperty(feld).GetProperty("Wert"));
    private static string Anzahl(JsonElement m, string feld) => Text(m.GetProperty(feld).GetProperty("Anzahl"));
    private static string[] Texte(JsonElement m, string feld, string unter) => [.. m.GetProperty(feld).GetProperty(unter).EnumerateArray().Select(x => x.GetString()!)];

    [Fact]
    public void Sicherheitsstandards_erfuellen_alles_ausser_dem_Geraetecode()
    {
        var m = Werte(Entra(true));
        Assert.All(new[] { "Grundschutz", "MfaAdministratoren", "MfaAlle", "VeraltetGesperrt" }, f => Assert.Equal("Ja", Wert(m, f)));
        Assert.Equal(["Sicherheitsstandards: Von gewöhnlichen Benutzern verlangt Microsoft die mehrstufige Anmeldung nur bei Bedarf"], Texte(m, "MfaAlle", "Ausnahmen"));
        Assert.Empty(Texte(m, "MfaAdministratoren", "Ausnahmen"));
        // Für ältere Mandanten sagt Microsoft nicht eindeutig, dass die Standards den Gerätecode sperren
        Assert.StartsWith("Offen: Die Sicherheitsstandards sperren den Gerätecode", Wert(m, "GeraetecodeGesperrt"));
    }

    [Fact]
    public void Ausnahmen_bleiben_wenn_die_andere_Richtlinie_nur_einen_Teil_abdeckt()
    {
        string[] Ausnahmen(params JsonObject[] r) => Texte(Werte(Entra(false, r)), "MfaAdministratoren", "Ausnahmen");
        var alle = Richtlinie("Alle", ("OhneBenutzer", 40));
        Assert.Equal(["Richtlinie «Alle»: ohne 40 Benutzer"], Ausnahmen((JsonObject)alle.DeepClone(), Richtlinie("Global", ("Alle", false), ("Rollen", Liste(Global)))));
        Assert.Empty(Ausnahmen(alle, Richtlinie("Rollen", ("Alle", false), ("Rollen", Liste([.. Rollen.Keys])))));

        var m = Werte(Entra(false, Sperre("A", Liste("exchangeActiveSync")), Sperre("B", Liste("other"), ("OhneBenutzer", 50))));
        Assert.Equal("Ja", Wert(m, "VeraltetGesperrt"));
        Assert.Equal(["Richtlinie «B»: ohne 50 Benutzer"], Texte(m, "VeraltetGesperrt", "Ausnahmen"));
    }

    [Fact]
    public void Berichtsmodus_zaehlt_nicht()
    {
        var m = Werte(Entra(false, Richtlinie("Probe", ("Zustand", "enabledForReportingButNotEnforced")), Richtlinie("Aus", ("Zustand", "disabled"))));
        Assert.All(new[] { "Grundschutz", "MfaAdministratoren", "MfaAlle" }, f =>
        {
            Assert.Equal("Nein", Wert(m, f));
            Assert.Equal(["Richtlinie «Probe»: nur Berichtsmodus"], Texte(m, f, "Ausnahmen"));
        });
    }

    [Fact]
    public void Mfa_oder_konformes_Geraet_ist_offen()
    {
        var m = Werte(Entra(false, Richtlinie("Wahl", ("Verlangt", Liste("mfa", "compliantDevice")))));
        Assert.Equal("Offen: Richtlinie «Wahl»: lässt statt der mehrstufigen Anmeldung auch eine andere Vorgabe zu", Wert(m, "MfaAlle"));
        Assert.Equal("Ja", Wert(Werte(Entra(false, Richtlinie("Beides", ("Verlangt", Liste("mfa", "compliantDevice")), ("Verknuepfung", "AND")))), "MfaAlle"));
    }

    [Fact]
    public void Authentifizierungsstaerke_zaehlt_als_mehrstufig()
    {
        Assert.Equal("Ja", Wert(Werte(Entra(false, Richtlinie("Stark", ("Verlangt", Liste()), ("Staerke", true)))), "MfaAlle"));
        Assert.Equal("Nein", Wert(Werte(Entra(false, Richtlinie("Eigene", ("Verlangt", Liste("strength"))))), "MfaAlle"));
    }

    [Fact]
    public void Ausnahme_fuer_Orte_ist_offen_und_nennt_die_Richtlinie()
    {
        var m = Werte(Entra(false, Richtlinie("Extern", ("Bedingungen", Liste("Orte", "Andere")))));
        Assert.Equal("Offen: Richtlinie «Extern»: gilt nur eingeschränkt (Orte, Andere)", Wert(m, "MfaAlle"));
        Assert.StartsWith("Offen: Richtlinie «Extern»", Wert(m, "MfaAdministratoren"));
    }

    [Theory]
    [InlineData("AlleAnwendungen", "false", "nicht für alle Anwendungen")]
    [InlineData("OhneAnwendungen", "1", "1 Anwendung ausgenommen")]
    [InlineData("Programme", """["browser"]""", "nicht für alle Programme")]
    [InlineData("Verfahren", """["deviceCodeFlow"]""", "nur für einzelne Arten der Anmeldung")]
    public void Jede_Einschraenkung_ist_offen(string feld, string wert, string grund) =>
        Assert.Equal($"Offen: Richtlinie «R»: {grund}", Wert(Werte(Entra(false, Richtlinie("R", (feld, JsonNode.Parse(wert))))), "MfaAlle"));

    [Fact]
    public void Browser_und_Programme_genuegen_fuer_die_mehrstufige_Anmeldung() =>
        Assert.Equal("Ja", Wert(Werte(Entra(false, Richtlinie("R", ("Programme", Liste("browser", "mobileAppsAndDesktopClients"))))), "MfaAlle"));

    [Fact]
    public void Ausgenommene_Benutzer_aendern_Ja_nicht_und_werden_genannt()
    {
        var m = Werte(Entra(false, Richtlinie("MFA", ("OhneBenutzer", 2), ("OhneGaeste", true))));
        Assert.Equal("Ja", Wert(m, "MfaAlle"));
        Assert.Equal(["Richtlinie «MFA»: ohne 2 Benutzer, Gäste"], Texte(m, "MfaAlle", "Ausnahmen"));
        // Eine zweite Richtlinie ohne Ausnahme schliesst die Lücke
        Assert.Empty(Texte(Werte(Entra(false, Richtlinie("MFA", ("OhneBenutzer", 2)), Richtlinie("Voll"))), "MfaAlle", "Ausnahmen"));
    }

    [Fact]
    public void Nur_einzelne_Gruppen_sind_offen_nur_Rollen_sind_Nein()
    {
        Assert.Equal("Offen: Richtlinie «G»: gilt nur für einzelne Benutzer oder Gruppen", Wert(Werte(Entra(false, Richtlinie("G", ("Alle", false), ("Gruppen", 3)))), "MfaAlle"));
        Assert.Equal("Nein", Wert(Werte(Entra(false, Richtlinie("A", ("Alle", false), ("Rollen", Liste(Global))))), "MfaAlle"));
    }

    [Fact]
    public void Zwei_Richtlinien_decken_zusammen_alle_Rollen()
    {
        string[] alle = [.. Rollen.Keys];
        var m = Werte(Entra(false, Richtlinie("A", ("Alle", false), ("Rollen", Liste(alle[..7]))), Richtlinie("B", ("Alle", false), ("Rollen", Liste(alle[6..])))));
        Assert.Equal(("Ja", "Nein"), (Wert(m, "MfaAdministratoren"), Wert(m, "MfaAlle")));
    }

    [Fact]
    public void Dreizehn_von_vierzehn_Rollen_ist_Nein()
    {
        Assert.Equal(14, Rollen.Count);
        var m = Werte(Entra(false, Richtlinie("A", ("Alle", false), ("Rollen", Liste([.. Rollen.Keys.Where(k => k != Helpdesk)])))));
        Assert.Equal("Nein", Wert(m, "MfaAdministratoren"));
        Assert.Equal(["Nicht erfasst: Helpdesk-Administrator"], Texte(m, "MfaAdministratoren", "Ausnahmen"));
        // Auch bei einer Richtlinie für alle zählt eine ausgenommene Rolle nicht als erfasst
        m = Werte(Entra(false, Richtlinie("Alle", ("OhneRollen", Liste(Helpdesk)))));
        Assert.Equal(("Nein", "Ja"), (Wert(m, "MfaAdministratoren"), Wert(m, "MfaAlle")));
        Assert.Equal(["Richtlinie «Alle»: ohne 1 Rolle"], Texte(m, "MfaAlle", "Ausnahmen"));
    }

    private static JsonObject Sperre(string name, JsonArray programme, params (string, JsonNode?)[] anders) => Richtlinie(name, [("Verlangt", Liste("block")), ("Programme", programme), .. anders]);

    [Fact]
    public void Alte_Verfahren_nur_halb_gesperrt_ist_offen()
    {
        Assert.Equal("Ja", Wert(Werte(Entra(false, Sperre("Alt", Liste("exchangeActiveSync", "other")))), "VeraltetGesperrt"));
        Assert.Equal("Ja", Wert(Werte(Entra(false, Sperre("A", Liste("exchangeActiveSync")), Sperre("B", Liste("other")))), "VeraltetGesperrt"));
        Assert.Equal("Offen: Richtlinie «Alt»: sperrt nur einen Teil der veralteten Verfahren", Wert(Werte(Entra(false, Sperre("Alt", Liste("other")))), "VeraltetGesperrt"));
        Assert.Equal("Offen: Richtlinie «Alt»: gilt nur für einzelne Benutzer oder Gruppen", Wert(Werte(Entra(false, Sperre("Alt", Liste("exchangeActiveSync", "other"), ("Alle", false), ("Gruppen", 1)))), "VeraltetGesperrt"));
    }

    [Fact]
    public void Sperre_nach_Ort_ist_keine_Sperre_alter_Verfahren()
    {
        var m = Werte(Entra(false, Sperre("Länder", Liste("all"), ("Bedingungen", Liste("Orte")))));
        Assert.Equal(("Nein", "Nein", "Ja"), (Wert(m, "VeraltetGesperrt"), Wert(m, "GeraetecodeGesperrt"), Wert(m, "Grundschutz")));
    }

    [Fact]
    public void Geraetecode_gesperrt_nur_mit_der_passenden_Richtlinie()
    {
        Assert.Equal("Ja", Wert(Werte(Entra(false, Sperre("Code", Liste("all"), ("Verfahren", Liste("deviceCodeFlow", "authenticationTransfer"))))), "GeraetecodeGesperrt"));
        var m = Werte(Entra(false, Sperre("Code", Liste("all"), ("Verfahren", Liste("deviceCodeFlow")), ("OhneAnwendungen", 2))));
        Assert.Equal("Offen: Richtlinie «Code»: 2 Anwendungen ausgenommen", Wert(m, "GeraetecodeGesperrt"));
        Assert.Equal("Nein", Wert(m, "VeraltetGesperrt"));
        m = Werte(Entra(false, Sperre("Code", Liste("exchangeActiveSync"), ("Verfahren", Liste("deviceCodeFlow")))));
        Assert.Equal("Offen: Richtlinie «Code»: nicht für alle Programme", Wert(m, "GeraetecodeGesperrt"));
    }

    [Fact]
    public void Keine_Richtlinie_ist_Nein()
    {
        var m = Werte(Entra(false));
        Assert.All(new[] { "Grundschutz", "MfaAdministratoren", "MfaAlle", "VeraltetGesperrt", "GeraetecodeGesperrt" }, f => Assert.Equal("Nein", Wert(m, f)));
    }

    [Fact]
    public void Bedingter_Zugriff_nicht_lesbar_ist_nicht_pruefbar()
    {
        var ohne = Entra(false);
        ohne.Remove("Richtlinien");
        var m = Werte(ohne, null, new(Bereichsstand.Teilweise, "Bedingter Zugriff: Zugriff verweigert", ["Richtlinien"]));
        Assert.Equal("Offen: Bedingter Zugriff: Zugriff verweigert", Wert(m, "MfaAlle"));
        Assert.StartsWith("Offen: ", Wert(m, "Grundschutz"));
        // Unbekannte Standards: Ein fehlender Schutz ist dann nicht belegt, ein vorhandener schon
        Assert.StartsWith("Offen: ", Wert(Werte(Entra(null)), "MfaAlle"));
        Assert.Equal("Ja", Wert(Werte(Entra(null, Richtlinie())), "MfaAlle"));
        Assert.Equal("Offen: Die Zustimmung fehlt", Wert(Werte(null, Inhaber()), "MfaAlle"));
    }

    [Fact]
    public void Eine_einzelne_Richtlinie_als_Objekt_wird_gelesen()
    {
        // PowerShell 5.1 schreibt eine Liste mit einem Eintrag teils als Einzelwert
        var e = Entra(false);
        e["Richtlinien"] = Richtlinie("MFA", ("Verlangt", "mfa"), ("Programme", "all"));
        Assert.Equal("Ja", Wert(Werte(e), "MfaAlle"));
    }

    [Theory]
    [InlineData(true, false, "migrationComplete", "Ja")]
    [InlineData(false, true, "", "Ja")]
    [InlineData(false, false, "migrationComplete", "Nein")]
    [InlineData(false, false, "", "Offen")]
    [InlineData(false, false, "unknownFutureValue", "Offen")]
    [InlineData(false, false, "premigration", "Offen: Die Umstellung")]
    [InlineData(false, false, "migrationInProgress", "Offen: Die Umstellung")]
    [InlineData(null, false, "", "Offen")]
    public void Sms_oder_Anruf(bool? sms, bool anruf, string umstellung, string erwartet)
    {
        var e = Entra(false);
        (e["Sms"], e["Anruf"], e["Umstellung"]) = (sms, anruf, umstellung);
        Assert.StartsWith(erwartet, Text(Werte(e).GetProperty("SmsOderAnruf")));
    }

    private static JsonObject[] Admins(int n) => [.. Enumerable.Range(1, n).Select(i => Zuweisung($"a{i}@muster.example"))];
    private static readonly JsonObject Vorlage = Zuweisung("Konto-9", art: "Gruppe", aktiv: null, gast: null, sync: null);
    private static JsonObject Gruppe() => (JsonObject)Vorlage.DeepClone();

    [Fact]
    public void Vier_Admins_und_eine_Gruppe_ist_offen()
    {
        Assert.Equal("4", Anzahl(Werte(null, Inhaber(Admins(4))), "GlobaleAdmins"));
        Assert.Equal("Offen: 4 gelesen. Die Rolle hat auch 1 Gruppe. Ihre Mitglieder liest der Sammler nicht", Anzahl(Werte(null, Inhaber([.. Admins(4), Gruppe()])), "GlobaleAdmins"));
    }

    [Fact]
    public void Fuenf_Admins_und_eine_Gruppe_ist_abweichend()
    {
        var m = Werte(null, Inhaber([.. Admins(5), Gruppe()]));
        Assert.Equal("5", Anzahl(m, "GlobaleAdmins"));
        Assert.Equal(5, Texte(m, "GlobaleAdmins", "Namen").Length);
    }

    [Fact]
    public void Abrufbare_Rollen_nicht_lesbar_ist_offen()
    {
        var r = Inhaber(Admins(2));
        r["AbrufbareGelesen"] = false;
        var m = Werte(null, r);
        Assert.Equal("Offen: 2 gelesen. Abrufbare Rollen (Privileged Identity Management) waren nicht lesbar", Anzahl(m, "GlobaleAdmins"));
        Assert.Equal("2", Anzahl(m, "CloudAdmins"));
        Assert.StartsWith("Offen: 0 gelesen", Anzahl(m, "Gaeste"));
    }

    [Fact]
    public void Abrufbare_Rollen_zaehlen_nicht_als_Notfallkonto()
    {
        var r = Inhaber(Zuweisung("a@muster.example", abrufbar: true), Zuweisung("b@muster.example", abrufbar: true), Zuweisung("c@muster.example"));
        Assert.Equal(("3", "1"), (Anzahl(Werte(null, r), "GlobaleAdmins"), Anzahl(Werte(null, r), "CloudAdmins")));
        // Fehlen sie, ist das hier darum keine Lücke
        r["AbrufbareGelesen"] = false;
        Assert.Equal("1", Anzahl(Werte(null, r), "CloudAdmins"));
    }

    [Fact]
    public void Rolle_nur_fuer_eine_Verwaltungseinheit_zaehlt_nicht()
    {
        var m = Werte(null, Inhaber(Zuweisung("b@muster.example"), Zuweisung("a@muster.example", Helpdesk, sync: true, gast: true, ganz: false)));
        Assert.Equal(("0", "0"), (Anzahl(m, "Synchronisiert"), Anzahl(m, "Gaeste")));
    }

    [Fact]
    public void Dasselbe_Konto_zaehlt_einmal_und_Anwendungen_nie()
    {
        var m = Werte(null, Inhaber(Zuweisung("a@muster.example", sync: true), Zuweisung("A@muster.example", Helpdesk, sync: true), Zuweisung("Konto-3", art: "Anwendung", aktiv: null, gast: null, sync: null)));
        Assert.Equal(("1", "1", "0"), (Anzahl(m, "GlobaleAdmins"), Anzahl(m, "Synchronisiert"), Anzahl(m, "Gaeste")));
        Assert.Equal(["a@muster.example"], Texte(m, "Synchronisiert", "Namen"));
    }

    [Fact]
    public void Synchronisiert_unbekannt_ist_nicht_nein()
    {
        var m = Werte(null, Inhaber(Zuweisung("Konto-1", aktiv: null, gast: null, sync: null), Zuweisung("b@muster.example")));
        Assert.Equal("Offen: 0 gelesen. 1 Konto ohne lesbare Angaben", Anzahl(m, "Synchronisiert"));
        Assert.Equal("Offen: 1 gelesen. 1 Konto ohne lesbare Angaben", Anzahl(m, "CloudAdmins"));
        Assert.Equal("2", Anzahl(m, "GlobaleAdmins"));
    }

    [Fact]
    public void Cloud_Admins_sind_aktiv_nicht_synchronisiert_und_kein_Gast()
    {
        var m = Werte(null, Inhaber(Zuweisung("a@x", aktiv: false), Zuweisung("b@x", gast: true), Zuweisung("c@x", sync: true), Zuweisung("d@x", Helpdesk), Zuweisung("e@x")));
        Assert.Equal("1", Anzahl(m, "CloudAdmins"));
        Assert.Equal(["e@x"], Texte(m, "CloudAdmins", "Namen"));
    }

    /// <summary>Jeder Mandant hat mindestens einen. Fehlt er, hat Microsoft nicht alles geliefert.</summary>
    [Fact]
    public void Kein_globaler_Administrator_ist_nie_ein_gutes_Ergebnis()
    {
        foreach (var r in new[] { Inhaber(), Inhaber(Zuweisung("a@muster.example", Helpdesk)), Inhaber(Zuweisung("Konto-3", art: "Anwendung", aktiv: null, gast: null, sync: null)) })
        {
            var m = Werte(null, r);
            foreach (var feld in new[] { "GlobaleAdmins", "CloudAdmins", "Synchronisiert", "Gaeste" })
                Assert.Equal("Offen: Microsoft lieferte keinen globalen Administrator, das kann nicht stimmen", Anzahl(m, feld));
        }
        // Was trotzdem feststeht, bleibt ein Befund
        Assert.Equal("1", Anzahl(Werte(null, Inhaber(Zuweisung("g@muster.example", Helpdesk, gast: true))), "Gaeste"));
        // Nur eine Gruppe hat die Rolle: Das kommt vor
        Assert.StartsWith("Offen: 0 gelesen. Die Rolle hat auch 1 Gruppe", Anzahl(Werte(null, Inhaber(Gruppe())), "GlobaleAdmins"));
    }

    [Fact]
    public void Anwendungen_mit_hohen_Rechten_werden_genannt()
    {
        JsonObject App(string name, string rolle = Global) => Zuweisung(name, rolle, art: "Anwendung", aktiv: null, gast: null, sync: null);
        var m = Werte(null, Inhaber(Zuweisung("a@muster.example"), App("Beispiel-Sicherung"), App("Beispiel-Sicherung", Helpdesk), App("Beispiel-Konten", Helpdesk)));
        Assert.Equal("2", Anzahl(m, "Anwendungen"));
        Assert.Equal(["Beispiel-Konten", "Beispiel-Sicherung"], Texte(m, "Anwendungen", "Namen"));
        Assert.Equal("0", Anzahl(Werte(null, Inhaber(Admins(1))), "Anwendungen"));
    }

    [Fact]
    public void Ausgenommene_Gruppe_laesst_keine_Aussage_zu()
    {
        const string offen = "Offen: Richtlinie «MFA»: nimmt 2 Gruppen aus. Ihre Mitglieder liest der Sammler nicht";
        var m = Werte(Entra(false, Richtlinie("MFA", ("OhneGruppen", 2))));
        Assert.Equal((offen, offen), (Wert(m, "MfaAdministratoren"), Wert(m, "MfaAlle")));
        m = Werte(Entra(false, Sperre("MFA", Liste("exchangeActiveSync", "other"), ("OhneGruppen", 2))));
        Assert.Equal(offen, Wert(m, "VeraltetGesperrt"));
        // Eine zweite Richtlinie ohne Gruppen schliesst die Lücke, auch wenn sie zwei Notfallkonten ausnimmt
        m = Werte(Entra(false, Richtlinie("MFA", ("OhneGruppen", 2)), Richtlinie("Zweite", ("OhneBenutzer", 2))));
        Assert.Equal(("Ja", "Ja"), (Wert(m, "MfaAdministratoren"), Wert(m, "MfaAlle")));
        // Beim Gerätecode sind Ausnahmen üblich und stehen im Befund
        m = Werte(Entra(false, Richtlinie("Code", ("Verlangt", Liste("block")), ("Verfahren", Liste("deviceCodeFlow")), ("OhneGruppen", 1))));
        Assert.Equal("Ja", Wert(m, "GeraetecodeGesperrt"));
        Assert.Equal(["Richtlinie «Code»: ohne 1 Gruppe"], Texte(m, "GeraetecodeGesperrt", "Ausnahmen"));
    }

    [Fact]
    public void Rollen_nicht_gelesen_nennt_den_Grund() => Assert.Equal("Offen: Die Zustimmung fehlt", Anzahl(Werte(Entra(true)), "GlobaleAdmins"));

    [Fact]
    public void Ohne_Rollenliste_gibt_es_kein_Ja()
    {
        var d = Mandant.Ergaenze(new("Mandant", "EntraId", new Dictionary<string, Bereichsstand> { ["entra"] = new(Bereichsstand.Gelesen, "", []) },
            new Dictionary<string, JsonElement> { ["entra"] = JsonSerializer.SerializeToElement(Entra(false, Richtlinie("A", ("Alle", false), ("Rollen", Liste(Global))))) }), new Dictionary<string, string>());
        Assert.StartsWith("Offen", Wert(d.Daten["mandant"], "MfaAdministratoren"));
    }

    private static string Dauerhaft(params JsonObject[] zuweisungen) => Anzahl(Werte(null, Inhaber(zuweisungen)), "Dauerhaft");

    [Fact]
    public void Dauerhafte_Rechte_ohne_zwei_Notfallkonten()
    {
        var (n1, n2) = (Zuweisung("notfall1"), Zuweisung("notfall2"));
        Assert.Equal("0", Dauerhaft(n1, n2));
        Assert.Equal("0", Dauerhaft(n1, n2, Zuweisung("erika", Helpdesk, abrufbar: true), Zuweisung("Dienst", Helpdesk, "Anwendung")));
        Assert.Equal("1", Dauerhaft(n1, n2, Zuweisung("Konto 1", Helpdesk)));
        Assert.Equal("1", Dauerhaft(n1, Zuweisung("lokal", sync: true)));
        // Welches der drei zu viel ist, weiss die App nicht. Sie nennt alle
        var drei = Werte(null, Inhaber(n1, n2, Zuweisung("max")));
        Assert.Equal("1", Anzahl(drei, "Dauerhaft"));
        Assert.Equal(["max", "notfall1", "notfall2"], Texte(drei, "Dauerhaft", "Namen"));
        Assert.Equal(["Konto 1"], Texte(Werte(null, Inhaber(n1, n2, Zuweisung("Konto 1", Helpdesk))), "Dauerhaft", "Namen"));
    }

    [Fact]
    public void Dauerhafte_Rechte_mit_Luecken()
    {
        var (n1, konto) = (Zuweisung("notfall1"), Zuweisung("Konto 1", Helpdesk));
        var ohne = Inhaber(n1, konto);
        ohne["AbrufbareGelesen"] = false;
        Assert.StartsWith("Offen: Abrufbare Rollen", Anzahl(Werte(null, ohne), "Dauerhaft"));
        Assert.Contains("1 Gruppe", Dauerhaft(n1, Zuweisung("Gruppe 1", Helpdesk, "Gruppe", null, null, null)));
        Assert.Equal("1", Dauerhaft(n1, konto, Zuweisung("Gruppe 1", Helpdesk, "Gruppe", null, null, null)));
        Assert.Contains("1 Konto ohne lesbare Angaben", Dauerhaft(n1, Zuweisung("Konto 2", aktiv: null, gast: null, sync: null)));
        Assert.StartsWith("Offen: Microsoft lieferte keinen", Dauerhaft());
        Assert.Equal("Offen: Die Zustimmung fehlt", Anzahl(Werte(null), "Dauerhaft"));
    }

    [Fact]
    public void Uebertragung_der_Anmeldung()
    {
        static JsonObject Sperre(params (string, JsonNode?)[] anders) => Richtlinie("Übertragung", [("Verlangt", Liste("block")), ("Verfahren", Liste("deviceCodeFlow", "authenticationTransfer")), .. anders]);
        const string feld = "UebertragungGesperrt";
        Assert.Equal("Ja", Wert(Werte(Entra(false, Sperre())), feld));
        Assert.Equal("Nein", Wert(Werte(Entra(false, Richtlinie("Gerätecode", ("Verlangt", Liste("block")), ("Verfahren", Liste("deviceCodeFlow"))))), feld));
        var bericht = Werte(Entra(false, Sperre(("Zustand", "enabledForReportingButNotEnforced"))));
        Assert.Equal("Nein", Wert(bericht, feld));
        Assert.Equal(["Richtlinie «Übertragung»: nur Berichtsmodus"], Texte(bericht, feld, "Ausnahmen"));
        Assert.StartsWith("Offen: ", Wert(Werte(Entra(false, Sperre(("Bedingungen", Liste("Orte"))))), feld));
        Assert.StartsWith("Offen: Ob die Sicherheitsstandards", Wert(Werte(Entra(true)), feld));
    }

    [Theory]
    [InlineData("migrationComplete", "Abgeschlossen")]
    [InlineData("migrationInProgress", "Läuft")]
    [InlineData("preMigration", "Nicht begonnen")]
    [InlineData("", "Offen: Der Stand der Umstellung der Anmeldeverfahren war nicht lesbar")]
    public void Umstellung_der_Anmeldeverfahren(string gelesen, string erwartet)
    {
        var e = Entra(false);
        e["Umstellung"] = gelesen;
        Assert.Equal(erwartet, Text(Werte(e).GetProperty("Umstellung")));
    }

    // ---- Verfahren gegen Phishing ----

    private static JsonObject Staerke(bool? resistent, params (string, JsonNode?)[] anders) => Richtlinie("Stark", [("Verlangt", Liste()), ("Staerke", true), ("Resistent", resistent), .. anders]);

    [Fact]
    public void Phishing_resistent_zaehlt_nur_die_passende_Staerke()
    {
        Assert.Equal("Ja", Wert(Werte(Entra(false, Staerke(true))), "ResistentAdministratoren"));
        Assert.Equal("Nein", Wert(Werte(Entra(false, Staerke(false))), "ResistentAdministratoren"));
        Assert.Equal("Nein", Wert(Werte(Entra(false, Richtlinie())), "ResistentAdministratoren"));
        // Ein Sammler vor 1.22 nennt die Verfahren der Stärke nicht
        Assert.Contains("nicht gelesen", Wert(Werte(Entra(false, Staerke(null))), "ResistentAdministratoren"), StringComparison.Ordinal);
        Assert.Equal("Nein", Wert(Werte(Entra(true)), "ResistentAdministratoren"));
    }

    [Fact]
    public void Phishing_resistent_nennt_fehlende_Rollen()
    {
        var m = Werte(Entra(false, Richtlinie(), Staerke(true, ("Alle", false), ("Rollen", Liste([.. Rollen.Keys.Where(k => k != Helpdesk)])))));
        Assert.Equal(("Ja", "Nein"), (Wert(m, "MfaAdministratoren"), Wert(m, "ResistentAdministratoren")));
        Assert.Equal(["Nicht erfasst: " + Rollen[Helpdesk]], Texte(m, "ResistentAdministratoren", "Ausnahmen"));
    }

    // ---- Zugangsdaten von Anwendungen ----

    private static JsonElement MitAnwendungen(string? anwendungen, string grund = "")
    {
        var (bereiche, daten) = (new Dictionary<string, Bereichsstand>(), new Dictionary<string, JsonElement>());
        bereiche["entra-anwendungen"] = new(anwendungen is null ? Bereichsstand.NichtGelesen : Bereichsstand.Gelesen, grund, []);
        if (anwendungen is not null) daten["entra-anwendungen"] = JsonDocument.Parse($$"""{ "Gezaehlt": 9, "Anwendungen": {{anwendungen}} }""").RootElement;
        return Mandant.Ergaenze(new("Mandant", "EntraId", bereiche, daten), Rollen).Daten["mandant"];
    }

    [Fact]
    public void Geheimnisse_und_lange_Zertifikate_von_Anwendungen()
    {
        var m = MitAnwendungen("""
            [{ "Name": "B", "Geheimnisse": 2, "ZertifikatTage": 181 }, { "Name": "A", "Geheimnisse": 0, "ZertifikatTage": 180 }, { "Name": "A", "Geheimnisse": 1, "ZertifikatTage": null }, { "Name": "A", "Geheimnisse": 1, "ZertifikatTage": null }]
            """);
        Assert.Equal(("3", "1"), (Anzahl(m, "Geheimnisse"), Anzahl(m, "LangeZertifikate")));
        Assert.Equal(["A", "A", "B"], Texte(m, "Geheimnisse", "Namen"));
        Assert.Equal(["B, 181 Tage"], Texte(m, "LangeZertifikate", "Namen"));
        Assert.Equal("0", Anzahl(MitAnwendungen("[]"), "Geheimnisse"));
    }

    [Fact]
    public void Ohne_das_freiwillige_Recht_bleiben_Anwendungen_offen()
    {
        var m = MitAnwendungen(null, "Die Zustimmung zum Recht «Application.Read.All» fehlt. Dieses Recht ist freiwillig");
        Assert.All(new[] { "Geheimnisse", "LangeZertifikate" }, f => Assert.Contains("Application.Read.All", Anzahl(m, f), StringComparison.Ordinal));
    }
}
