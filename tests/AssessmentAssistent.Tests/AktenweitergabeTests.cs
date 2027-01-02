using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Demo;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Weitergabe;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Tests;

/// <summary>Eine App mit den vier erfundenen Kunden. Muster AG hat in jeder Tabelle mindestens eine Zeile. Alle Tests lesen daraus nur.</summary>
public sealed class Quellbestand : IDisposable
{
    public const string Passwort = "k7Rm-Wq4x-T9ph-Zc2v";
    public static readonly Listen Mitgeliefert = Listen.Laden(Path.Combine(Start.Programm.Ordner, "listen"));

    public Quellbestand()
    {
        DemoDaten.Fuellen(Test.Db);
        Id = Nummer(Test.Db, "Muster AG");
        var b = new Bearbeitungen(Test.Db);
        b.Speichern(Id, "DEF-003", "Eigener Titel", null, "Eigene Massnahme");
        b.Waehlen(Id, [.. b.Befunde(Id).Where(x => x.Offen).Take(3).Select(x => x.Ergebnis.Regel.Id)]);
        new Berichtswahl(Test.Db).Setze(Id, Berichtswahl.Ballast, false);
        new Einstellungen(Test.Db).Speichern(new(7, 77));
        Analysiere();
        new Behebungen(Test.Db).Setze(Id, Regel, "erster-schritt", true);
        // Was eine Kontrolle ersetzt hat
        Test.Fuehre($"INSERT INTO bereich_vorher SELECT s.id, 'zustand', 'gelesen', '', '[]', x'7b7d' FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id={Id} LIMIT 1");
        foreach (var art in Enum.GetValues<Berichtsart>()) Berichte(Test.Db).Erstelle(Id, art, "pdf");
        Datei = Ausgeben(Test.Db, Id);
        var kopie = Path.Combine(Path.GetDirectoryName(Test.Db.Datei)!, "kopie.db");
        using (var v = Test.Db.Oeffnen()) v.Fuehre("VACUUM INTO $1", kopie);
        VierKunden = File.ReadAllBytes(kopie);
        File.Delete(kopie);
    }

    /// <summary>Eine Analyse mit Nachfrage, erfunden.</summary>
    private void Analysiere()
    {
        var ki = new KiAnalysen(Test.Db, DemoDaten.Regeln(), new(new Dictionary<string, string>()), new ErfundeneKi(), new(), new SchluesselImSpeicher { Wert = NachgestellteKi.Schluessel });
        new KiZustimmungen(Test.Db).Setze(Id, new Aktenablage(Test.Db).Hole(Id).KiErlaubt, true);
        ki.Analysiere(Id, Regel, new HashSet<string>(), ki.Vorschau(Id, Regel, new HashSet<string>()).Pruefsumme, ki.Hole(Id, Regel)?.Id).GetAwaiter().GetResult();
        var nr = ki.Hole(Id, Regel)!.Id;
        ki.Frage(Id, nr, "Warum?", ki.Fragevorschau(Id, nr, "Warum?").Pruefsumme).GetAwaiter().GetResult();
        ki.Uebernehmen(Id, nr, true);
    }

    internal sealed class ErfundeneKi : IKiDienst
    {
        public Task<KiAntwort> Frage(EreignisId ereignis, CancellationToken ct) => throw new NotSupportedException();
        public Task<Analyseantwort> Analysiere(IReadOnlyList<Angabe> angaben, CancellationToken ct) => Task.FromResult(new Analyseantwort(new([new("Erfunden auf Worker 1", [new("Beleg", [1])], [], "Prüfen", "Bedeutung")], ["Mehr"]), "Claude Opus 5.6"));
        public Task<Frageantwort> Frage(IReadOnlyList<Angabe> angaben, Analyse analyse, IReadOnlyList<Fragerunde> verlauf, string frage, CancellationToken ct) => Task.FromResult(new Frageantwort("Darum.", [1], "Claude Opus 5.6"));
    }

    public const string Regel = "DEMO-EVT-001";

    /// <summary>Der ganze Bestand als Datei. Ihn für jeden Test neu zu bewerten, dauert zu lange.</summary>
    public byte[] VierKunden { get; }

    public TestDatenbank Test { get; } = new();
    public long Id { get; }
    public byte[] Datei { get; }

    public void Dispose() => Test.Dispose();

    public static long Nummer(Datenbank db, string name) => new Aktenablage(db).Alle().Single(a => a.Name == name).Id;
    public static Berichtssammler Sammler(Datenbank db) => new(db, new KiHinweise(db, DemoDaten.Regeln(), null!, new(), null!), Mitgeliefert);
    public static Berichtsliste Berichte(Datenbank db) => new(db, Sammler(db));

    public static byte[] Ausgeben(Datenbank db, long id)
    {
        using var strom = new Aktenweitergabe(db).Ausgeben(id, Passwort).Datei;
        using var ms = new MemoryStream();
        strom.CopyTo(ms);
        return ms.ToArray();
    }
}

public sealed class AktenweitergabeTests(Quellbestand quelle) : IClassFixture<Quellbestand>, IDisposable
{
    private const string Passwort = Quellbestand.Passwort, Unlesbar = "Die Datei enthält keine lesbare Akte.";

    /// <summary>In der Reihenfolge, in der sie voneinander abhängen, mit dem Weg zur Akte.</summary>
    private static readonly Dictionary<string, string> ZurAkte = new()
    {
        ["akte"] = "id=$1", ["import"] = "akte_id=$1", ["system"] = "import_id IN (SELECT id FROM import WHERE akte_id=$1)",
        ["bereich"] = "system_id IN (SELECT s.id FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1)", ["abend"] = "import_id IN (SELECT id FROM import WHERE akte_id=$1)", ["rohdatei"] = "import_id IN (SELECT id FROM import WHERE akte_id=$1)",
        ["bewertung"] = "akte_id=$1", ["ergebnis"] = "bewertung_id IN (SELECT id FROM bewertung WHERE akte_id=$1)", ["bearbeitung"] = "akte_id=$1", ["auswahl"] = "akte_id=$1",
        ["ki_hinweis"] = "akte_id=$1", ["bericht"] = "akte_id=$1", ["nicht_im_bericht"] = "akte_id=$1",
        ["ki_uebertragung"] = "akte_id=$1", ["ki_uebertragung_import"] = "import_id IN (SELECT id FROM import WHERE akte_id=$1)", ["ki_analyse"] = "akte_id=$1", ["ki_frage"] = "ki_analyse_id IN (SELECT id FROM ki_analyse WHERE akte_id=$1)",
        ["behebung"] = "akte_id=$1", ["behebung_schritt"] = "akte_id=$1", ["behebung_vorher"] = "akte_id=$1",
        ["bereich_vorher"] = "system_id IN (SELECT s.id FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1)",
    };

    private readonly TestDatenbank _ziel = new();
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-akte-").FullName;

    public void Dispose()
    {
        _ziel.Dispose();
        Directory.Delete(_ordner, recursive: true);
    }

    private void FuelleZiel()
    {
        TestDatenbank.SchliesseVerbindungen(_ziel.Db);
        foreach (var endung in new[] { "-wal", "-shm" }) File.Delete(_ziel.Db.Datei + endung);
        File.WriteAllBytes(_ziel.Db.Datei, quelle.VierKunden);
    }

    private static string Ordner(TestDatenbank t) => Path.GetDirectoryName(t.Db.Datei)!;
    private static string[] Reste(TestDatenbank t) => [.. Directory.GetFiles(Ordner(t)).Select(d => Path.GetFileName(d)!).Where(d => !d.StartsWith("akten.db", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
    private static long Anzahl(Datenbank db, string tabelle, long id) => db.Lesen(v => v.Lies($"SELECT COUNT(*) FROM {tabelle} WHERE {ZurAkte[tabelle]}", r => r.GetInt64(0), id).Single());

    private (Eingelesen? Neu, Vorhanden? Schon) Lies(byte[] datei, bool ersetzen = false, string passwort = Passwort) => new Aktenweitergabe(_ziel.Db).Einlesen(new MemoryStream(datei), passwort, ersetzen);
    private string Meldung(byte[] datei, bool ersetzen = false)
    {
        var e = Assert.Throws<Abgelehnt>(() => Lies(datei, ersetzen));
        Assert.Equal(400, e.Status);
        return e.Message;
    }

    private Datenbank Entschluesselt()
    {
        var datei = Path.Combine(_ordner, "offen.db");
        using (var s = File.Create(datei)) Aktendatei.Lies(new MemoryStream(quelle.Datei), s, Passwort);
        return new Datenbank(datei) { Zwischendatei = true, Journal = "delete" };
    }

    /// <summary>Eine Datei, wie sie eine andere App oder jemand mit Absicht erzeugt haben könnte.</summary>
    private byte[] Praepariert(string sql)
    {
        var db = new Datenbank(Entschluesselt().Datei) { Journal = "delete", IstDemo = true }; // Wer eine Datei fälscht, hält sich an keine Sperre
        using (var v = db.Oeffnen()) v.Fuehre("PRAGMA foreign_keys=OFF; PRAGMA writable_schema=ON; " + sql);
        using var ziel = new MemoryStream();
        using var s = File.OpenRead(db.Datei);
        Aktendatei.Schreibe(s, ziel, Passwort);
        return ziel.ToArray();
    }

    private static string Inhalt(Datenbank db, long id)
    {
        // Alles, was die App zu einer Akte zeigt, ohne die Nummern
        var sammler = Quellbestand.Sammler(db);
        var text = JsonSerializer.Serialize(new
        {
            Akte = new Aktenablage(db).Hole(id) with { Id = 0 }, Befunde = new Bearbeitungen(db).Befunde(id), Gewaehlt = new Bearbeitungen(db).Gewaehlt(id), Bewertung = new Bewertungen(db).Aktuelle(id)! with { Id = 0 },
            Daten = new Importe(db).Daten(id), Importe = new Importe(db).Alle(id).Select(i => i with { Id = 0 }), Abgewaehlt = new Berichtswahl(db).Abgewaehlt(id),
            Ki = db.Lesen(v => v.Lies("SELECT quelle, ereignis_id, ursache, empfehlung, modell, am, uebernommen FROM ki_hinweis WHERE akte_id=$1 ORDER BY id", r => string.Join("|", Enumerable.Range(0, 7).Select(r.GetValue)), id)),
            Uebertragen = new KiUebertragungen(db).Alle(id).Select(u => u with { Id = 0 }), Analyse = db.Lesen(v => KiAnalysen.Alle(v, id)).Select(a => a with { Id = 0 }),
            Behebungen = new Behebungen(db).Alle(id).OrderBy(b => b.Key),
            Voll = sammler.Sammle(id, Berichtsart.Voll),
        });
        return text;
    }

    [Fact]
    public void Datei_enthaelt_genau_eine_Akte_und_alle_ihre_Zeilen()
    {
        var db = Entschluesselt();
        var id = Quellbestand.Nummer(db, "Muster AG");
        Assert.Single(new Aktenablage(db).Alle());
        Assert.All(ZurAkte.Keys, t =>
        {
            Assert.True(Anzahl(quelle.Test.Db, t, quelle.Id) > 0, $"Der Test braucht Zeilen in {t}");
            Assert.Equal(Anzahl(quelle.Test.Db, t, quelle.Id), Anzahl(db, t, id));
        });
    }

    [Fact]
    public void Jede_Tabelle_mit_Kundendaten_ist_beruecksichtigt() =>
        Assert.Equal(_ziel.Tabellen().Except(["einstellung", "applikation"]).Order(), ZurAkte.Keys.Order());

    [Fact]
    public void Weder_Namen_anderer_Kunden_noch_Einstellungen_stehen_darin()
    {
        var db = Entschluesselt();
        var text = Encoding.UTF8.GetString(File.ReadAllBytes(db.Datei));
        Assert.Contains("Muster AG", text);
        Assert.All(["Test AG", "Beispiel AG", "Demo GmbH", "schwellen\"", "bereinigen_offen"], w => Assert.DoesNotContain(w, text));
        Assert.Equal(["app_version", "ausgegeben_am"], db.Lesen(v => v.Lies("SELECT schluessel FROM einstellung ORDER BY 1", r => r.GetString(0))));
        Assert.DoesNotContain("Muster AG", Encoding.UTF8.GetString(quelle.Datei));
    }

    [Fact]
    public void Nach_dem_Ausgeben_und_nach_einem_Fehler_bleibt_keine_Zwischendatei()
    {
        var (datei, name) = new Aktenweitergabe(quelle.Test.Db).Ausgeben(quelle.Id, Passwort);
        Assert.Matches(@"^Muster AG - Akte - \d{4}-\d\d-\d\d\.akte$", name);
        datei.Dispose();
        Assert.Empty(Reste(quelle.Test));
        Assert.Equal(400, Assert.Throws<Abgelehnt>(() => new Aktenweitergabe(quelle.Test.Db).Ausgeben(quelle.Id, "zu kurz")).Status);
        Assert.Empty(Reste(quelle.Test));
    }

    [Fact]
    public void Start_entfernt_Reste_und_laesst_akten_db_stehen()
    {
        foreach (var rest in new[] { "weitergabe-1.db", "weitergabe-1.db-wal", "weitergabe-1.db-shm", "weitergabe-1.db-journal", "weitergabe-2.akte", "app.log" }) File.WriteAllText(Path.Combine(Ordner(_ziel), rest), "x");
        Aktenweitergabe.EntferneReste(Ordner(_ziel));
        Assert.Equal(["app.log"], Reste(_ziel));
        Assert.True(File.Exists(_ziel.Db.Datei));
    }

    [Fact]
    public void Unbekannte_Akte_ergibt_404()
    {
        Assert.Equal(404, Assert.Throws<Abgelehnt>(() => new Aktenweitergabe(_ziel.Db).Ausgeben(99, Passwort)).Status);
        Assert.Empty(Reste(_ziel));
    }

    [Fact]
    public void Zweite_App_zeigt_dieselbe_Akte()
    {
        new Aktenablage(_ziel.Db).Anlegen("Schon da"); // andere Nummern als in der Quelle
        var neu = Lies(quelle.Datei).Neu!;
        Assert.Equal("Muster AG", neu.Kunde);
        Assert.Equal(Inhalt(quelle.Test.Db, quelle.Id), Inhalt(_ziel.Db, neu.AkteId));
        Assert.All(ZurAkte.Keys, t => Assert.Equal(Anzahl(quelle.Test.Db, t, quelle.Id), Anzahl(_ziel.Db, t, neu.AkteId)));
        // Die eigenen Einstellungen bleiben
        Assert.Equal(new(MindestensTage: 7), new Einstellungen(_ziel.Db).Lesen());
    }

    [Fact]
    public void Berichte_haben_dieselbe_Pruefsumme_und_gelten_nicht_als_geaendert()
    {
        var id = Lies(quelle.Datei).Neu!.AkteId;
        foreach (var art in Enum.GetValues<Berichtsart>())
        {
            Assert.Equal(Quellbestand.Sammler(quelle.Test.Db).Sammle(quelle.Id, art).Pruefsumme(), Quellbestand.Sammler(_ziel.Db).Sammle(id, art).Pruefsumme());
            Assert.False(Quellbestand.Berichte(_ziel.Db).Stand(id, art).Letzter!.Geaendert);
        }
    }

    [Fact]
    public void Andere_Kunden_mit_gleichen_Nummern_bleiben_unveraendert()
    {
        FuelleZiel();
        string[] andere = ["Test AG", "Demo GmbH"];
        string[] Stand() => [.. andere.Select(n => Inhalt(_ziel.Db, Quellbestand.Nummer(_ziel.Db, n)))];
        var vorher = Stand();
        Assert.NotNull(Lies(quelle.Datei, ersetzen: true).Neu);
        Assert.Equal(vorher, Stand());
        Assert.Equal(5, new Aktenablage(_ziel.Db).Alle().Count);
    }

    [Fact]
    public void Vorhandener_Kunde_wird_ohne_Zustimmung_nicht_angetastet()
    {
        var id = new Aktenablage(_ziel.Db).Anlegen("MUSTER ag").Id;
        var (neu, schon) = Lies(quelle.Datei);
        Assert.Null(neu);
        Assert.Equal(("MUSTER ag", new Aktenvergleich(Aktenstand.ImportOffen, null, 0)), (schon!.Kunde, schon.Hier));
        Assert.Equal((Aktenstand.BerichtBereit, new Aktenablage(quelle.Test.Db).Hole(quelle.Id).DatenVom), (schon.Datei.Stand, schon.Datei.DatenVom));
        Assert.True(schon.Datei.Systeme >= 5);
        Assert.Equal(DateTime.UtcNow, schon.AusgegebenAm, TimeSpan.FromMinutes(5));
        Assert.Equal((id, "MUSTER ag"), (new Aktenablage(_ziel.Db).Alle().Single().Id, new Aktenablage(_ziel.Db).Alle().Single().Name));
    }

    [Fact]
    public void Ersetzen_entfernt_alles_Alte_auch_aus_Datei_und_Sicherung()
    {
        var akten = new Aktenablage(_ziel.Db);
        var alt = akten.Anlegen("Muster AG").Id;
        _ziel.Fuehre($"INSERT INTO bearbeitung(akte_id, regel_id, titel) VALUES({alt}, 'DEF-001', 'ALTWERT')");
        akten.SetzeStand(alt, Aktenstand.Abgeschlossen);
        _ziel.Db.Sichern("0.1.0");
        var neu = Lies(quelle.Datei, ersetzen: true).Neu!;
        Assert.Equal(neu.AkteId, Assert.Single(akten.Alle()).Id);
        TestDatenbank.SchliesseVerbindungen(_ziel.Db);
        Assert.Empty(Reste(_ziel));
        Assert.All(Directory.GetFiles(Ordner(_ziel)), d => Assert.DoesNotContain("ALTWERT", Encoding.UTF8.GetString(File.ReadAllBytes(d))));
    }

    [Fact]
    public void Fehler_mitten_im_Ersetzen_laesst_die_bisherige_Akte_ganz()
    {
        FuelleZiel();
        var id = Quellbestand.Nummer(_ziel.Db, "Muster AG");
        var vorher = Inhalt(_ziel.Db, id);
        _ziel.Fuehre("CREATE TRIGGER stopp BEFORE INSERT ON bericht BEGIN SELECT RAISE(ABORT, 'erfunden'); END");
        Assert.Throws<SqliteException>(() => Lies(quelle.Datei, ersetzen: true));
        Assert.Equal(vorher, Inhalt(_ziel.Db, id));
        Assert.Empty(Reste(_ziel));
    }

    [Fact]
    public void Datei_von_Schemastand_4_wird_umgestellt()
    {
        var id = Lies(Praepariert($"ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemOhneRolle} ALTER TABLE bewertung DROP COLUMN listen; ALTER TABLE bewertung DROP COLUMN grenzwerte; DROP TABLE nicht_im_bericht; PRAGMA user_version=4")).Neu!.AkteId;
        Assert.Equal((null, null), (new Bewertungen(_ziel.Db).Aktuelle(id)!.Grenzwerte, new Bewertungen(_ziel.Db).Aktuelle(id)!.Listen));
        Assert.Equal(new Bearbeitungen(quelle.Test.Db).Befunde(quelle.Id).Count, new Bearbeitungen(_ziel.Db).Befunde(id).Count);
    }

    [Fact]
    public void Datei_von_Schemastand_9_hat_noch_keine_Analyse()
    {
        var id = Lies(Praepariert($"{TestDatenbank.OhneKiAnalyse} PRAGMA user_version=9")).Neu!.AkteId;
        Assert.False(new Aktenablage(_ziel.Db).Hole(id).KiAnalyseErlaubt);
        Assert.Empty(_ziel.Db.Lesen(v => KiAnalysen.Alle(v, id)));
        Assert.All(new KiUebertragungen(_ziel.Db).Alle(id), u => Assert.Equal("Hinweis", u.Funktion));
    }

    [Fact]
    public void Datei_von_Schemastand_6_ergibt_dieselben_Befunde()
    {
        var id = Lies(Praepariert($"""
            DELETE FROM bereich WHERE system_id IN (SELECT id FROM system WHERE rolle='Server'); DELETE FROM rohdatei WHERE system_id IN (SELECT id FROM system WHERE rolle='Server');
            DELETE FROM system WHERE rolle='Server'; ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemOhneRolle} PRAGMA user_version=6
            """)).Neu!.AkteId; // Gewöhnliche Server gab es damals noch nicht
        var ohneServer = new Importe(quelle.Test.Db).Daten(quelle.Id).Where(s => s.Modus != "Server").ToArray();
        new Bewertungen(_ziel.Db).Bewerten(id, DemoDaten.Regeln());
        Assert.Equal(JsonSerializer.Serialize(Bewerter.Bewerte(DemoDaten.Regeln(), ohneServer, new())), JsonSerializer.Serialize(new Bewertungen(_ziel.Db).Aktuelle(id)!.Ergebnisse.Where(e => e.Regel.Programm is null)));
    }

    [Fact]
    public void Datei_von_Schemastand_7_ergibt_dieselben_Befunde()
    {
        var id = Lies(Praepariert($"DELETE FROM auswahl; DELETE FROM ergebnis WHERE regel_id LIKE 'PRG-%'; ALTER TABLE bewertung DROP COLUMN programme; {TestDatenbank.SystemMitRolle} PRAGMA user_version=7")).Neu!.AkteId;
        static string[] Texte(Datenbank db, long id) => [.. new Bearbeitungen(db).Befunde(id).Where(b => b.Ergebnis.Regel.Programm is null).Select(b => JsonSerializer.Serialize(b))];
        Assert.Equal(Texte(quelle.Test.Db, quelle.Id), Texte(_ziel.Db, id));
        Assert.Null(new Bewertungen(_ziel.Db).Aktuelle(id)!.Programme);
    }

    [Fact]
    public void Datei_traegt_die_Ergebnisse_zu_Programmen_nicht_die_ganze_Liste()
    {
        var id = Lies(quelle.Datei).Neu!.AkteId;
        Assert.NotNull(new Bewertungen(_ziel.Db).Aktuelle(id)!.Programme!.ListeVom);
        Assert.Contains(new Bearbeitungen(_ziel.Db).Befunde(id), b => b.Ergebnis.Luecken is { Count: > 0 });
        // Diese Lücke betrifft keine gelesene Version
        Assert.Contains("CVE-0000-9999", File.ReadAllText(Path.Combine(Start.Programm.Ordner, "demo", "sicherheitsliste.json")));
        Assert.DoesNotContain("CVE-0000-9999", Encoding.UTF8.GetString(File.ReadAllBytes(Entschluesselt().Datei)));
    }

    [Fact]
    public void Datei_einer_neueren_App_wird_abgelehnt() =>
        Assert.Equal("Diese Datei stammt aus einer neueren Version der App. Bitte zuerst die App aktualisieren.", Meldung(Praepariert("PRAGMA user_version=99")));

    [Theory]
    [InlineData("CREATE TRIGGER t AFTER INSERT ON akte BEGIN DELETE FROM import; END")]
    [InlineData("ALTER TABLE bericht RENAME TO b2; CREATE VIEW bericht AS SELECT * FROM b2")]
    [InlineData("CREATE VIRTUAL TABLE v USING fts5(x)")]
    [InlineData("INSERT INTO akte(name, name_schluessel, stand, erstellt) VALUES('Zwei AG', 'ZWEI AG', 'ImportOffen', '2026-12-26T09:00:00Z')")]
    [InlineData("DELETE FROM akte")]
    [InlineData("UPDATE akte SET name=' '")]
    [InlineData("UPDATE akte SET name=' Muster AG'")]
    [InlineData("UPDATE akte SET name=printf('%201s', 'x')")]
    [InlineData("UPDATE akte SET stand='Fertig'")]
    [InlineData("UPDATE akte SET stand='7'")]
    [InlineData("UPDATE akte SET erstellt='gestern'")]
    [InlineData("UPDATE akte SET ki_erlaubt='ja'")]
    [InlineData("UPDATE behebung SET begonnen='x'")]
    [InlineData("UPDATE behebung_schritt SET am='x'")]
    [InlineData("UPDATE behebung_schritt SET schritt='<b>'")]
    [InlineData("UPDATE behebung_schritt SET schritt=printf('%081d', 0)")]
    [InlineData("UPDATE behebung_schritt SET regel_id='XXX'")]
    [InlineData("UPDATE behebung_schritt SET behebt=2")]
    [InlineData("UPDATE behebung_schritt SET weg='Fremd'")]
    [InlineData("UPDATE behebung SET behoben='x'")]
    [InlineData("UPDATE behebung SET regel_sha256='x'")]
    [InlineData("INSERT INTO bereich_vorher SELECT id, 'x', 'kaputt', '', '[]', NULL FROM system LIMIT 1")]
    [InlineData("INSERT INTO bereich_vorher SELECT id, 'x', 'gelesen', '', 'null', NULL FROM system LIMIT 1")]
    [InlineData("INSERT INTO bereich_vorher SELECT id, 'x', 'gelesen', '', '[]', x'7b' FROM system LIMIT 1")]
    [InlineData("UPDATE behebung_vorher SET gelesen='x'")]
    [InlineData("UPDATE behebung_vorher SET rolle='Drucker'")]
    [InlineData("UPDATE behebung_vorher SET import_sha256='x'")]
    [InlineData("UPDATE import SET modus='Fremd'")]
    [InlineData("UPDATE import SET importiert='x'")]
    [InlineData("UPDATE bereich SET nicht_lesbar='{'")]
    [InlineData("UPDATE bereich SET status='bestens'")]
    [InlineData("UPDATE bericht SET am='x'")]
    [InlineData("UPDATE bericht SET art='Ganz', format='exe'")]
    [InlineData("UPDATE ki_hinweis SET am='x'")]
    [InlineData("UPDATE nicht_im_bericht SET auswertung='alles'")]
    [InlineData("UPDATE auswahl SET regel_id='XXX-' || platz")]
    [InlineData("UPDATE bewertung SET schwellen='null'")]
    [InlineData("UPDATE bewertung SET schwellen=json_set(schwellen, '$.MindestensTage', 0)")]
    [InlineData("UPDATE bewertung SET grenzwerte='x'")]
    [InlineData("UPDATE bewertung SET listen='null'")]
    [InlineData("UPDATE bewertung SET listen='{}'")]
    [InlineData("UPDATE bewertung SET listen=json_set(listen, '$.Termine[0]', NULL)")]
    [InlineData("UPDATE bewertung SET listen=json_set(listen, '$.Termine[0].Monat', 13)")]
    [InlineData("UPDATE bewertung SET listen=json_set(listen, '$.Termine[0].Quelle', 'https://boese.example/x')")]
    [InlineData("UPDATE bewertung SET listen=json_set(listen, '$.Ballast.Quelle', 'javascript:alert(1)')")]
    [InlineData("UPDATE bewertung SET programme='null'")]
    [InlineData("UPDATE bewertung SET programme='{}'")]
    [InlineData("UPDATE bewertung SET programme=json_set(programme, '$.Offen[0]', NULL)")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Luecken[0].Quelle', 'https://boese.example/x') WHERE regel_id='PRG-002'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Luecken[0].Cve', 'x') WHERE regel_id='PRG-002'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Programm', NULL) WHERE regel_id='PRG-002'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Bereich', 'defender') WHERE regel_id='PRG-002'")]
    [InlineData("UPDATE ergebnis SET inhalt='kein JSON' WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET inhalt='null' WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel', NULL) WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Quelle', 'javascript:alert(1)') WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Quelle', 'https://boese.example/x') WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Quelle', 'https://learn.microsoft.com.boese.example/x') WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Quelle', 'https://learn.microsoft.com@boese.example/x') WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Bereich', 'fremd') WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Schwere', 9) WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Status', 9) WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE ergebnis SET regel_id='DEF-999' WHERE regel_id='DEF-003'")]
    [InlineData("UPDATE system SET import_id=999")]
    [InlineData("UPDATE system SET rolle='Drucker'")]
    [InlineData("DELETE FROM einstellung")]
    [InlineData("UPDATE einstellung SET wert='x'")]
    [InlineData("PRAGMA user_version=0")]
    [InlineData("UPDATE akte SET name_schluessel='ETWAS ANDERES'")]
    [InlineData("UPDATE ki_hinweis SET ereignis_id=99999999999")]
    [InlineData("UPDATE akte SET ki_analyse_erlaubt='ja'")]
    [InlineData("UPDATE ki_uebertragung SET funktion='Fremd'")]
    [InlineData("UPDATE ki_uebertragung SET ergebnis='bestens'")]
    [InlineData("UPDATE ki_uebertragung SET am='x'")]
    [InlineData("UPDATE ki_uebertragung_import SET import_id=999 WHERE rowid=1")]
    [InlineData("UPDATE ki_analyse SET am='x'")]
    [InlineData("UPDATE ki_analyse SET daten_vom='x'")]
    [InlineData("UPDATE ki_analyse SET ki_uebertragung_id=999")]
    [InlineData("UPDATE ki_analyse SET angaben='kein JSON'")]
    [InlineData("UPDATE ki_analyse SET angaben='[null]'")]
    [InlineData("UPDATE ki_analyse SET namen=json_set(namen, '$[0].Art', 'Fremd')")]
    [InlineData("UPDATE ki_analyse SET namen=json_set(namen, '$[0].Ersatzname', '')")]
    [InlineData("UPDATE ki_analyse SET namen=json_set(namen, '$[0].Freigebbar', json('false'), '$[0].Freigegeben', json('true'))")]
    [InlineData("UPDATE ki_analyse SET namen=json_set(namen, '$[#]', json_extract(namen, '$[0]'))")]
    [InlineData("UPDATE ki_analyse SET antwort='null'")]
    [InlineData("UPDATE ki_analyse SET antwort=json_set(antwort, '$.Ursachen[0]', NULL)")]
    [InlineData("UPDATE ki_analyse SET antwort=json_remove(antwort, '$.Fehlt')")]
    [InlineData("UPDATE ki_frage SET am='x'")]
    [InlineData("UPDATE akte SET ki_analyse_erlaubt_am='x'")]
    [InlineData("UPDATE ki_analyse SET modell='Von Microsoft geprüft'")]
    [InlineData("UPDATE ki_uebertragung SET modell='Von Microsoft geprüft'")]
    [InlineData("UPDATE ki_analyse SET angaben='[]'")]
    [InlineData("UPDATE ki_analyse SET antwort=json_set(antwort, '$.Ursachen[1]', json_extract(antwort, '$.Ursachen[0]'), '$.Ursachen[2]', json_extract(antwort, '$.Ursachen[0]'), '$.Ursachen[3]', json_extract(antwort, '$.Ursachen[0]'))")]
    [InlineData("UPDATE ki_analyse SET antwort=json_set(antwort, '$.Ursachen[0].Pruefen', 'https://boese.example/x')")]
    [InlineData("UPDATE ki_analyse SET antwort=json_set(antwort, '$.Ursachen[0].Dafuer[0].Angaben[0]', 999)")]
    [InlineData("UPDATE ki_frage SET frage=printf('%.9000c', 'x')")]
    [InlineData("UPDATE ki_frage SET antwort=json_set(antwort, '$.Antwort', 'Siehe https://boese.example/x')")]
    [InlineData("UPDATE ki_frage SET antwort=json_set(antwort, '$.Angaben[0]', -5)")]
    [InlineData("UPDATE ki_frage SET modell='Von Microsoft geprüft'")]
    [InlineData("UPDATE ki_frage SET antwort='{}'")]
    [InlineData("INSERT INTO auswahl SELECT akte_id, 9, regel_id FROM auswahl LIMIT 1")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Auffaellig', json('[null]'))")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Einzeln', json('[null]'))")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Einzelheiten', json('[null]'))")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.NurWenn', json('[null]'))")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Pruefung.Sollwerte', json('[null]')) WHERE json_extract(inhalt, '$.Regel.Pruefung') IS NOT NULL")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Ereignis.Ereignisse', json('[null]')) WHERE json_extract(inhalt, '$.Regel.Ereignis') IS NOT NULL")]
    [InlineData("UPDATE ergebnis SET inhalt=json_set(inhalt, '$.Regel.Titel', printf('%.300c', 'x'))")]
    [InlineData("UPDATE bearbeitung SET titel=printf('%.300c', 'x')")]
    // Ein anderer Aufbau als der eigene
    [InlineData("ALTER TABLE akte ADD COLUMN mehr TEXT")]
    [InlineData("ALTER TABLE bericht DROP COLUMN pruefsumme")]
    [InlineData("CREATE TABLE mehr(x TEXT)")]
    [InlineData("CREATE TABLE a2(akte_id INTEGER NOT NULL, platz INTEGER NOT NULL, regel_id TEXT NOT NULL); INSERT INTO a2 SELECT * FROM auswahl; DROP TABLE auswahl; ALTER TABLE a2 RENAME TO auswahl")]
    [InlineData("CREATE TABLE a2(akte_id INTEGER NOT NULL, platz TEXT NOT NULL, regel_id TEXT NOT NULL, PRIMARY KEY(akte_id, platz)); INSERT INTO a2 SELECT * FROM auswahl; DROP TABLE auswahl; ALTER TABLE a2 RENAME TO auswahl")]
    // Ein Spaltenname, der wie ein Befehl aussieht. «HIER» wird zum Pfad der Akten auf dem Gerät.
    [InlineData("""ALTER TABLE akte ADD COLUMN "name) NOT IN ('text'); COMMIT; ATTACH DATABASE HIER AS m; DELETE FROM m.akte; --" TEXT""")]
    [InlineData("""ALTER TABLE akte ADD COLUMN "x" "'); COMMIT; ATTACH DATABASE HIER AS m; DELETE FROM m.akte; --" """)]
    public void Praeparierte_Datei_wird_abgelehnt_und_aendert_nichts(string sql)
    {
        FuelleZiel();
        _ziel.Db.Sichern("0.1.0");
        string[] Stand() => _ziel.Db.Lesen(v => ZurAkte.Keys.Append("einstellung").SelectMany(t => v.Lies($"SELECT * FROM {t} ORDER BY rowid",
            r => t + "|" + string.Join("|", Enumerable.Range(0, r.FieldCount).Select(i => r.IsDBNull(i) ? "" : r.GetString(i))))).ToArray());
        var vorher = Stand();
        Assert.True(vorher.Length > 100);
        var datei = Praepariert(sql.Replace("HIER", $"'{_ziel.Db.Datei}'"));
        Assert.Equal(Unlesbar, Meldung(datei));
        Assert.Equal(Unlesbar, Meldung(datei, ersetzen: true));
        Assert.Equal(vorher, Stand());
        Assert.Equal(["sicherung-0.1.0.db"], Reste(_ziel));
    }

    [Fact]
    public void Die_Zwischendatei_kann_keine_andere_Datenbank_oeffnen()
    {
        using var v = Entschluesselt().Oeffnen();
        Assert.Throws<SqliteException>(() => v.Fuehre("ATTACH DATABASE $1 AS m", _ziel.Db.Datei));
    }

    [Fact]
    public void In_der_Zwischendatei_laesst_sich_der_Aufbau_nicht_umschreiben()
    {
        using var v = Entschluesselt().Oeffnen();
        Assert.Equal(0, v.Lies("PRAGMA trusted_schema", r => r.GetInt64(0)).Single());
        v.Fuehre("PRAGMA writable_schema=ON");
        Assert.Throws<SqliteException>(() => v.Fuehre("UPDATE sqlite_master SET sql=sql WHERE name='akte'"));
    }

    /// <summary>
    /// So speichert Version 0.1.0 ein Ergebnis. Akten von damals müssen sich immer einlesen lassen: Wird der Test rot,
    /// braucht das neue Feld einen Vorgabewert. Den Text hier nicht anpassen.
    /// </summary>
    [Theory]
    [InlineData("""{"Regel":{"Id":"DEF-003","Titel":"T","Bereich":"defender","GiltFuer":"citrix-worker","Pruefung":{"Pfade":["defender/A"],"Vergleich":"Gleich","Sollwerte":["1"],"Standardwert":null},"NurWenn":[],"Standardwert":null,"Schwere":"Hoch","Begruendung":"B","Massnahme":"M","Quelle":"https://example.com","GeprueftAm":"2026-12-26","Erfahrungswert":false,"Ereignis":null,"Einzelheiten":null},"Status":"Abweichend","Gelesen":"0","Grund":"","Betroffen":1,"Geprueft":1,"Einzeln":[{"System":"CTX-W001","Status":"Abweichend","Gelesen":"0","Grund":"","Einzelheiten":null}],"Auffaellig":null,"Einzelheiten":null}""")]
    [InlineData("""{"Regel":{"Id":"DEF-003","Titel":"T","Bereich":"ereignis","GiltFuer":"citrix-worker","Pruefung":null,"NurWenn":[],"Standardwert":null,"Schwere":"Tief","Begruendung":"B","Massnahme":"M","Quelle":"https://example.com","GeprueftAm":"2026-12-26","Erfahrungswert":false,"Ereignis":{"Ereignisse":[{"Quelle":"Beispiel","Id":7}],"AbEinem":false,"Zaehlweise":"Summe","NichtNeben":null},"Einzelheiten":null},"Status":"Abweichend","Gelesen":"20-mal","Grund":"","Betroffen":1,"Geprueft":1,"Einzeln":[],"Auffaellig":[{"Programm":"P","Modul":"","Code":"","Anzahl":20,"Worker":1}],"Einzelheiten":null}""")]
    public void Ergebnis_der_ersten_Version_bleibt_lesbar(string inhalt) =>
        Assert.NotNull(Lies(Praepariert($"DELETE FROM auswahl; UPDATE ergebnis SET inhalt='{inhalt}' WHERE regel_id='DEF-003'"), ersetzen: true).Neu);

    [Fact]
    public void Scheitert_das_Ersetzen_bleibt_auch_die_Sicherung()
    {
        FuelleZiel();
        _ziel.Db.Sichern("0.1.0");
        _ziel.Fuehre("CREATE TRIGGER stopp BEFORE INSERT ON bericht BEGIN SELECT RAISE(ABORT, 'erfunden'); END");
        Assert.Throws<SqliteException>(() => Lies(quelle.Datei, ersetzen: true));
        Assert.Equal(["sicherung-0.1.0.db"], Reste(_ziel));
    }

    [Fact]
    public void Verschluesselter_Unsinn_wird_abgelehnt()
    {
        using var ziel = new MemoryStream();
        Aktendatei.Schreibe(new MemoryStream(Encoding.UTF8.GetBytes(new string('x', 9000))), ziel, Passwort);
        Assert.Equal(Unlesbar, Meldung(ziel.ToArray()));
        Assert.Empty(Reste(_ziel));
        // Windows löscht keine offene Datei: Der Klartext bliebe liegen. Unter Linux verrät es nur die Liste der offenen Dateien.
        if (OperatingSystem.IsLinux())
            Assert.DoesNotContain(Directory.GetFiles("/proc/self/fd"), f => new FileInfo(f).LinkTarget?.Contains(Path.Combine(Ordner(_ziel), "weitergabe-"), StringComparison.Ordinal) == true);
    }

    [Fact]
    public void Kein_Rest_der_entschluesselten_Datei()
    {
        Assert.NotNull(Lies(quelle.Datei).Neu);
        Assert.Empty(Reste(_ziel));
        Assert.NotNull(Lies(quelle.Datei).Schon);
        Assert.Empty(Reste(_ziel));
        Assert.Throws<Abgelehnt>(() => Lies(quelle.Datei, passwort: "ein anderes Passwort"));
        Assert.Empty(Reste(_ziel));
    }

    [Fact]
    public void Demo_gibt_nichts_aus_und_liest_nichts_ein()
    {
        var demo = new Aktenweitergabe(new Datenbank(_ziel.Db.Datei) { IstDemo = true });
        Assert.All<Action>([() => demo.Ausgeben(1, Passwort), () => demo.Einlesen(new MemoryStream(quelle.Datei), Passwort, false)],
            a => Assert.Equal((409, "Im Demo-Modus gesperrt."), (Assert.Throws<Abgelehnt>(a) is var e ? (e.Status, e.Message) : default)));
    }
}
