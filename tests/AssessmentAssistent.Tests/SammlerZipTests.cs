using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Tests.Erfunden;

namespace AssessmentAssistent.Tests;

public sealed class SammlerZipTests
{
    private static ZipBauer Worker() => new ZipBauer()
        .Bereich("CTX-W001", "defender", new { Einstellungen = new { Wert = 1 } })
        .Bereich("CTX-W002", "defender", new { Einstellungen = new { Wert = 0 } }, "teilweise", "Administratorrechte fehlen", "Einstellungen/ExclusionPath");

    private static ZipInhalt Lies(ZipBauer b) => SammlerZip.Lesen(new MemoryStream(b.Bauen()));

    private static string Fehler(byte[] zip, long maxBytes = 500_000_000, int maxDateien = 20_000)
    {
        var e = Assert.Throws<Abgelehnt>(() => SammlerZip.Lesen(new MemoryStream(zip), maxBytes, maxDateien));
        Assert.Equal(400, e.Status);
        return e.Message;
    }

    private static int Wert(SystemDaten s) => s.Daten["defender"].GetProperty("Einstellungen").GetProperty("Wert").GetInt32();

    [Fact]
    public void Gueltiges_ZIP()
    {
        var bytes = Worker().Bauen();
        var z = SammlerZip.Lesen(new MemoryStream(bytes));
        Assert.Equal(("Worker", new DateTime(2026, 12, 26, 9, 0, 0), 14, true), (z.Modus, z.Beginn, z.Tage, z.Administrator));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), z.Sha256);
        Assert.Equal(["CTX-W001", "CTX-W002"], z.Systeme.Select(s => s.System));
        Assert.All(z.Systeme, s => Assert.Equal("Worker", s.Modus));
        Assert.Equal([1, 0], z.Systeme.Select(Wert));
        var stand = z.Systeme[1].Bereiche["defender"];
        Assert.Equal((Bereichsstand.Teilweise, "Administratorrechte fehlen"), (stand.Status, stand.Grund));
        Assert.Equal(["Einstellungen/ExclusionPath"], stand.NichtLesbar);
        Assert.Contains("systeme/CTX-W001/defender.json", z.Dateien.Keys);
        Assert.DoesNotContain("pruefsummen.txt", z.Dateien.Keys);
    }

    [Fact]
    public void Beginn_bleibt_die_Ortszeit_des_Systems() =>
        Assert.Equal(new DateTime(2026, 12, 26, 9, 0, 0), Lies(Worker().Beginn("2026-12-26T09:00:00+05:00")).Beginn);

    [Fact]
    public void Falsche_Pruefsumme() =>
        Assert.Equal("Die Prüfsumme von systeme/CTX-W001/defender.json stimmt nicht. Das ZIP wurde nicht importiert.",
            Fehler(Worker().Verfaelscht("systeme/CTX-W001/defender.json").Bauen()));

    [Fact]
    public void Datei_ohne_Pruefsumme() =>
        Assert.Equal("Für extra.txt fehlt die Prüfsumme. Das ZIP wurde nicht importiert.",
            Fehler(Worker().Datei("extra.txt", "x").OhneSumme("extra.txt").Bauen()));

    [Fact]
    public void Pruefsumme_ohne_Datei() =>
        Assert.Equal("Die Datei weg.json fehlt im ZIP. Das ZIP wurde nicht importiert.", Fehler(Worker().NurSumme("weg.json").Bauen()));

    [Fact]
    public void JSON_mit_BOM() => Assert.Equal(1, Wert(Lies(Worker().MitBom()).Systeme[0]));

    [Fact]
    public void Pfade_mit_Rueckstrich() => Assert.Equal(1, Wert(Lies(Worker().MitRueckstrich()).Systeme[0]));

    /// <summary>Kein Wert des Sammlers ist so lang. Ein einzelner legte sonst Befunde und Berichte lahm.</summary>
    [Theory]
    [InlineData("""{"Name":"Beispiel \ud83d"}""")]
    [InlineData("""{"a\ud83d":1}""")]
    public void Halbes_Zeichen_wird_mit_Datei_genannt(string inhalt) =>
        Assert.Contains("systeme/W1/version.json im ZIP ist nicht lesbar", Assert.Throws<Abgelehnt>(() => Lies(new ZipBauer().Bereich("W1", "version", inhalt))).Message);

    [Fact]
    public void Ganzes_Zeichen_mit_zwei_Haelften_ist_lesbar() => Lies(new ZipBauer().Bereich("W1", "version", """{"Name":"\ud83d\ude00 ü"}"""));

    [Fact]
    public void Ungewoehnlich_langer_Wert_wird_abgelehnt()
    {
        ZipBauer Mit(int laenge) => new ZipBauer().Bereich("CTX-W001", "defender", new { Tief = new[] { new { Text = new string('x', laenge) } } });
        Assert.Single(Lies(Mit(SammlerZip.LaengsterWert)).Systeme);
        Assert.Equal("Die Datei systeme/CTX-W001/defender.json im ZIP enthält einen ungewöhnlich langen Wert. Das ZIP wurde nicht importiert.", Assert.Throws<Abgelehnt>(() => Lies(Mit(SammlerZip.LaengsterWert + 1))).Message);
    }

    [Fact]
    public void Einzelner_Bereich_ohne_Liste()
    {
        // ConvertTo-Json macht unter PowerShell 5.1 aus einer Liste mit einem Eintrag ein einzelnes Objekt.
        var z = Lies(new ZipBauer().Bereich("CTX-W001", "defender", new { Einstellungen = new { Wert = 1 } })
            .Datei("bereiche.json", """{ "System": "CTX-W001", "Bereich": "defender", "Status": "gelesen", "Grund": null, "NichtLesbar": "Einstellungen/X" }"""));
        Assert.Equal(["Einstellungen/X"], Assert.Single(z.Systeme).Bereiche["defender"].NichtLesbar);
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("a/../../x")]
    [InlineData("/x")]
    [InlineData("C:\\x")]
    public void Pfad_nach_aussen(string pfad) =>
        Assert.Equal("Das ZIP enthält einen unzulässigen Pfad. Es wurde nicht importiert.", Fehler(Worker().Datei(pfad, "x").Bauen()));

    [Fact]
    public void Neueres_Format() =>
        Assert.Equal("Dieses ZIP stammt von einem neueren Sammler. Bitte die App aktualisieren.", Fehler(Worker().Format(5).Bauen()));

    private static ZipBauer Zentral() => new ZipBauer().Format(2).Modus("Verwaltungsserver");

    [Fact]
    public void Format_2_nennt_die_Rolle_jedes_Systems()
    {
        var z = Lies(Zentral().Rolle("Worker").Bereich("CTX-W001", "defender", new { }).Bereich("CTX-W002", "defender", new { })
            .Rolle("Server").Bereich("FILES01", "defender", new { }).Rolle("Verwaltungsserver").Bereich("MGMT-01", "ad", new { }));
        Assert.Equal("Verwaltungsserver", z.Modus);
        Assert.Equal([("CTX-W001", "Worker"), ("CTX-W002", "Worker"), ("FILES01", "Server"), ("MGMT-01", "Verwaltungsserver")], z.Systeme.Select(s => (s.System, s.Modus)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Drucker")]
    [InlineData("EntraId")]
    public void Format_2_ohne_bekannte_Rolle(string? rolle) =>
        Assert.Equal("Die Datei bereiche.json im ZIP ist nicht lesbar. Das ZIP wurde nicht importiert.", Fehler(Zentral().Rolle(rolle).Bereich("CTX-W001", "defender", new { }).Bauen()));

    /// <summary>Format 3 stammt vom zentralen Lesen samt dem eigenen Server: Er ist Verwaltungsserver und daneben Server oder Worker.</summary>
    [Theory]
    [InlineData("Server")]
    [InlineData("Worker")]
    public void Format_3_liest_auch_den_eigenen_Server(string rolle)
    {
        var z = Lies(Zentral().Format(3).Rolle(rolle).Bereich("MGMT-01", "defender", new { Wert = 1 }).Rolle("Verwaltungsserver").Bereich("mgmt-01", "ad", new { }));
        Assert.Equal([("MGMT-01", rolle, "defender"), ("MGMT-01", "Verwaltungsserver", "ad")], z.Systeme.OrderBy(s => s.Modus == "Verwaltungsserver").Select(s => (s.System, s.Modus, s.Bereiche.Keys.Single())));
        Assert.All(z.Systeme, s => Assert.Single(s.Daten));
    }

    [Theory]
    [InlineData("Worker", "Server", "version")]
    [InlineData("Verwaltungsserver", "Server", "defender")]
    public void Format_3_mit_unmoeglichen_Rollen(string eine, string andere, string bereich) =>
        Assert.StartsWith("Die Datei bereiche.json", Fehler(Zentral().Format(3).Rolle(eine).Bereich("X", "defender", new { }).Rolle(andere).Bereich("X", bereich, new { }).Bauen()));

    [Fact]
    public void Ein_System_mit_zwei_Rollen() =>
        Assert.StartsWith("Die Datei bereiche.json", Fehler(Zentral().Rolle("Worker").Bereich("X", "defender", new { }).Rolle("Server").Bereich("X", "version", new { }).Bauen()));

    [Fact]
    public void Format_2_nur_vom_Verwaltungsserver() =>
        Assert.StartsWith("Die Datei sammler.json", Fehler(Zentral().Modus("Worker").Rolle("Worker").Bereich("X", "defender", new { }).Bauen()));

    [Fact]
    public void Kein_Sammler_ZIP()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true)) zip.CreateEntry("bild.png");
        Assert.Equal("Das ist kein ZIP des Sammlers.", Fehler(ms.ToArray()));
        Assert.Equal("Das ist kein ZIP des Sammlers.", Fehler(Encoding.UTF8.GetBytes("Nur Text")));
        Assert.Equal("Das ist kein ZIP des Sammlers.", Fehler([]));
    }

    [Theory]
    [InlineData("sammler.json", "{ kaputt")]
    [InlineData("sammler.json", "[]")]
    [InlineData("sammler.json", """{ "Format": 1, "Modus": "Drucker", "Beginn": "2026-12-26T09:00:00", "Administrator": true, "Tage": 14 }""")]
    [InlineData("sammler.json", """{ "Format": 1, "Modus": "Worker", "Administrator": true, "Tage": 14 }""")]
    [InlineData("bereiche.json", """[{ "System": "CTX-W001" }]""")]
    [InlineData("bereiche.json", """[{ "System": "CTX-W001", "Bereich": "defender", "Status": "vielleicht" }]""")]
    [InlineData("bereiche.json", "[]")]
    [InlineData("systeme/CTX-W001/defender.json", "{ kaputt")]
    public void Unlesbare_Angaben_werden_genannt(string pfad, string inhalt) =>
        Assert.Equal($"Die Datei {pfad} im ZIP ist nicht lesbar. Das ZIP wurde nicht importiert.", Fehler(Worker().Datei(pfad, inhalt).Bauen()));

    [Fact]
    public void Zu_gross()
    {
        const string meldung = "Das ZIP ist zu gross. Es wurde nicht importiert.";
        Assert.Equal(meldung, Fehler(Worker().Datei("gross.txt", new string('x', 100_000)).Bauen(), maxBytes: 50_000));
        Assert.Equal(meldung, Fehler(Worker().Bauen(), maxDateien: 3));
        // Eine einzelne Datei hat eine eigene, tiefere Grenze
        Assert.Equal(meldung, Fehler(Worker().Datei("gross.txt", new string('x', SammlerZip.GroessteDatei + 1)).Bauen()));
    }

    [Fact]
    public void Nicht_gelesen_bleibt_sichtbar()
    {
        var s = Assert.Single(Lies(new ZipBauer().Bereich("CTX-W001", "fslogix", null, "nicht gelesen", "FSLogix nicht installiert")).Systeme);
        Assert.Equal(("nicht gelesen", "FSLogix nicht installiert"), (s.Bereiche["fslogix"].Status, s.Bereiche["fslogix"].Grund));
        Assert.Empty(s.Daten);
    }
}
