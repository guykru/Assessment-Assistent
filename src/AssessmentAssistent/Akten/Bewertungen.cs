using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using AssessmentAssistent.Auswertungen;
using AssessmentAssistent.Import;
using AssessmentAssistent.Regeln;
using AssessmentAssistent.Sicherheit;
using Microsoft.Data.Sqlite;

namespace AssessmentAssistent.Akten;

/// <param name="RegelnSha256">Prüfsumme über den Inhalt aller Regeln. Der Regelstand allein ist nur ein Name.</param>
/// <param name="Grenzwerte">Schwellen der Auswertungen. Leer bei Bewertungen von früher, dann gelten die Einstellungen.</param>
public sealed record Bewertung(long Id, DateTime Am, string Regelstand, string RegelnSha256, Schwellen Schwellen, Grenzwerte? Grenzwerte, IReadOnlyList<Ergebnis> Ergebnisse)
{
    /// <summary>Termine und Ballast vom Tag der Bewertung. Leer bei Bewertungen von früher, dann gelten die mitgelieferten.</summary>
    public Listen? Listen { get; init; }

    /// <summary>Was die Prüfung der Programme ergab. Leer bei Bewertungen von früher.</summary>
    public Programmbild? Programme { get; init; }
}

/// <summary>Eine gespeicherte Bewertung ändert sich nie. Neue Regeln, Listen oder Schwellen wirken erst mit der nächsten.</summary>
public sealed class Bewertungen(Datenbank db)
{
    internal static readonly JsonSerializerOptions Format = new() { Converters = { new JsonStringEnumConverter() } };

    internal const string Fehlt = "Zuerst ein ZIP importieren. Bewerten lassen sich Worker, Server, Active Directory und Entra ID.";

    public Bewertung Bewerten(long akteId, Regelsatz satz) => db.Schreiben(v => Bewerten(v, akteId, satz));

    internal static Bewertung Bewerten(SqliteConnection v, long akteId, Regelsatz satz)
    {
        var stand = Aktenablage.Hole(v, akteId).Stand;
        if (stand == Aktenstand.Abgeschlossen) throw new Abgelehnt(409, "Die Akte ist abgeschlossen und wird nicht neu bewertet.");
        var systeme = Importe.Daten(v, akteId);
        if (!Importe.Bewertbar(v, akteId)) throw new Abgelehnt(409, Fehlt);
        // Bis App 0.1.22 blieb eine Akte ohne Worker auf «Import offen»
        if (stand == Aktenstand.ImportOffen) v.Fuehre("UPDATE akte SET stand=$1 WHERE id=$2", nameof(Aktenstand.InBewertung), akteId);

        var (am, schwellen, grenzwerte) = (DateTime.UtcNow, Einstellungen.Lesen(v), Einstellungen.Grenzwerte(v));
        var ergebnisse = Bewerter.Bewerte(satz, systeme, schwellen);
        Programmbild? programme = null;
        if (satz.Programme is { } grundlage)
        {
            var (zuProgrammen, bild) = Programmpruefung.Pruefe(grundlage.Produkte, grundlage.Liste, grundlage.Pruefsumme, systeme, grenzwerte.LueckenTage);
            (ergebnisse, programme) = ([.. ergebnisse, .. zuProgrammen], bild);
        }
        var summe = Pruefsumme(satz);
        var id = v.Einfuegen("INSERT INTO bewertung(akte_id, am, regelstand, regeln_sha256, schwellen, grenzwerte, listen, programme) VALUES($1, $2, $3, $4, $5, $6, $7, $8)",
            akteId, am.AlsText(), satz.Stand, summe, JsonSerializer.Serialize(schwellen), JsonSerializer.Serialize(grenzwerte), satz.Listen is { } listen ? JsonSerializer.Serialize(listen) : null, programme is null ? null : JsonSerializer.Serialize(programme, Format));
        foreach (var e in ergebnisse)
            v.Fuehre("INSERT INTO ergebnis(bewertung_id, regel_id, inhalt) VALUES($1, $2, $3)", id, e.Regel.Id, JsonSerializer.Serialize(e, Format));
        // Die App zeigt nur die letzte. Frühere nennen Werte und Konten, die nach einem neuen Import nicht mehr gelten.
        v.Fuehre("DELETE FROM bewertung WHERE akte_id=$1 AND id<>$2", akteId, id);
        Bearbeitungen.Abgleichen(v, akteId);
        Behebungen.MerkeBehoben(v, akteId, ergebnisse, systeme, satz.Ausnahmen, schwellen, am);
        return new Bewertung(id, am, satz.Stand, summe, schwellen, grenzwerte, ergebnisse) { Listen = satz.Listen, Programme = programme };
    }

    private static string Pruefsumme(Regelsatz satz) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { satz.Regeln, satz.Ausnahmen, satz.HoheRollen }, Format)));

    /// <summary>Ein Satz, wenn eine neue Bewertung andere Regeln, Listen oder Schwellen nutzen würde. Sonst leer.</summary>
    /// <param name="schwellen">Die heutigen Einstellungen. Die Warnfrist und das Alter der Sicherheitsliste ändern keinen Befund.</param>
    public static string? Veraltet(Bewertung? b, Regelsatz satz, Schwellen? schwellen = null, Grenzwerte? grenzwerte = null)
    {
        if (b is null) return null;
        var teile = new List<string>();
        if (b.RegelnSha256 != Pruefsumme(satz)) teile.Add("haben sich die Regeln geändert" + (b.Regelstand == satz.Stand ? "" : $" (Stand {b.Regelstand}, jetzt {satz.Stand})"));
        if (b.Listen is { } damals && satz.Listen is { } heute && JsonSerializer.Serialize(damals) != JsonSerializer.Serialize(heute)) teile.Add("haben sich die Listen der Hersteller geändert");
        if (schwellen is not null && schwellen with { WarnfristTage = b.Schwellen.WarnfristTage } != b.Schwellen || grenzwerte is not null && b.Grenzwerte is { } grenze && grenzwerte with { ListeTage = grenze.ListeTage } != grenze)
            teile.Add("haben sich Schwellen in den Einstellungen geändert");
        if (satz.Programme?.Liste is { } liste && (b.Programme?.ListeVom is not { } vom || liste.Erstellt > vom)) teile.Add($"gibt es eine neuere Sicherheitsliste (vom {liste.Erstellt.ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)})");
        return teile.Count == 0 ? null : $"Seit dieser Bewertung {Fazit.Aufzaehlung(teile)}.";
    }

    /// <summary>Die letzte Bewertung, geordnet nach Regel-ID.</summary>
    public Bewertung? Aktuelle(long akteId)
    {
        using var v = db.Oeffnen();
        return Aktuelle(v, akteId);
    }

    internal static Bewertung? Aktuelle(SqliteConnection v, long akteId) =>
        v.Lies("SELECT id, am, regelstand, regeln_sha256, schwellen, grenzwerte, listen, programme FROM bewertung WHERE akte_id=$1 ORDER BY id DESC LIMIT 1",
            r => new Bewertung(r.GetInt64(0), r.Zeit(1), r.GetString(2), r.GetString(3), JsonSerializer.Deserialize<Schwellen>(r.GetString(4))!, r.IsDBNull(5) ? null : JsonSerializer.Deserialize<Grenzwerte>(r.GetString(5)),
                v.Lies("SELECT inhalt FROM ergebnis WHERE bewertung_id=$1 ORDER BY regel_id",
                    e => JsonSerializer.Deserialize<Ergebnis>(e.GetString(0), Format)!, r.GetInt64(0)))
            { Listen = LiesListen(r, 6), Programme = LiesProgramme(r, 7) }, akteId).SingleOrDefault();

    /// <summary>Nur die Listen, ohne alle Ergebnisse zu lesen.</summary>
    public Listen? Listen(long akteId)
    {
        using var v = db.Oeffnen();
        return v.Lies("SELECT listen FROM bewertung WHERE akte_id=$1 ORDER BY id DESC LIMIT 1", r => LiesListen(r, 0), akteId).SingleOrDefault();
    }

    /// <summary>Nur das Ergebnis zu den Programmen, ohne alle Ergebnisse zu lesen.</summary>
    public Programmbild? Programme(long akteId)
    {
        using var v = db.Oeffnen();
        return v.Lies("SELECT programme FROM bewertung WHERE akte_id=$1 ORDER BY id DESC LIMIT 1", r => LiesProgramme(r, 0), akteId).SingleOrDefault();
    }

    private static Programmbild? LiesProgramme(SqliteDataReader r, int spalte) => r.IsDBNull(spalte) ? null : JsonSerializer.Deserialize<Programmbild>(r.GetString(spalte), Format);
    private static Listen? LiesListen(SqliteDataReader r, int spalte) => r.IsDBNull(spalte) ? null : JsonSerializer.Deserialize<Listen>(r.GetString(spalte));
}
