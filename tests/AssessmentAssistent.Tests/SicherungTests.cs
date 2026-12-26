using System.Text;
using AssessmentAssistent.Akten;

namespace AssessmentAssistent.Tests;

public sealed class SicherungTests : IDisposable
{
    private readonly TestDatenbank _test = new();
    private readonly Aktenablage _akten;
    private readonly string _ordner;

    public SicherungTests()
    {
        _akten = new(_test.Db);
        _ordner = Path.GetDirectoryName(_test.Db.Datei)!;
    }

    public void Dispose() => _test.Dispose();

    private string[] Sicherungen() => Directory.GetFiles(_ordner, "sicherung-*");

    [Fact]
    public void Sicherung_enthaelt_alle_Akten()
    {
        _akten.Anlegen("Muster AG");
        _test.Db.Sichern("0.2.0");
        _akten.Anlegen("Test AG");
        _test.Db.Sichern("0.2.1");
        var datei = Assert.Single(Sicherungen()); // Es gibt höchstens eine
        Assert.Equal("sicherung-0.2.1.db", Path.GetFileName(datei));
        var kopie = new Datenbank(datei) { IstDemo = true }; // ohne Pool
        Assert.Equal(["Muster AG", "Test AG"], new Aktenablage(kopie).Alle().Select(a => a.Name));
    }

    [Fact]
    public void Kunde_loeschen_entfernt_die_Sicherung()
    {
        var a = _akten.Anlegen("CTX-GEHEIM");
        _test.Db.Sichern("0.2.0");
        _akten.Loeschen(a.Id);
        Assert.Empty(Sicherungen());
        foreach (var datei in Directory.GetFiles(_ordner, "*", SearchOption.AllDirectories))
        {
            using var s = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var r = new StreamReader(s, Encoding.Latin1);
            Assert.DoesNotContain("CTX-GEHEIM", r.ReadToEnd());
        }
    }

    [Fact]
    public void Sicherung_verfaellt_nach_14_Tagen()
    {
        _test.Db.Sichern("0.2.0");
        File.SetLastWriteTimeUtc(Sicherungen().Single(), DateTime.UtcNow.AddDays(-13));
        _test.Db.EntferneAlteSicherung();
        Assert.Single(Sicherungen());
        File.SetLastWriteTimeUtc(Sicherungen().Single(), DateTime.UtcNow.AddDays(-15));
        _test.Db.EntferneAlteSicherung();
        Assert.Empty(Sicherungen());
    }

    [Fact]
    public void Neuere_Datenbank()
    {
        _akten.Anlegen("Muster AG");
        _test.Fuehre("PRAGMA user_version = 2");
        Assert.Contains("neueren Version der App", Assert.Throws<Abgelehnt>(_test.Db.Anlegen).Message);
        Assert.Equal(2, _test.Zahl("PRAGMA user_version"));
        Assert.Single(_akten.Alle());
    }
}
