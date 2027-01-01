using System.Text;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;
using AssessmentAssistent.Weitergabe;

namespace AssessmentAssistent.Tests;

public sealed class ApplikationenTests : IDisposable
{
    private static readonly Regelsatz Satz = new("0.4", [], []);
    private readonly TestDatenbank _test = new();
    private readonly Aktenablage _akten;
    private readonly Importe _importe;

    public ApplikationenTests() => (_akten, _importe) = (new(_test.Db), new(_test.Db));

    public void Dispose() => _test.Dispose();

    private static ZipInhalt Zip(string system, string beginn, params string[] programme) => SammlerZip.Lesen(new MemoryStream(new ZipBauer().Beginn(beginn).Bereich(system, "version", new
    {
        Windows = new { ProductName = "Windows Server 2022", Build = "10.0.20348.1", InstallationType = "Server" }, Office = new { }, Updates = Array.Empty<string>(),
        Programme = programme.Select(p => new { Name = p, Version = "1.0", Hersteller = "Beispiel", Bit32 = false }),
    }).Bauen()));

    private Importergebnis Importiere(long akte, string beginn, params string[] programme) => _importe.Importieren(akte, Zip("CTX-W001", beginn, programme), true);

    private string[] Namen(Datenbank? db = null)
    {
        using var v = (db ?? _test.Db).Oeffnen();
        return [.. v.Lies("SELECT name FROM applikation ORDER BY name", r => r.GetString(0))];
    }

    private string Datei() => Encoding.UTF8.GetString(Directory.GetFiles(Path.GetDirectoryName(_test.Db.Datei)!).SelectMany(d =>
    {
        using var s = new FileStream(d, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var b = new byte[s.Length];
        s.ReadExactly(b);
        return b;
    }).ToArray());

    [Fact]
    public void Import_nennt_nur_was_noch_nie_vorkam()
    {
        var (a, b) = (_akten.Anlegen("Muster AG").Id, _akten.Anlegen("Demo GmbH").Id);
        Assert.Equal(["Beispiel Packer", "Windows"], Importiere(a, "2026-12-01T09:00:00", "Beispiel Packer 1.0").NeueApplikationen);
        Assert.Equal(["Beispiel Scanner"], Importiere(b, "2026-12-02T09:00:00", "Beispiel Packer", "Beispiel Scanner").NeueApplikationen);
        Assert.Equal(["Beispiel Packer", "Beispiel Scanner", "Windows"], Namen());
        Assert.All(new Applikationen(_test.Db).BekanntSeit().Values, t => Assert.InRange(t.DayNumber, DateOnly.FromDateTime(DateTime.Now).DayNumber - 1, DateOnly.FromDateTime(DateTime.Now).DayNumber));
    }

    /// <summary>Die Seite zeigt beide Schreibweisen als eine Zeile, also ist auch nur eine neu.</summary>
    [Fact]
    public void Andere_Schreibweise_eines_bekannten_Produkts_ist_nicht_neu()
    {
        var satz = Satz with { Programme = new([new("PRG-001", "Beispiel Browser", "programm", ["Beispiel Browser*"], [], "Beispiel", "automatisch", null, null, ["example.com"], [])], null, null) };
        var a = _akten.Anlegen("Muster AG").Id;
        Assert.Equal(["Beispiel Browser", "Windows"], _importe.Importieren(a, Zip("CTX-W001", "2026-12-01T09:00:00", "Beispiel Browser", "Beispiel Browser ESR"), false, satz).NeueApplikationen);
        Assert.Equal(["Beispiel Packer"], _importe.Importieren(a, Zip("CTX-W002", "2026-12-02T09:00:00", "Beispiel Browser Plus", "Beispiel Packer"), false, satz).NeueApplikationen);
    }

    [Fact]
    public void Beschaedigte_Daten_verhindern_den_Start_nicht()
    {
        var a = _akten.Anlegen("Muster AG").Id;
        Importiere(a, "2026-12-01T09:00:00", "Beispiel Packer");
        _importe.Importieren(a, Zip("CTX-W002", "2026-12-01T09:00:00", "Beispiel Kaputt"), false);
        using (var v = _test.Db.Oeffnen())
            foreach (var (id, inhalt) in v.Lies("SELECT id, inhalt FROM rohdatei WHERE pfad LIKE '%version%'", r => (r.GetInt64(0), (byte[])r.GetValue(1))))
                v.Fuehre("UPDATE rohdatei SET inhalt=$2 WHERE id=$1", id, Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(inhalt).Replace("Beispiel Kaputt", "Beispiel \\ud800")));
        _test.Fuehre("DROP TABLE applikation; PRAGMA user_version = 15");
        _test.Db.Anlegen();
        Assert.Contains("Beispiel Packer", Namen());
    }

    /// <summary>Zwei Fragen stehen offen, die neuere ist schon beantwortet: Die ältere darf sie nicht still überschreiben.</summary>
    [Fact]
    public void Inzwischen_aelteres_Zip_fragt_nochmals()
    {
        var a = _akten.Anlegen("Muster AG").Id;
        Importiere(a, "2026-12-29T20:00:00", "Beispiel Packer");
        var alt = Zip("CTX-W001", "2026-12-08T20:00:00", "Beispiel Alt");
        Assert.NotNull(Assert.Throws<Abgelehnt>(() => _importe.Importieren(a, alt, true, null, auchAelter: false)).Aelter);
        Assert.Equal(["Beispiel Packer", "Windows"], Namen());
        _importe.Importieren(a, alt, true, null, auchAelter: true);
        Assert.Contains("Beispiel Alt", Namen());
    }

    [Fact]
    public void Haekchen_fuer_zwei_Teile_aendert_beide_oder_keinen()
    {
        var (a, wahl) = (_akten.Anlegen("Muster AG").Id, new Berichtswahl(_test.Db));
        Assert.Throws<Abgelehnt>(() => wahl.Setze(a, "nicht-geprueft,gibt-es-nicht", false));
        Assert.Empty(wahl.Abgewaehlt(a));
        wahl.Setze(a, "nicht-geprueft,neuere-version", false);
        Assert.Equal(["neuere-version", "nicht-geprueft"], wahl.Abgewaehlt(a).Order());
    }

    /// <summary>Steht hier mehr, liesse sich eine Applikation einem Kunden zuordnen.</summary>
    [Fact]
    public void Datenbank_nennt_keinen_Kunden()
    {
        using var v = _test.Db.Oeffnen();
        Assert.Equal(["bekannt_seit", "hersteller", "name", "schluessel"], v.Lies("SELECT name FROM pragma_table_info('applikation') ORDER BY name", r => r.GetString(0)));
        Assert.Empty(v.Lies("SELECT 1 FROM pragma_foreign_key_list('applikation')", r => 0));
    }

    [Fact]
    public void Mit_dem_Kunden_verschwindet_was_nur_er_hatte()
    {
        var (a, b) = (_akten.Anlegen("Muster AG").Id, _akten.Anlegen("Demo GmbH").Id);
        Importiere(a, "2026-12-01T09:00:00", "Beispiel Packer", "MusterAG Auftrag");
        Importiere(b, "2026-12-02T09:00:00", "Beispiel Packer");
        _akten.SetzeStand(b, Aktenstand.Abgeschlossen);
        Assert.Contains("MusterAG Auftrag", Datei());
        _akten.Loeschen(a);
        Assert.Equal(["Beispiel Packer", "Windows"], Namen()); // Auch eine abgeschlossene Akte zählt
        Assert.DoesNotContain("MUSTERAG AUFTRAG", Datei().ToUpperInvariant());
    }

    [Fact]
    public void Entfernter_und_ersetzter_Import_raeumt_auf()
    {
        var a = _akten.Anlegen("Muster AG").Id;
        Importiere(a, "2026-12-01T09:00:00", "Beispiel Packer", "Beispiel Alt");
        Importiere(a, "2026-12-02T09:00:00", "Beispiel Packer", "Beispiel Neu");
        Assert.Equal(["Beispiel Neu", "Beispiel Packer", "Windows"], Namen());
        _importe.Entfernen(a, _importe.Alle(a).Single().Id, Satz);
        Assert.Empty(Namen());
    }

    [Fact]
    public void Gescheiterter_Import_aendert_nichts()
    {
        var a = _akten.Anlegen("Muster AG").Id;
        Importiere(a, "2026-12-01T09:00:00", "Beispiel Packer");
        Assert.Throws<Abgelehnt>(() => _importe.Importieren(a, Zip("CTX-W001", "2026-12-02T09:00:00", "Beispiel Neu"), false));
        Assert.Equal(["Beispiel Packer", "Windows"], Namen());
    }

    [Fact]
    public void Aeltere_Datenbank_holt_beim_Start_nach()
    {
        var a = _akten.Anlegen("Muster AG").Id;
        Importiere(a, "2026-12-01T09:00:00", "Beispiel Packer");
        _test.Fuehre("UPDATE import SET importiert='2026-12-05T12:00:00.0000000Z'; DROP TABLE applikation; PRAGMA user_version = 15");
        _test.Db.Anlegen();
        Assert.Equal(["Beispiel Packer", "Windows"], Namen());
        Assert.All(new Applikationen(_test.Db).BekanntSeit().Values, t => Assert.InRange(t, new(2026, 12, 5), new(2026, 12, 6)));
    }

    [Fact]
    public void Weitergegebene_Akte_nimmt_die_Liste_nicht_mit()
    {
        var a = _akten.Anlegen("Muster AG").Id;
        Importiere(a, "2026-12-01T09:00:00", "Beispiel Packer");
        Importiere(_akten.Anlegen("Demo GmbH").Id, "2026-12-02T09:00:00", "Nur bei Demo");
        using var ziel = new TestDatenbank();
        using (var datei = new Aktenweitergabe(_test.Db).Ausgeben(a, Quellbestand.Passwort).Datei)
        {
            var offen = Path.Combine(Path.GetDirectoryName(ziel.Db.Datei)!, "offen.db");
            using (var z = new FileStream(offen, FileMode.CreateNew)) Aktendatei.Lies(datei, z, Quellbestand.Passwort);
            Assert.Empty(Namen(new Datenbank(offen) { Zwischendatei = true, Journal = "delete" }));
            Assert.DoesNotContain("Nur bei Demo", Encoding.UTF8.GetString(File.ReadAllBytes(offen)));
            datei.Position = 0;
            Assert.Equal(["Beispiel Packer", "Windows"], new Aktenweitergabe(ziel.Db).Einlesen(datei, Quellbestand.Passwort, false).Neu!.NeueApplikationen);
        }
        Assert.Equal(["Beispiel Packer", "Windows"], Namen(ziel.Db));
    }
}
