using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using AssessmentAssistent.Start;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Weitergabe;

public sealed record Aktenvergleich(Aktenstand Stand, DateTime? DatenVom, int Systeme);

/// <param name="NeueApplikationen">Applikationen, die bisher in keiner Akte vorkamen.</param>
public sealed record Eingelesen(long AkteId, string Kunde, IReadOnlyList<string> NeueApplikationen);

/// <summary>Diesen Kunden gibt es auf dem Gerät schon. Der Berater entscheidet anhand der Gegenüberstellung.</summary>
public sealed record Vorhanden(string Kunde, Aktenvergleich Hier, Aktenvergleich Datei, DateTime AusgegebenAm);

/// <summary>
/// Gibt eine einzelne Akte als verschlüsselte Datei aus und liest sie auf einem anderen Gerät wieder ein. Innen ist sie eine Datenbank
/// mit genau einem Kunden, damit für ältere Dateien dieselbe Umstellung gilt wie für die eigenen Akten.
/// </summary>
public sealed class Aktenweitergabe(Datenbank db)
{
    private const string Vorsilbe = "weitergabe-", AusgegebenAm = "ausgegeben_am", AppVersion = "app_version";

    /// <summary>
    /// Alles, was zu einer Akte gehört, in der Reihenfolge der Bezüge, mit dem Weg zur Akte. Fehlt hier eine neue Tabelle, wird ein Test rot.
    /// Spalten «…_id», die auf eine dieser Tabellen zeigen, bekommen beim Übertragen die neue Nummer.
    /// </summary>
    private static readonly (string Tabelle, string ZurAkte)[] Tabellen =
    [
        ("akte", "id=$1"),
        ("import", "akte_id=$1"),
        ("system", "import_id IN (SELECT id FROM import WHERE akte_id=$1)"),
        ("bereich", "system_id IN (SELECT s.id FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1)"),
        ("bereich_vorher", "system_id IN (SELECT s.id FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1)"),
        ("abend", "import_id IN (SELECT id FROM import WHERE akte_id=$1)"),
        ("rohdatei", "import_id IN (SELECT id FROM import WHERE akte_id=$1)"),
        ("bewertung", "akte_id=$1"),
        ("ergebnis", "bewertung_id IN (SELECT id FROM bewertung WHERE akte_id=$1)"),
        ("bearbeitung", "akte_id=$1"),
        ("auswahl", "akte_id=$1"),
        ("ki_hinweis", "akte_id=$1"),
        ("bericht", "akte_id=$1"),
        ("nicht_im_bericht", "akte_id=$1"),
        ("ki_uebertragung", "akte_id=$1"),
        ("ki_uebertragung_import", "import_id IN (SELECT id FROM import WHERE akte_id=$1)"),
        ("ki_analyse", "akte_id=$1"),
        ("ki_frage", "ki_analyse_id IN (SELECT id FROM ki_analyse WHERE akte_id=$1)"),
        ("behebung", "akte_id=$1"),
        ("behebung_schritt", "akte_id=$1"),
        ("behebung_vorher", "akte_id=$1"),
    ];

    /// <summary>Strenger als beim Lesen der eigenen Akten: Es darf nichts fehlen, und jede Auswahl braucht einen bekannten Namen.</summary>
    private static readonly JsonSerializerOptions Streng = new()
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
    };

    private readonly string _ordner = Path.GetDirectoryName(db.Datei)!;

    /// <summary>Der Strom löscht seine Datei beim Schliessen.</summary>
    public (Stream Datei, string Name) Ausgeben(long akteId, string passwort)
    {
        PruefeDemo();
        Aktendatei.PruefePasswort(passwort);
        var ziel = Path.Combine(_ordner, $"{Vorsilbe}{Guid.NewGuid():N}.akte");
        var kunde = MitZwischendatei(einzelne =>
        {
            einzelne.Anlegen();
            var name = db.Lesen(von =>
            {
                var akte = Aktenablage.Hole(von, akteId);
                einzelne.Schreiben(nach =>
                {
                    Uebertrage(von, akteId, nach);
                    nach.Fuehre("INSERT INTO einstellung(schluessel, wert) VALUES($1, $2), ($3, $4)", AusgegebenAm, DateTime.UtcNow.AlsText(), AppVersion, Programm.Version);
                    return true;
                });
                return akte.Name;
            });
            try
            {
                using var offen = File.OpenRead(einzelne.Datei);
                using var geheim = new FileStream(ziel, FileMode.CreateNew);
                Aktendatei.Schreibe(offen, geheim, passwort);
            }
            catch
            {
                File.Delete(ziel);
                throw;
            }
            return name;
        });
        return (new FileStream(ziel, new FileStreamOptions { Options = FileOptions.DeleteOnClose | FileOptions.SequentialScan }),
            Berichtsinhalt.Dateiname(kunde, "Akte", DateOnly.FromDateTime(DateTime.Now), "akte", demo: false));
    }

    /// <summary>Übernimmt die Akte ganz oder gar nicht. Gibt es den Kunden schon und ist «ersetzen» nicht gesetzt, ändert sich nichts.</summary>
    public (Eingelesen? Neu, Vorhanden? Schon) Einlesen(Stream datei, string passwort, bool ersetzen, IReadOnlyList<Produkt>? produkte = null)
    {
        PruefeDemo();
        return MitZwischendatei<(Eingelesen?, Vorhanden?)>(einzelne =>
        {
            using (var offen = new FileStream(einzelne.Datei, FileMode.CreateNew)) Aktendatei.Lies(datei, offen, passwort);
            Pruefe(einzelne, db.Lesen(Aufbau));

            var ersetzt = false;
            var ergebnis = einzelne.Lesen(von => db.Schreiben<(Eingelesen?, Vorhanden?)>(nach =>
            {
                var neue = Aktenablage.Alle(von).Single();
                if (Aktenablage.Alle(nach).SingleOrDefault(a => a.Name.ToUpperInvariant() == neue.Name.ToUpperInvariant()) is { } alte)
                {
                    if (!ersetzen) return (null, new(alte.Name, Vergleiche(nach, alte), Vergleiche(von, neue), Ausgegeben(von)));
                    nach.Fuehre("DELETE FROM akte WHERE id=$1", alte.Id);
                    ersetzt = true;
                }
                var id = Uebertrage(von, neue.Id, nach);
                return (new(id, neue.Name, Applikationen.Abgleichen(nach, produkte)), null);
            }));
            if (!ersetzt) return ergebnis;
            // Wie beim Löschen eines Kunden: Auch die Kopie vom letzten Update enthält die alten Daten. Erst jetzt, vorher könnte das Ersetzen noch scheitern.
            db.EntferneSicherung();
            db.Bereinigen();
            return ergebnis;
        });
    }

    /// <summary>Beim Start: Was ein Absturz mitten im Ausgeben oder Einlesen liegen liess, enthält Kundendaten im Klartext.</summary>
    public static void EntferneReste(string ordner)
    {
        foreach (var rest in Directory.GetFiles(ordner, Vorsilbe + "*")) File.Delete(rest);
    }

    private void PruefeDemo()
    {
        if (db.IstDemo) throw new Abgelehnt(409, "Im Demo-Modus gesperrt.");
    }

    /// <summary>Liegt neben den Akten, also gleich geschützt wie sie, und verschwindet in jedem Fall.</summary>
    private T MitZwischendatei<T>(Func<Datenbank, T> arbeit)
    {
        var einzelne = new Datenbank(Path.Combine(_ordner, $"{Vorsilbe}{Guid.NewGuid():N}.db")) { Zwischendatei = true, Journal = "delete" };
        try { return arbeit(einzelne); }
        finally
        {
            foreach (var endung in new[] { "", "-journal", "-wal", "-shm" }) File.Delete(einzelne.Datei + endung);
        }
    }

    /// <summary>Kopiert alle Zeilen einer Akte. Die Nummern vergibt das Ziel, die Bezüge ziehen mit.</summary>
    /// <returns>Die neue Nummer der Akte.</returns>
    private static long Uebertrage(SqliteConnection von, long akteId, SqliteConnection nach)
    {
        var nummern = Tabellen.ToDictionary(t => t.Tabelle, _ => new Dictionary<long, long>());
        foreach (var (tabelle, zurAkte) in Tabellen)
        {
            string[] spalten = [.. Spalten(nach, tabelle).Select(s => s.Name)];
            var eigene = Array.IndexOf(spalten, "id");
            string[] neue = [.. spalten.Where(s => s != "id")];
            var einfuegen = $"INSERT INTO {tabelle}({string.Join(", ", neue)}) VALUES({string.Join(", ", neue.Select((_, i) => $"${i + 1}"))})";

            using var lesen = von.CreateCommand();
            lesen.CommandText = $"SELECT {string.Join(", ", spalten)} FROM {tabelle} WHERE {zurAkte} ORDER BY rowid";
            lesen.Parameters.AddWithValue("$1", akteId);
            using var r = lesen.ExecuteReader();
            while (r.Read())
            {
                object?[] werte = [.. spalten.Select((s, i) => (s, i)).Where(x => x.s != "id").Select(x => r.IsDBNull(x.i) ? null
                    : x.s.EndsWith("_id", StringComparison.Ordinal) && nummern.TryGetValue(x.s == "versuch_id" ? "import" : x.s[..^3], out var bezug) ? bezug[r.GetInt64(x.i)] : r.GetValue(x.i))];
                if (eigene < 0) nach.Fuehre(einfuegen, werte);
                else nummern[tabelle][r.GetInt64(eigene)] = nach.Einfuegen(einfuegen, werte);
            }
        }
        return nummern["akte"][akteId];
    }

    private static List<(string Name, string Typ, bool Pflicht)> Spalten(SqliteConnection v, string tabelle) =>
        v.Lies("SELECT name, lower(type), \"notnull\" OR pk FROM pragma_table_info($1)", r => (r.GetString(0), r.GetString(1), r.GetInt64(2) == 1), tabelle);

    private static Aktenvergleich Vergleiche(SqliteConnection v, Akte a) =>
        new(a.Stand, a.DatenVom, (int)v.Lies("SELECT COUNT(DISTINCT s.name) FROM system s JOIN import i ON i.id=s.import_id WHERE i.akte_id=$1", r => r.GetInt64(0), a.Id).Single());

    private static DateTime Ausgegeben(SqliteConnection v) => v.Lies("SELECT wert FROM einstellung WHERE schluessel=$1", r => r.Zeit(0), AusgegebenAm).Single();

    /// <summary>
    /// Die Datei kann jeder erzeugt haben, der das Passwort kennt. Was hier durchgeht, zeigt die App später ohne weitere Prüfung.
    /// Deshalb: erst der Aufbau, dann die Umstellung auf den heutigen Stand, dann jeder Wert.
    /// </summary>
    private static void Pruefe(Datenbank einzelne, IReadOnlyList<string> eigenerAufbau)
    {
        try
        {
            using (var v = einzelne.Oeffnen())
            {
                var stand = v.Lies("PRAGMA user_version", r => r.GetInt64(0)).Single();
                if (stand > Datenbank.Schemastand) throw Aktendatei.NeuereApp();
                Verlange(stand >= 1);
                Verlange(v.Lies("PRAGMA quick_check", r => r.GetString(0)) is ["ok"]);
                Verlange(v.Lies("SELECT 1 FROM sqlite_master WHERE type NOT IN ('table', 'index') OR sql LIKE 'CREATE VIRTUAL%'", _ => 0).Count == 0);
            }
            einzelne.Anlegen();
            einzelne.Lesen(v =>
            {
                // Bis hier steht in keinem Befehl ein Name aus der Datei. Danach sind es dieselben Namen wie in den eigenen Akten.
                Verlange(Aufbau(v).SequenceEqual(eigenerAufbau));
                PruefeInhalt(v);
                return true;
            });
        }
        catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException or InvalidCastException or ArgumentException or KeyNotFoundException or OverflowException
            or NullReferenceException or Abgelehnt { Status: not 400 } or SqliteException { SqliteErrorCode: not (10 or 13) }) // Lesefehler und voller Datenträger liegen nicht an der Datei
        {
            throw Unlesbar();
        }
    }

    /// <summary>Tabellen mit Spalten, Schlüsseln und Bezügen, ohne die Reihenfolge der Spalten: Sie hängt davon ab, aus welcher Version die Datei stammt.</summary>
    private static IReadOnlyList<string> Aufbau(SqliteConnection v) =>
    [
        .. v.Lies("""
            SELECT json_array('spalte', t.name, s.name, upper(s.type), s."notnull", s.pk, s.hidden) FROM sqlite_master t, pragma_table_xinfo(t.name) s WHERE t.type='table'
            UNION ALL SELECT json_array('bezug', t.name, f."from", f."table", f."to") FROM sqlite_master t, pragma_foreign_key_list(t.name) f WHERE t.type='table'
            UNION ALL SELECT json_array('eindeutig', t.name, (SELECT json_group_array(json_array(x.name, x.coll)) FROM pragma_index_xinfo(i.name) x WHERE x.key=1), i.partial)
              FROM sqlite_master t, pragma_index_list(t.name) i WHERE t.type='table' AND i."unique"=1
            """, r => r.GetString(0)).Order(StringComparer.Ordinal),
    ];

    private static void PruefeInhalt(SqliteConnection v)
    {
        // SQLite nimmt in jeder Spalte jeden Typ an.
        foreach (var (tabelle, _) in Tabellen)
            foreach (var (name, typ, pflicht) in Spalten(v, tabelle))
                Verlange(v.Lies($"SELECT 1 FROM {tabelle} WHERE typeof({name}) NOT IN ('{typ}'{(pflicht ? "" : ", 'null'")}) LIMIT 1", _ => 0).Count == 0);
        Verlange(v.Lies("PRAGMA foreign_key_check", _ => 0).Count == 0);

        Verlange(v.Lies("SELECT stand FROM akte", r => r.GetString(0)) is [var stand] && Enum.GetNames<Aktenstand>().Contains(stand));
        var akte = Aktenablage.Alle(v).Single();
        Verlange(akte.Name.Length is > 0 and <= Aktenablage.LaengsterName && akte.Name == akte.Name.Trim());
        Verlange(v.Lies("SELECT name_schluessel FROM akte", r => r.GetString(0)).Single() == akte.Name.ToUpperInvariant());
        _ = Ausgegeben(v);

        foreach (var (tabelle, spalte) in new[] { ("import", "beginn"), ("import", "importiert"), ("abend", "beginn"), ("bewertung", "am"), ("ki_hinweis", "am"), ("bericht", "am"), ("ki_uebertragung", "am"), ("behebung", "begonnen"), ("behebung", "behoben"), ("behebung_schritt", "am"), ("behebung_vorher", "gelesen") })
            v.Lies($"SELECT {spalte} FROM {tabelle} WHERE {spalte} IS NOT NULL", r => r.Zeit(0));
        void Nur(string tabelle, string spalte, IEnumerable<string> erlaubt) => Verlange(!v.Lies($"SELECT DISTINCT {spalte} FROM {tabelle}", r => r.GetString(0)).Except(erlaubt).Any());
        Nur("import", "modus", SammlerZip.Modi);
        Verlange(!v.Lies("SELECT DISTINCT rolle FROM system WHERE rolle IS NOT NULL", r => r.GetString(0)).Except(SammlerZip.Rollen).Any());
        Nur("bereich", "status", [Bereichsstand.Gelesen, Bereichsstand.Teilweise, Bereichsstand.NichtGelesen]);
        Nur("bereich_vorher", "status", [Bereichsstand.Gelesen, Bereichsstand.Teilweise, Bereichsstand.NichtGelesen]);
        Verlange(v.Lies("SELECT nicht_lesbar FROM bereich_vorher", r => r.GetString(0)).All(t => OhneLuecken(JsonNode.Parse(t)) && JsonSerializer.Deserialize<string[]>(t) is not null));
        foreach (var inhalt in v.Lies("SELECT inhalt FROM bereich_vorher WHERE inhalt IS NOT NULL", r => r.GetFieldValue<byte[]>(0))) SammlerZip.Json(inhalt);
        Nur("abend", "art", SammlerZip.Modi);
        foreach (var inhalt in v.Lies("SELECT inhalt FROM abend", r => r.GetFieldValue<byte[]>(0))) SammlerZip.Json(inhalt);
        Verlange(Ereignisverlauf.Zeitraeume.Contains(akte.EreignisTage));
        Nur("behebung_vorher", "rolle", SammlerZip.Rollen);
        Verlange(v.Lies("SELECT schritt FROM behebung_schritt", r => r.GetString(0)).All(Behebungen.IstSchritt));
        Verlange(!v.Lies("SELECT DISTINCT weg FROM behebung_schritt WHERE weg IS NOT NULL", r => r.GetString(0)).Except(Enum.GetNames<Anleitungen.Wegart>()).Any());
        Verlange(v.Lies("SELECT 1 FROM behebung_schritt WHERE behebt NOT IN (0, 1)", _ => 0).Count == 0);
        Verlange(v.Lies("SELECT import_sha256 FROM behebung_vorher UNION ALL SELECT regel_sha256 FROM behebung WHERE regel_sha256 IS NOT NULL", r => r.GetString(0)).All(s => s.Length == 64 && s.All(char.IsAsciiHexDigit)));
        Nur("bericht", "art", Enum.GetNames<Berichtsart>());
        Nur("bericht", "format", ["pdf", "docx"]);
        Nur("ki_uebertragung", "funktion", [KiUebertragungen.Hinweis, KiUebertragungen.Analyse, KiUebertragungen.Nachfrage]);
        Nur("ki_uebertragung", "ergebnis", [KiUebertragungen.Offen, KiUebertragungen.Beantwortet, KiUebertragungen.Gescheitert]);
        Nur("nicht_im_bericht", "auswertung", Berichtswahl.Namen);

        v.Lies("SELECT ereignis_id FROM ki_hinweis", r => r.GetInt32(0));
        Verlange(v.Lies("SELECT titel FROM bearbeitung WHERE titel IS NOT NULL", r => r.GetString(0)).All(t => t.Length <= Bearbeitungen.LaengsterTitel));

        foreach (var text in v.Lies("SELECT schwellen FROM bewertung", r => r.GetString(0)))
            Verlange(JsonSerializer.Deserialize<Schwellen>(text, Streng) is { MindestensAnzahl: > 0, MindestensWorker: > 0, MindestensTage: null or (>= 1 and <= 30) });
        foreach (var text in v.Lies("SELECT grenzwerte FROM bewertung WHERE grenzwerte IS NOT NULL", r => r.GetString(0)))
            Verlange(JsonSerializer.Deserialize<Grenzwerte>(text, Streng) is not null);
        foreach (var text in v.Lies("SELECT listen FROM bewertung WHERE listen IS NOT NULL", r => r.GetString(0)))
            Verlange(OhneLuecken(JsonNode.Parse(text)) && JsonSerializer.Deserialize<Listen>(text, Streng) is { } l && Herstellerseite.Ist(l.Ballast.Quelle)
                && l.Termine.All(t => Herstellerseite.Ist(t.Quelle) && t.Letzter > DateOnly.MinValue && t.Anzeige.Length > 0
                    && new[] { t.WindowsBuild, t.Programm, t.OfficeAufBuild }.Count(x => x is not null) == 1));
        foreach (var text in v.Lies("SELECT programme FROM bewertung WHERE programme IS NOT NULL", r => r.GetString(0)))
            Verlange(OhneLuecken(JsonNode.Parse(text)) && JsonSerializer.Deserialize<Programmbild>(text, Streng) is { Frist: > 0 });
        foreach (var (id, text) in v.Lies("SELECT regel_id, inhalt FROM ergebnis", r => (r.GetString(0), r.GetString(1))))
            Verlange(OhneLuecken(JsonNode.Parse(text)) && JsonSerializer.Deserialize<Ergebnis>(text, Streng) is { Regel: var regel } ergebnis && regel.Id == id && Uebersicht.AlleBereiche.Contains(regel.Bereich)
                && Herstellerseite.Ist(regel.Quelle) && (regel.QuelleStandard is null || Herstellerseite.Ist(regel.QuelleStandard)) && new object?[] { regel.Pruefung, regel.Ereignis, regel.Programm }.Count(x => x is not null) == 1 && (regel.Programm is null) == (regel.Bereich != Programmpruefung.Bereich) && regel.Pruefung is not { Pfade.Count: 0 }
                && regel.Titel.Length <= Bearbeitungen.LaengsterTitel && (ergebnis.Luecken ?? []).All(l => Herstellerseite.Ist(l.Quelle) && Sicherheitsliste.IstKennung(l.Cve)));

        Verlange(KiAnalysen.Stimmig(v, akte.Id));

        // Zuletzt derselbe Weg, den auch die App geht.
        Verlange(Importe.Daten(v, akte.Id).All(s => s.Bereiche.Values.All(b => b.NichtLesbar is not null)));
        var offen = Bearbeitungen.Befunde(v, akte.Id).Where(b => b.Offen).Select(b => b.Ergebnis.Regel.Id).ToHashSet();
        var gewaehlt = Bearbeitungen.Gewaehlt(v, akte.Id);
        Verlange(gewaehlt.All(offen.Contains) && gewaehlt.Distinct().Count() == gewaehlt.Count && gewaehlt.Count <= Bearbeitungen.HoechstensGewaehlt);
    }

    /// <summary>Leere Einträge in Listen meldet der Leser von .NET nicht. Die Seiten der Akte rechnen nicht damit.</summary>
    private static bool OhneLuecken(JsonNode? n) => n switch
    {
        JsonArray liste => liste.All(e => e is not null && OhneLuecken(e)),
        JsonObject o => o.All(e => OhneLuecken(e.Value)),
        _ => true,
    };

    private static void Verlange(bool stimmt)
    {
        if (!stimmt) throw Unlesbar();
    }

    private static Abgelehnt Unlesbar() => new(400, "Die Datei enthält keine lesbare Akte.");
}
