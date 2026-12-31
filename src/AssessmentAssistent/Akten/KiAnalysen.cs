using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AssessmentAssistent.Import;
using AssessmentAssistent.Ki;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Start;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <param name="Text">Die Frage, wie sie übertragen wird.</param>
/// <param name="Uebertragen">Alles, was dabei hinausgeht.</param>
public sealed record Fragevorschau(string Text, string Uebertragen, string Pruefsumme);

public sealed record Fragebild(string Frage, string Antwort, IReadOnlyList<int> Angaben, string Modell, DateTime Am);

/// <summary>Eine gespeicherte Analyse mit den echten Namen. Eine Vermutung der KI, nie ein Befund.</summary>
/// <param name="Veraltet">Seither kamen andere Daten von Workern oder Servern dazu.</param>
/// <param name="Uebernommen">Der Berater will die Analyse im vollen Bericht haben.</param>
public sealed record Analysebild(long Id, string RegelId, IReadOnlyList<Angabe> Angaben, IReadOnlyList<Ersatz> Namen, Analyse Analyse,
    string Modell, DateTime Am, DateTime DatenVom, bool Veraltet, bool Uebernommen, IReadOnlyList<Fragebild> Fragen);

/// <summary>Fragt die KI zu einem Befund aus Ereignissen. In der Datenbank stehen die Ersatznamen, die echten setzt erst die Ausgabe ein.</summary>
public sealed class KiAnalysen(Datenbank db, Regelsatz satz, Namensliste liste, IKiDienst dienst, KiWarteschlange schlange, [FromKeyedServices("ki")] ISchluesselablage ablage)
{
    internal const int HoechstensFragen = 10, LaengsteFrage = 1000;
    private const int LaengsteAngabe = 4000;

    /// <summary>Auch zum Prüfen fremder Dateien: Es darf nichts fehlen.</summary>
    private static readonly JsonSerializerOptions Format = new()
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
    };

    /// <summary>So steht die Antwort auf eine Nachfrage in der Datenbank.</summary>
    private sealed record Antworttext(string Antwort, IReadOnlyList<int> Angaben);

    private sealed record Zeile(long Id, string RegelId, long Uebertragung, DateTime DatenVom, IReadOnlyList<Angabe> Angaben, IReadOnlyList<Ersatz> Namen, Analyse Analyse, string Modell, DateTime Am, bool Uebernommen);

    /// <summary>Nur für die erfundenen Beispiele der Demo, deren «Dienst» nichts überträgt.</summary>
    internal bool FuelltDemo { get; init; }

    public void SetzeZustimmung(long akteId, bool erteilt) => db.Schreiben(v =>
    {
        if (Aktenablage.Hole(v, akteId).Stand == Aktenstand.Abgeschlossen && erteilt) throw Abgeschlossen();
        return v.Fuehre("UPDATE akte SET ki_analyse_erlaubt=$1, ki_analyse_erlaubt_am=$2 WHERE id=$3", erteilt ? 1 : 0, erteilt ? DateTime.UtcNow.AlsText() : null, akteId);
    });

    /// <summary>Ob es zu diesem Befund etwas zu analysieren gibt.</summary>
    public bool Moeglich(long akteId, string regelId) => db.Lesen(v => Befund(v, akteId, regelId) is not null);

    /// <summary>Was eine Analyse übertragen würde. Überträgt nichts.</summary>
    public Angabenbild Vorschau(long akteId, string regelId, IReadOnlySet<string> freigegeben) => db.Lesen(v => Bilde(v, Aktenablage.Hole(v, akteId), regelId, freigegeben));

    /// <param name="pruefsumme">Aus der Vorschau, die der Berater gesehen hat.</param>
    /// <param name="ersetzt">Die Analyse, die er neu machen will. Gilt inzwischen eine andere, war es ein zweiter Klick.</param>
    public Task Analysiere(long akteId, string regelId, IReadOnlySet<string> freigegeben, string pruefsumme, long? ersetzt) => Einzeln(akteId, regelId, async () =>
    {
        var auftrag = db.Schreiben(v =>
        {
            var akte = Pruefe(v, akteId);
            if (v.Lies("SELECT id FROM ki_analyse WHERE akte_id=$1 AND regel_id=$2", r => (long?)r.GetInt64(0), akteId, regelId).SingleOrDefault() != ersetzt) return null;
            var bild = Bilde(v, akte, regelId, freigegeben);
            if (bild.Pruefsumme != pruefsumme) throw Geaendert();
            return Tuple.Create(bild, akte.DatenVom ?? akte.Erstellt, KiUebertragungen.Beginne(v, akteId, KiUebertragungen.Analyse, KiDienst.Uebertragungstext(bild.Angaben)));
        });
        if (auftrag is not var (angaben, datenVom, nr)) return;
        // Ohne Abbruch, wenn die Seite geschlossen wird: Die Antwort ist bezahlt und wird gespeichert.
        await KiUebertragungen.Sende(db, akteId, nr, () => dienst.Analysiere(angaben.Angaben, CancellationToken.None), a => a.Modell, (v, a) =>
        {
            v.Fuehre("DELETE FROM ki_analyse WHERE akte_id=$1 AND regel_id=$2", akteId, regelId);
            v.Fuehre("INSERT INTO ki_analyse(akte_id, regel_id, ki_uebertragung_id, daten_vom, angaben, namen, antwort, modell, am) VALUES($1, $2, $3, $4, $5, $6, $7, $8, $9)",
                akteId, regelId, nr, datenVom.AlsText(), Json(angaben.Angaben), Json(angaben.Namen), Json(a.Analyse), a.Modell, DateTime.UtcNow.AlsText());
        });
    });

    /// <summary>Die Frage ohne Namen. Überträgt nichts.</summary>
    public Fragevorschau Fragevorschau(long akteId, long nr, string text) => db.Lesen(v => Bilde(v, Aktenablage.Hole(v, akteId), nr, text).Vorschau);

    public Task Frage(long akteId, long nr, string text, string pruefsumme) => Einzeln(akteId, db.Lesen(v => Zeilen(v, akteId).SingleOrDefault(z => z.Id == nr)?.RegelId) ?? "", async () =>
    {
        var (zeile, verlauf, namen, vorschau, uebertragung) = db.Schreiben(v =>
        {
            var b = Bilde(v, Pruefe(v, akteId), nr, text);
            if (b.Vorschau.Pruefsumme != pruefsumme) throw Geaendert();
            return (b.Zeile, b.Verlauf, b.Namen, b.Vorschau, KiUebertragungen.Beginne(v, akteId, KiUebertragungen.Nachfrage, b.Vorschau.Uebertragen));
        });
        await KiUebertragungen.Sende(db, akteId, uebertragung, () => dienst.Frage(zeile.Angaben, zeile.Analyse, verlauf, vorschau.Text, CancellationToken.None), a => a.Modell, (v, a) =>
        {
            // Inzwischen verworfen? Dann gibt es nichts mehr, wo die Antwort stehen könnte.
            if (v.Fuehre("UPDATE ki_analyse SET namen=$1 WHERE id=$2", Json(namen), nr) == 0) return;
            v.Fuehre("INSERT INTO ki_frage(ki_analyse_id, frage, antwort, modell, am) VALUES($1, $2, $3, $4, $5)", nr, vorschau.Text, Json(new Antworttext(a.Antwort, a.Angaben)), a.Modell, DateTime.UtcNow.AlsText());
        });
    });

    /// <summary>Ob zu diesem Befund gerade eine Anfrage unterwegs ist, auch aus einem anderen Fenster.</summary>
    public bool Laeuft(long akteId, string regelId) => schlange.Laeuft((db.Datei, akteId, regelId));

    public Analysebild? Hole(long akteId, string regelId) => db.Lesen(v =>
    {
        Aktenablage.Hole(v, akteId);
        return Alle(v, akteId).SingleOrDefault(a => a.RegelId == regelId);
    });

    public void Uebernehmen(long akteId, long nr, bool ja) => Aendern(akteId, v => v.Fuehre("UPDATE ki_analyse SET uebernommen=$1 WHERE id=$2 AND akte_id=$3", ja ? 1 : 0, nr, akteId));

    /// <summary>Was übertragen wurde, bleibt in der Liste der Übertragungen.</summary>
    public void Verwerfen(long akteId, long nr) => Aendern(akteId, v => v.Fuehre("DELETE FROM ki_analyse WHERE id=$1 AND akte_id=$2", nr, akteId));

    public IReadOnlyList<Analysebild> Uebernommene(long akteId) => db.Lesen(v => Uebernommene(v, akteId));

    internal static IReadOnlyList<Analysebild> Uebernommene(SqliteConnection v, long akteId) => [.. Alle(v, akteId).Where(a => a.Uebernommen)];

    internal static IReadOnlyList<Analysebild> Alle(SqliteConnection v, long akteId)
    {
        var jetzt = KiUebertragungen.Grundlage(v, akteId).ToHashSet();
        return [.. Zeilen(v, akteId).Select(z =>
        {
            string Echt(string text) => Namensschutz.Zurueck(text, z.Namen);
            Beleg[] Belege(IReadOnlyList<Beleg> belege) => [.. belege.Select(b => b with { Text = Echt(b.Text) })];
            return new Analysebild(z.Id, z.RegelId, [.. z.Angaben.Select(a => a with { Text = Echt(a.Text) })], z.Namen,
                new([.. z.Analyse.Ursachen.Select(u => new Ursache(Echt(u.Titel), Belege(u.Dafuer), Belege(u.Dagegen), Echt(u.Pruefen), Echt(u.Bedeutung)))], [.. z.Analyse.Fehlt.Select(Echt)], Echt(z.Analyse.Zusammenfassung)),
                z.Modell, z.Am, z.DatenVom, !jetzt.SetEquals(KiUebertragungen.Grundlage(v, akteId, z.Uebertragung)), z.Uebernommen,
                [.. Fragen(v, z.Id).Select(f => f with { Frage = Echt(f.Frage), Antwort = Echt(f.Antwort) })]);
        })];
    }

    /// <summary>Löscht Analysen, deren Zuordnung eines dieser Systeme nennt. Eine Nachfrage kann Namen aus einem späteren Import enthalten.</summary>
    internal static void Vergiss(SqliteConnection v, long akteId, IReadOnlySet<string> systeme)
    {
        foreach (var z in Zeilen(v, akteId).Where(z => z.Namen.Any(n => n.Art is Namensart.Worker or Namensart.Server && systeme.Contains(n.Name)))) v.Fuehre("DELETE FROM ki_analyse WHERE id=$1", z.Id);
    }

    /// <summary>Prüft Analysen aus einer fremden Datei. Wirft, wenn etwas fehlt oder nicht lesbar ist.</summary>
    internal static bool Stimmig(SqliteConnection v, long akteId) =>
        Zeilen(v, akteId).All(z => z.Angaben.Count is > 0 and <= Angaben.Hoechstens && z.Angaben.Select((a, i) => a is { Text.Length: > 0 and <= LaengsteAngabe } && a.Nr == i + 1).All(ja => ja) && z.Namen.All(Namensschutz.Stimmig)
            && KiDienst.IstModell(z.Modell) && KiDienst.Stimmig(z.Analyse, z.Angaben)
            && Fragen(v, z.Id) is { Count: <= HoechstensFragen } fragen && fragen.All(f => f.Frage.Length is > 0 and <= 6 * LaengsteFrage && KiDienst.IstModell(f.Modell) && KiDienst.Stimmig(f.Antwort, f.Angaben, z.Angaben)))
        && v.Lies("SELECT modell FROM ki_uebertragung WHERE modell IS NOT NULL UNION SELECT modell FROM ki_hinweis", r => r.GetString(0)).All(KiDienst.IstModell)
        && Alle(v, akteId).Count >= 0; // Baut jedes Bild einmal

    // ---------- Gemeinsames ----------

    private async Task Einzeln(long akteId, string regelId, Func<Task> arbeit)
    {
        if (db.IstDemo && !FuelltDemo) throw new Abgelehnt(409, "Im Demo-Modus ist die KI-Analyse gesperrt.");
        using var _ = schlange.Merke((db.Datei, akteId, regelId));
        await schlange.Einzeln.WaitAsync();
        try { await arbeit(); }
        finally { schlange.Einzeln.Release(); }
    }

    private Akte Pruefe(SqliteConnection v, long akteId)
    {
        var akte = Aktenablage.Hole(v, akteId);
        if (akte.Stand == Aktenstand.Abgeschlossen) throw Abgeschlossen();
        if (!akte.KiAnalyseErlaubt) throw new Abgelehnt(409, "Für diesen Kunden ist keine Zustimmung zur KI-Analyse bestätigt.");
        if (!ablage.Vorhanden) throw new Abgelehnt(409, "Bitte zuerst den Schlüssel für den KI-Dienst eintragen.");
        return akte;
    }

    private static Ergebnis? Befund(SqliteConnection v, long akteId, string regelId)
    {
        Aktenablage.Hole(v, akteId);
        return Bewertungen.Aktuelle(v, akteId)?.Ergebnisse.FirstOrDefault(e => e.Regel.Id == regelId && Angaben.Moeglich(e));
    }

    private Angabenquelle Quelle(SqliteConnection v, Akte akte) => new(akte.Name, Importe.Daten(v, akte.Id), satz, liste.Namen);

    private Angabenbild Bilde(SqliteConnection v, Akte akte, string regelId, IReadOnlySet<string> freigegeben)
    {
        var befund = Befund(v, akte.Id, regelId) ?? throw new Abgelehnt(404, "Zu diesem Befund gibt es keine KI-Analyse.");
        if (!satz.Regeln.Any(r => r.Id == regelId && r.Ereignis is not null)) throw new Abgelehnt(409, "Die App kennt diese Regel nicht mehr. Bitte die Akte neu bewerten.");
        return Angaben.Bilde(befund, Quelle(v, akte), freigegeben);
    }

    private (Zeile Zeile, IReadOnlyList<Fragerunde> Verlauf, IReadOnlyList<Ersatz> Namen, Fragevorschau Vorschau) Bilde(SqliteConnection v, Akte akte, long nr, string text)
    {
        text = text.Trim();
        if (text.Length == 0) throw new Abgelehnt(409, "Bitte eine Frage eingeben.");
        if (text.Length > LaengsteFrage) throw new Abgelehnt(409, $"Eine Nachfrage darf höchstens {LaengsteFrage} Zeichen haben.");
        var zeile = Zeilen(v, akte.Id).SingleOrDefault(z => z.Id == nr) ?? throw Fehlt();
        Fragerunde[] verlauf = [.. Fragen(v, nr).Select(f => new Fragerunde(f.Frage, f.Antwort, f.Angaben))];
        if (verlauf.Length >= HoechstensFragen) throw new Abgelehnt(409, $"Mehr als {HoechstensFragen} Nachfragen sind zu einer Analyse nicht möglich.");
        var quelle = Quelle(v, akte);
        var schutz = new Namensschutz(quelle.Kunde, quelle.Namen, quelle.Bekannte, new HashSet<string>(), zeile.Namen, quelle.Domaenen, quelle.Programme);
        var frage = schutz.Frage(text);
        var uebertragen = KiDienst.Uebertragungstext(zeile.Angaben, zeile.Analyse, verlauf, frage);
        return (zeile, verlauf, schutz.Zuordnung, new(frage, uebertragen, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uebertragen)))));
    }

    private static List<Zeile> Zeilen(SqliteConnection v, long akteId) =>
        v.Lies("SELECT id, regel_id, ki_uebertragung_id, daten_vom, angaben, namen, antwort, modell, am, uebernommen FROM ki_analyse WHERE akte_id=$1 ORDER BY regel_id",
            r => new Zeile(r.GetInt64(0), r.GetString(1), r.GetInt64(2), r.Zeit(3), Aus<Angabe[]>(r.GetString(4)), Aus<Ersatz[]>(r.GetString(5)), Aus<Analyse>(r.GetString(6)), r.GetString(7), r.Zeit(8), r.GetInt64(9) == 1), akteId);

    /// <summary>Mit Ersatznamen, die älteste zuerst.</summary>
    private static List<Fragebild> Fragen(SqliteConnection v, long nr) => v.Lies("SELECT frage, antwort, modell, am FROM ki_frage WHERE ki_analyse_id=$1 ORDER BY id", r =>
    {
        var antwort = Aus<Antworttext>(r.GetString(1));
        return new Fragebild(r.GetString(0), antwort.Antwort, antwort.Angaben, r.GetString(2), r.Zeit(3));
    }, nr);

    private static string Json<T>(T wert) => JsonSerializer.Serialize(wert, Format);
    private static T Aus<T>(string json) => JsonSerializer.Deserialize<T>(json, Format) ?? throw new JsonException();

    private void Aendern(long akteId, Func<SqliteConnection, int> arbeit) => db.Schreiben(v =>
    {
        if (Aktenablage.Hole(v, akteId).Stand == Aktenstand.Abgeschlossen) throw Abgeschlossen();
        return arbeit(v) == 1 ? 1 : throw Fehlt();
    });

    private static Abgelehnt Abgeschlossen() => new(409, "Die Akte ist abgeschlossen.");
    private static Abgelehnt Fehlt() => new(404, "Diese Analyse gibt es nicht mehr.");
    private static Abgelehnt Geaendert() => new(409, "Die Daten haben sich geändert. Bitte die neue Vorschau prüfen.");
}
