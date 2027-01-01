using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Braucht ZIP-Dateien aus tests/sammler.sh. Ohne sie wird der Test sichtbar übersprungen, nicht als bestanden gezählt.</summary>
public sealed class SammlerZipsFactAttribute : FactAttribute
{
    public static string? Ordner => Environment.GetEnvironmentVariable("SAMMLER_ZIPS");
    public SammlerZipsFactAttribute() { if (string.IsNullOrEmpty(Ordner)) Skip = "SAMMLER_ZIPS fehlt, bitte tests/sammler.sh starten"; }
}

/// <summary>Braucht das ZIP eines echten Laufs aus tests/sammler-windows.ps1.</summary>
public sealed class EchtesZipFactAttribute : FactAttribute
{
    public static string? Datei => Environment.GetEnvironmentVariable("SAMMLER_ECHT");
    public EchtesZipFactAttribute() { if (string.IsNullOrEmpty(Datei)) Skip = "SAMMLER_ECHT fehlt, läuft nur mit tests/sammler-windows.ps1"; }
}

/// <summary>Der Vertrag zwischen Sammler und App: Was das Skript schreibt, muss die App lesen können.</summary>
[Trait("Category", "Sammlervertrag")]
public sealed class SammlerVertragTests
{
    private static ZipInhalt Lies(string name)
    {
        using var s = File.OpenRead(Path.Combine(SammlerZipsFactAttribute.Ordner!, name));
        return SammlerZip.Lesen(s);
    }

    [SammlerZipsFact]
    public void Zip_des_Workers_laesst_sich_lesen()
    {
        var zip = Lies("worker.zip");
        Assert.Equal(("Worker", 14, true), (zip.Modus, zip.Tage, zip.Administrator));
        Assert.Equal(["CTX-W001", "CTX-W002"], zip.Systeme.Select(s => s.System));
        Assert.Equal(["absicherung", "anmeldung", "ballast", "defender", "ereignis", "fslogix", "teams-edge", "verbindung", "version", "zertifikate", "zustand"], zip.Systeme[0].Bereiche.Keys.Order());
        Assert.Equal(["ereignis"], zip.Systeme[1].Bereiche.Keys);
        Assert.All(zip.Systeme.SelectMany(s => s.Bereiche.Values), b => Assert.Equal(Bereichsstand.Gelesen, b.Status));

        var w = zip.Systeme[0].Daten;
        Assert.False(w["defender"].GetProperty("Einstellungen").GetProperty("DisableRealtimeMonitoring").GetBoolean());
        Assert.Equal(1, w["fslogix"].GetProperty(@"HKLM\SOFTWARE\FSLogix\Profiles").GetProperty("Enabled").GetInt32());
        Assert.Equal("10.0.20348.2849", w["version"].GetProperty("Windows").GetProperty("Build").GetString());
        var absturz = w["ereignis"].GetProperty("Gruppen").EnumerateArray().Single(g => g.GetProperty("Id").GetInt32() == 1000);
        Assert.Equal(("OUTLOOK.EXE", 3), (absturz.GetProperty("Programm").GetString(), absturz.GetProperty("Anzahl").GetInt32()));
        Assert.Equal(20000, w["anmeldung"].GetProperty("MedianMs").GetInt64());

        // Muster: Aktualisierung der Richtlinien, nicht übernommene Einstellungen, Zeitpunkte ohne geprüfte Regel
        var laeufe = Ereignisse.Zeitpunkte(w["ereignis"].GetProperty("Richtlinienlaeufe")).ToArray();
        Assert.NotEmpty(laeufe);
        Assert.NotNull(Ereignisse.Zeit(w["ereignis"].GetProperty("Richtlinienlaeufe"), "AeltesterEintrag"));
        var satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
        var einstellung = Bewerter.Bewerte(satz, [new("CTX-W001", "Worker", zip.Systeme[0].Bereiche, w)], new(1, 1)).Single(e => e.Regel.Id == "EVT-032");
        Assert.Equal(Status.Abweichend, einstellung.Status);
        Assert.Contains(einstellung.Vorkommen!, v => (v.Programm, v.Code, v.Name, v.Grund, v.Benutzer) == ("Drive Maps", "0x80070005", "Muster Laufwerke", "Benutzer", 1));
        Assert.Contains(w["ereignis"].GetProperty("Weitere").EnumerateArray(), x => Ereignisse.Zeitpunkte(x).Any());

        // Die Regeln zum Zustand finden ihre Angaben unter den Namen, die der Sammler schreibt
        var zustand = Bewerter.Bewerte(satz, [new("CTX-W001", "Worker", zip.Systeme[0].Bereiche, w)], new()).Where(e => e.Regel.Bereich == Zustand.Bereich).ToArray();
        Assert.Equal(5, zustand.Length);
        Assert.All(zustand, e => { Assert.NotEqual(Status.NichtPruefbar, e.Status); Assert.NotNull(e.Zustand!.Von); });
        Assert.NotNull(Zustand.ArbeitsspeicherGB(new("CTX-W001", "Worker", zip.Systeme[0].Bereiche, w)));

        // Die App findet die Herkunft unter denselben Namen, die der Sammler schreibt
        var namen = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln")).Regeln.Where(r => r.Herkunft is not null).ToDictionary(r => r.Id, r => r.Herkunft!);
        string?[] Namen(string ort) => [.. w["defender"].GetProperty("Herkunft").GetProperty(ort).EnumerateArray().Select(n => n.GetString())];
        Assert.Contains(namen["DEF-008"].Richtlinie[0], Namen("Richtlinie"));
        Assert.Contains(namen["DEF-003"].Richtlinie[0], Namen("Richtlinie"));
        Assert.Contains(namen["DEF-002"].Mdm[0], Namen("Mdm"));
        Assert.Contains(namen["DEF-020"].Mdm[0], Namen("Mdm"), StringComparer.OrdinalIgnoreCase);
    }

    [SammlerZipsFact]
    public void Zip_des_Verwaltungsservers_laesst_sich_lesen()
    {
        var zip = Lies("verwaltungsserver.zip");
        Assert.Equal("Verwaltungsserver", zip.Modus);
        var system = Assert.Single(zip.Systeme);
        Assert.Equal(["ad", "citrix", "container", "gpo"], system.Bereiche.Keys.Order());
        Assert.Equal(55000, system.Daten["citrix"].GetProperty("Anmeldung").GetProperty("MedianMs").GetInt64());
        Assert.Equal(2, system.Daten["container"].GetProperty("Verwaist").GetProperty("Anzahl").GetInt32());
        var ad = system.Daten["ad"];
        Assert.Equal((912, false), (ad.GetProperty("KrbtgtTage").GetInt32(), ad.GetProperty("GastAktiv").GetBoolean()));
        Assert.Equal(["Chefkonto"], ad.GetProperty("Gruppen").GetProperty("SchemaAdmins").GetProperty("Namen").EnumerateArray().Select(n => n.GetString()));
        Assert.Equal(["GPO 1", "GPO 3"], system.Daten["gpo"].GetProperty("Richtlinien").EnumerateArray().Select(r => r.GetProperty("Name").GetString()));
        Assert.Contains(@"SOFTWARE\Policies\Microsoft\Windows Defender\PUAProtection", system.Daten["gpo"].GetProperty("Richtlinien")[0].GetProperty("Werte").EnumerateArray().Select(n => n.GetString()));
        Assert.All(system.Daten["gpo"].GetProperty("Richtlinien").EnumerateArray(), r => Assert.True(Guid.TryParseExact(r.GetProperty("Id").GetString(), "D", out _)));
        // Volle Berichte gehören nicht ins ZIP
        Assert.DoesNotContain(zip.Dateien.Keys, k => k.Contains("/gpo/", StringComparison.Ordinal));
    }

    [SammlerZipsFact]
    public void Zentrales_Zip_laesst_sich_lesen()
    {
        var zip = Lies("Zentral.zip");
        Assert.Equal(("Verwaltungsserver", 7), (zip.Modus, zip.Tage));
        Assert.Equal([("CTX-W002", "Worker", 11), ("CTX-W003", "Worker", 11), ("FILES01", "Server", 6)], zip.Systeme.Select(s => (s.System, s.Modus, s.Bereiche.Count)));
        Assert.Empty(zip.Systeme[1].Daten);
        Assert.Equal(["absicherung", "defender", "ereignis", "version", "zertifikate", "zustand"], zip.Systeme[2].Daten.Keys.Order());
    }

    [SammlerZipsFact]
    public void Zip_mit_dem_eigenen_Server_laesst_sich_lesen()
    {
        var zip = Lies("Dieser.zip");
        Assert.Equal([("CTX-W001", "Server", 6), ("CTX-W001", "Verwaltungsserver", 1)], zip.Systeme.Select(s => (s.System, s.Modus, s.Daten.Count)));
    }

    [SammlerZipsFact]
    public void Kontrolle_laesst_sich_lesen()
    {
        var zip = Lies("Kontrolle.zip");
        Assert.True(zip.Kontrolle);
        Assert.Equal(21, zip.Tage);
        Assert.Equal(["CTX-W001 Verwaltungsserver ad", "CTX-W002 Worker defender,version", "CTX-W003 Worker zustand"],
            zip.Systeme.Select(s => $"{s.System} {s.Modus} {string.Join(",", s.Bereiche.Keys.Order())}").Order());
        Assert.Equal(["defender", "version"], zip.Systeme.Single(s => s.System == "CTX-W002").Daten.Keys.Order());
    }

    [SammlerZipsFact]
    public void Zip_aus_Entra_ID_laesst_sich_lesen()
    {
        var zip = Lies("entra.zip");
        Assert.Equal("EntraId", zip.Modus);
        var mandant = Assert.Single(zip.Systeme);
        Assert.Equal("Mandant", mandant.System);
        Assert.Equal(["entra", "entra-anwendungen", "entra-rollen"], mandant.Bereiche.Keys.Order());
        Assert.Equal(Bereichsstand.Gelesen, mandant.Bereiche["entra"].Status);
        var entra = mandant.Daten["entra"];
        // Leere und einzelne Listen müssen Listen bleiben
        var erste = entra.GetProperty("Richtlinien").EnumerateArray().First();
        Assert.Equal((0, 1), (erste.GetProperty("Bedingungen").GetArrayLength(), erste.GetProperty("Verlangt").GetArrayLength()));
        Assert.Equal(1, entra.GetProperty("Zustimmung").GetArrayLength());
        Assert.Equal(9, mandant.Daten["entra-rollen"].GetProperty("Zuweisungen").GetArrayLength());
    }
}

[Trait("Category", "SammlerEcht")]
public sealed class SammlerEchtTests
{
    [EchtesZipFact]
    public void Zip_eines_echten_Laufs_laesst_sich_lesen()
    {
        using var s = File.OpenRead(EchtesZipFactAttribute.Datei!);
        var zip = SammlerZip.Lesen(s);
        Assert.Equal("Worker", zip.Modus);
        var bereiche = Assert.Single(zip.Systeme).Bereiche;
        Assert.Equal(["absicherung", "anmeldung", "ballast", "defender", "ereignis", "fslogix", "teams-edge", "verbindung", "version", "zertifikate", "zustand"], bereiche.Keys.Order());
        Assert.All(["absicherung", "ballast", "defender", "ereignis", "teams-edge", "verbindung", "version", "zertifikate", "zustand"], b => Assert.NotEqual(Bereichsstand.NichtGelesen, bereiche[b].Status));
    }
}
