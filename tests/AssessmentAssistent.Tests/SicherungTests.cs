using System.Text;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Import;
using AssessmentAssistent.Tests.Erfunden;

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
        _test.Fuehre("PRAGMA user_version = 16");
        Assert.Contains("neueren Version der App", Assert.Throws<Abgelehnt>(_test.Db.Anlegen).Message);
        Assert.Equal(16, _test.Zahl("PRAGMA user_version"));
        Assert.Single(_akten.Alle());
    }

    /// <summary>So sah die Datei vor den KI-Hinweisen aus.</summary>
    private void SetzeStand1()
    {
        _akten.Anlegen("Muster AG");
        _test.Fuehre($"ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemOhneRolle} ALTER TABLE bewertung DROP COLUMN listen; ALTER TABLE bewertung DROP COLUMN grenzwerte; DROP TABLE nicht_im_bericht; DROP TABLE bericht; DROP TABLE ki_hinweis; ALTER TABLE akte DROP COLUMN ki_erlaubt; PRAGMA user_version = 1");
    }

    [Fact]
    public void Datenbank_mit_Stand_1_wird_gehoben()
    {
        SetzeStand1();
        _test.Db.Anlegen();
        _test.Db.Anlegen(); // Ein zweiter Start ändert nichts mehr
        Assert.Equal(15, _test.Zahl("PRAGMA user_version"));
        Assert.Equal(("Muster AG", false), (_akten.Alle().Single().Name, _akten.Alle().Single().KiErlaubt));
        Assert.Contains("ki_hinweis", _test.Tabellen());
    }

    [Fact]
    public void Datenbank_mit_Stand_2_wird_ergaenzt()
    {
        _akten.Anlegen("Muster AG");
        _test.Fuehre($"ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemOhneRolle} ALTER TABLE bewertung DROP COLUMN listen; ALTER TABLE bewertung DROP COLUMN grenzwerte; DROP TABLE nicht_im_bericht; DROP TABLE bericht; UPDATE akte SET ki_erlaubt = 1; PRAGMA user_version = 2");
        _test.Db.Anlegen();
        Assert.Equal(15, _test.Zahl("PRAGMA user_version"));
        Assert.True(_akten.Alle().Single().KiErlaubt);
        Assert.Contains("bericht", _test.Tabellen());
    }

    [Fact]
    public void Datenbank_mit_Stand_3_wird_ergaenzt()
    {
        _akten.Anlegen("Muster AG");
        _test.Fuehre($"ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemOhneRolle} ALTER TABLE bewertung DROP COLUMN listen; ALTER TABLE bewertung DROP COLUMN grenzwerte; DROP TABLE nicht_im_bericht; PRAGMA user_version = 3");
        _test.Db.Anlegen();
        Assert.Equal(15, _test.Zahl("PRAGMA user_version"));
        Assert.Contains("nicht_im_bericht", _test.Tabellen());
        Assert.Single(_akten.Alle());
    }

    /// <summary>Bis Stand 8 gab es ein System je Import nur einmal. Beim Umbau darf nichts verloren gehen, was an ihm hängt.</summary>
    [Fact]
    public void Datenbank_mit_Stand_8_wird_umgebaut()
    {
        var id = _akten.Anlegen("Muster AG").Id;
        var importe = new Importe(_test.Db);
        ZipBauer Zip() => new ZipBauer().Format(2).Modus("Verwaltungsserver").Rolle("Worker").Bereich("CTX-W001", "defender", new { Wert = 1 }).Rolle("Verwaltungsserver").Bereich("MGMT-01", "ad", new { Wert = 2 });
        importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(Zip().Bauen())), false);
        string Stand() => System.Text.Json.JsonSerializer.Serialize(importe.Daten(id));
        var vorher = Stand();
        _test.Fuehre($"{TestDatenbank.SystemMitRolle} PRAGMA user_version = 8");
        _test.Db.Anlegen();
        Assert.Equal((15, 0), (_test.Zahl("PRAGMA user_version"), _test.Zahl("SELECT COUNT(*) FROM pragma_foreign_key_check")));
        Assert.Equal(vorher, Stand());
        importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(Zip().Format(3).Rolle("Server").Bereich("MGMT-01", "version", new { }).Bauen())), true);
        Assert.Equal(["Worker", "Server", "Verwaltungsserver"], importe.Daten(id).Select(s => s.Modus));
        Assert.Equal(3, _test.Zahl("SELECT COUNT(*) FROM bereich")); // Das ersetzte ZIP ist ganz weg, der Bezug wirkt weiter
    }

    /// <summary>Vor der Liste der Übertragungen gingen schon Hinweise an die KI. Was davon gespeichert ist, steht danach darin.</summary>
    [Fact]
    public void Datenbank_mit_Stand_9_uebernimmt_vorhandene_Hinweise()
    {
        var (id, ohne) = (_akten.Anlegen("Muster AG").Id, _akten.Anlegen("Test AG").Id);
        var importe = new Importe(_test.Db);
        importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(new ZipBauer().Bereich("CTX-W001", "defender", new { }).Bauen())), false);
        importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(new ZipBauer().Modus("Verwaltungsserver").Bereich("MGMT-01", "ad", new { }).Bauen())), false);
        _test.Fuehre($"{TestDatenbank.OhneKiAnalyse} INSERT INTO ki_hinweis(akte_id, quelle, ereignis_id, ursache, empfehlung, modell, am) VALUES({id}, 'Beispiel-Dienst', 7, 'U', 'E', 'Claude Opus 5.6', '2026-12-26T09:00:00.0000000Z'); PRAGMA user_version = 9");
        _test.Db.Anlegen();
        _test.Db.Anlegen();
        var u = Assert.Single(new KiUebertragungen(_test.Db).Alle(id));
        Assert.Equal(("Hinweis", "beantwortet", "Claude Opus 5.6", new DateTime(2026, 12, 26, 9, 0, 0, DateTimeKind.Utc)), (u.Funktion, u.Ergebnis, u.Modell, u.Am));
        Assert.EndsWith("Quelle: Beispiel-Dienst\nID: 7", u.Inhalt);
        Assert.Empty(new KiUebertragungen(_test.Db).Alle(ohne));
        Assert.False(_akten.Hole(id).KiAnalyseErlaubt);
        Assert.Equal(1, _test.Zahl("SELECT COUNT(*) FROM ki_uebertragung_import")); // Nur der Worker
        importe.Entfernen(id, importe.Alle(id)[0].Id, DemoRegeln());
        Assert.Null(new KiUebertragungen(_test.Db).Alle(id).Single().Inhalt);
    }

    private static Regeln.Regelsatz DemoRegeln() => Demo.DemoDaten.Regeln();

    /// <summary>Systeme von früher nennen keine Rolle. Für sie gilt der Modus des Imports.</summary>
    [Fact]
    public void Datenbank_mit_Stand_6_wird_ergaenzt()
    {
        var id = _akten.Anlegen("Muster AG").Id;
        var importe = new Importe(_test.Db);
        importe.Importieren(id, SammlerZip.Lesen(new MemoryStream(new ZipBauer().Bereich("CTX-W001", "defender", new { }).Bauen())), false);
        _test.Fuehre($"ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemOhneRolle} PRAGMA user_version = 6");
        _test.Db.Anlegen();
        Assert.Equal(15, _test.Zahl("PRAGMA user_version"));
        Assert.Equal(("CTX-W001", "Worker"), (importe.Daten(id).Single().System, importe.Daten(id).Single().Modus));
        Assert.Equal("Worker", importe.Alle(id).Single().Systeme.Single().Rolle);
    }

    /// <summary>Bewertungen von früher nennen keine Listen. Für sie gelten die mitgelieferten.</summary>
    [Fact]
    public void Datenbank_mit_Stand_5_wird_ergaenzt()
    {
        var id = _akten.Anlegen("Muster AG").Id;
        _test.Fuehre($"ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemOhneRolle} ALTER TABLE bewertung DROP COLUMN listen; PRAGMA user_version = 5");
        _test.Fuehre($"INSERT INTO bewertung(akte_id, am, regelstand, regeln_sha256, schwellen) VALUES({id}, '2026-12-26T09:00:00Z', '0.5', 'x', '{{}}')");
        _test.Db.Anlegen();
        Assert.Equal(15, _test.Zahl("PRAGMA user_version"));
        Assert.Null(new Bewertungen(_test.Db).Aktuelle(id)!.Listen);
    }

    /// <summary>Bewertungen von früher nennen keine Schwellen für Auswertungen. Für sie gelten die Einstellungen.</summary>
    [Fact]
    public void Datenbank_mit_Stand_4_wird_ergaenzt()
    {
        var id = _akten.Anlegen("Muster AG").Id;
        _test.Fuehre($"ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemOhneRolle} ALTER TABLE bewertung DROP COLUMN listen; ALTER TABLE bewertung DROP COLUMN grenzwerte; PRAGMA user_version = 4");
        _test.Fuehre($"INSERT INTO bewertung(akte_id, am, regelstand, regeln_sha256, schwellen) VALUES({id}, '2026-12-26T09:00:00Z', '0.5', 'x', '{{}}')");
        _test.Db.Anlegen();
        Assert.Equal(15, _test.Zahl("PRAGMA user_version"));
        Assert.Null(new Bewertungen(_test.Db).Aktuelle(id)!.Grenzwerte);
        new Einstellungen(_test.Db).SpeichereGrenzwerte(new(SupportTage: 100));
        Assert.Equal(100, new Einstellungen(_test.Db).Grenzwerte(id).SupportTage);
    }

    /// <summary>Bewertungen von früher haben die Programme nicht geprüft. Das bleibt sichtbar.</summary>
    [Fact]
    public void Datenbank_mit_Stand_7_wird_ergaenzt()
    {
        var id = _akten.Anlegen("Muster AG").Id;
        _test.Fuehre($"ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemMitRolle} PRAGMA user_version = 7");
        _test.Fuehre($"INSERT INTO bewertung(akte_id, am, regelstand, regeln_sha256, schwellen, grenzwerte) VALUES({id}, '2026-12-26T09:00:00Z', '0.5', 'x', '{{}}', '{{\"SupportTage\":100}}')");
        _test.Db.Anlegen();
        Assert.Equal(15, _test.Zahl("PRAGMA user_version"));
        var b = new Bewertungen(_test.Db).Aktuelle(id)!;
        Assert.Null(b.Programme);
        Assert.Equal((100, 14, 7), (b.Grenzwerte!.SupportTage, b.Grenzwerte.LueckenTage, b.Grenzwerte.ListeTage));
    }

    [Fact]
    public void Abgebrochenes_Heben_laesst_Stand_1()
    {
        SetzeStand1();
        _test.Fuehre("CREATE INDEX ki_hinweis ON akte(name)"); // Der Name ist besetzt, die neue Tabelle scheitert
        Assert.Contains("ki_hinweis", Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(_test.Db.Anlegen).Message);
        Assert.Equal(1, _test.Zahl("PRAGMA user_version"));
        Assert.Equal(0, _test.Zahl("SELECT COUNT(*) FROM pragma_table_info('akte') WHERE name='ki_erlaubt'"));
        Assert.Equal(1, _test.Zahl("SELECT COUNT(*) FROM akte"));
    }
}
