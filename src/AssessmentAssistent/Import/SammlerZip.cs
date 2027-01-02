using System.Buffers;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Import;

/// <param name="Dateien">Alle Dateien ausser der Liste der Prüfsummen, Pfade mit Schrägstrich.</param>
public sealed record ZipInhalt(string Sha256, string Modus, DateTime Beginn, int Tage, bool Administrator,
    IReadOnlyList<SystemDaten> Systeme, IReadOnlyDictionary<string, byte[]> Dateien)
{
    /// <summary>Nur einzelne Bereiche, nach einem Auftrag der App. Alles andere in der Akte bleibt.</summary>
    public bool Kontrolle { get; init; }
}

/// <summary>
/// Liest ein ZIP des Sammlers, Format 1 bis 4. Format 2 stammt vom zentralen Lesen und nennt zu jedem System die Rolle. In Format 3 steht der eigene Server zweimal: als Verwaltungsserver und als Server oder Worker. Format 4 ist eine Kontrolle und enthält nur einzelne Bereiche. Alles bleibt im Speicher, nichts wird entpackt.
/// Die Prüfsummen zeigen Übertragungsfehler. Gegen absichtliche Änderungen schützen sie nicht.
/// </summary>
public static class SammlerZip
{
    /// <summary>Entpackt, in Bytes. Das grösste, was Sammler bis 1.16 schrieben, waren Berichte zu Gruppenrichtlinien mit wenigen MB.</summary>
    public const int GroessteDatei = 64_000_000;

    /// <summary>Länge eines einzelnen Textes, in Bytes. Der Sammler schreibt höchstens Werte der Registry und Meldungen von Windows.</summary>
    public const int LaengsterWert = 100_000;

    private const int Format = 4;
    internal const int Kontrollformat = 4;
    private const string Summenliste = "pruefsummen.txt", NichtImportiert = "Das ZIP wurde nicht importiert.";
    public static readonly IReadOnlyList<string> Modi = ["Worker", "Verwaltungsserver", "EntraId"];
    /// <summary>Was ein System sein kann. «Server» ist kein Modus: Ein Server ohne Citrix kommt nur über das zentrale Lesen in die Akte.</summary>
    public static readonly IReadOnlyList<string> Rollen = [.. Modi, "Server"];
    private static readonly string[] Staende = [Bereichsstand.Gelesen, Bereichsstand.Teilweise, Bereichsstand.NichtGelesen];

    public static ZipInhalt Lesen(Stream zip, long maxBytes = 256_000_000, int maxDateien = 20_000)
    {
        var rest = maxBytes;
        var roh = LiesAlles(zip, ref rest);
        var dateien = Entpacken(roh, maxBytes, maxDateien);
        if (!dateien.ContainsKey("sammler.json") || !dateien.Remove(Summenliste, out var liste)) throw KeinSammlerZip();
        PruefeSummen(dateien, liste);

        var kopf = Json(dateien, "sammler.json");
        var (format, modus, beginn, tage, admin) = Auswerten("sammler.json", () =>
        {
            var f = kopf.GetProperty("Format").GetInt32();
            if (f > Format)
                throw new Abgelehnt(400, "Dieses ZIP stammt von einem neueren Sammler. Bitte die App aktualisieren.");
            var m = kopf.GetProperty("Modus").GetString();
            return Modi.Contains(m) && (f < 2 || m == "Verwaltungsserver" || f == 4 && m == "EntraId") ? (f, m!, kopf.GetProperty("Beginn").GetDateTimeOffset().DateTime, kopf.GetProperty("Tage").GetInt32(), kopf.GetProperty("Administrator").GetBoolean())
                : throw new FormatException();
        });
        return new(Convert.ToHexString(SHA256.HashData(roh)), modus, beginn, tage, admin, LiesSysteme(dateien, modus, format), dateien) { Kontrolle = format == Kontrollformat };
    }

    private static Dictionary<string, byte[]> Entpacken(byte[] roh, long maxBytes, int maxDateien)
    {
        try
        {
            using var archiv = new ZipArchive(new MemoryStream(roh), ZipArchiveMode.Read);
            if (archiv.Entries.Count > maxDateien) throw ZuGross();
            var dateien = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var eintrag in archiv.Entries)
            {
                var pfad = Pfad(eintrag.FullName);
                if (pfad.EndsWith('/')) continue; // Ordner
                using var s = eintrag.Open();
                if (!dateien.TryAdd(pfad, LiesAlles(s, ref maxBytes, GroessteDatei))) throw UnzulaessigerPfad();
            }
            return dateien;
        }
        catch (InvalidDataException) { throw KeinSammlerZip(); }
    }

    /// <summary>Zählt die gelesenen Bytes selbst: Die Grössenangabe im ZIP kann falsch sein.</summary>
    private static byte[] LiesAlles(Stream s, ref long rest, long hoechstens = long.MaxValue)
    {
        using var ziel = new MemoryStream();
        var puffer = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            int n;
            while ((n = s.Read(puffer)) > 0)
            {
                if ((rest -= n) < 0 || ziel.Length + n > hoechstens) throw ZuGross();
                ziel.Write(puffer, 0, n);
            }
        }
        finally { ArrayPool<byte>.Shared.Return(puffer); }
        return ziel.ToArray();
    }

    // Compress-Archive schreibt unter PowerShell 5.1 umgekehrte Schrägstriche.
    private static string Pfad(string name)
    {
        var pfad = name.Replace('\\', '/');
        return pfad.StartsWith('/') || pfad.Contains(':') || pfad.Split('/').Contains("..") ? throw UnzulaessigerPfad() : pfad;
    }

    private static void PruefeSummen(Dictionary<string, byte[]> dateien, byte[] liste)
    {
        var offen = new HashSet<string>(dateien.Keys, StringComparer.OrdinalIgnoreCase);
        using var zeilen = new StreamReader(new MemoryStream(liste), Encoding.UTF8);
        while (zeilen.ReadLine() is { } zeile)
        {
            if (string.IsNullOrWhiteSpace(zeile)) continue;
            if (zeile.Split("  ", 2) is not [var summe, var name]) throw NichtLesbar(Summenliste);
            var pfad = Pfad(name.Trim());
            if (!dateien.TryGetValue(pfad, out var inhalt)) throw new Abgelehnt(400, $"Die Datei {pfad} fehlt im ZIP. {NichtImportiert}");
            if (!summe.Equals(Convert.ToHexString(SHA256.HashData(inhalt)), StringComparison.OrdinalIgnoreCase))
                throw new Abgelehnt(400, $"Die Prüfsumme von {pfad} stimmt nicht. {NichtImportiert}");
            offen.Remove(pfad);
        }
        if (offen.Count > 0) throw new Abgelehnt(400, $"Für {offen.Order(StringComparer.Ordinal).First()} fehlt die Prüfsumme. {NichtImportiert}");
    }

    private static List<SystemDaten> LiesSysteme(Dictionary<string, byte[]> dateien, string modus, int format)
    {
        const string datei = "bereiche.json";
        var json = Json(dateien, datei);
        var zeilen = Auswerten(datei, () => Eintraege(json).Select(e => (
            System: PflichtText(e, "System"), Bereich: PflichtText(e, "Bereich"),
            Rolle: format < 2 ? modus : PflichtText(e, "Rolle") is var r && (r == "EntraId") == (modus == "EntraId") && Rollen.Contains(r) ? r : throw new FormatException(),
            Stand: new Bereichsstand(PflichtText(e, "Status") is var s && Staende.Contains(s) ? s : throw new FormatException(),
                Wahl(e, "Grund")?.GetString() ?? "",
                [.. Wahl(e, "NichtLesbar") is { } n ? Eintraege(n).Select(x => x.GetString() ?? throw new FormatException()) : []]))).ToList());
        if (zeilen.Count == 0) throw NichtLesbar(datei);

        var systeme = new List<SystemDaten>();
        foreach (var gruppe in zeilen.GroupBy(z => z.System, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            string[] rollen = [.. gruppe.Select(z => z.Rolle).Distinct().Order(StringComparer.Ordinal)];
            if (rollen.Length > 1 && (format < 3 || rollen.Count(r => r != "Verwaltungsserver") > 1)) throw NichtLesbar(datei);
            // Beide Rollen teilen sich einen Ordner. Ein Bereich gehört deshalb nur zu einer.
            if (gruppe.DistinctBy(z => z.Bereich).Count() < gruppe.Count()) throw NichtLesbar(datei);
            foreach (var rolle in rollen)
            {
                var bereiche = new Dictionary<string, Bereichsstand>();
                var daten = new Dictionary<string, JsonElement>();
                foreach (var (_, bereich, _, stand) in gruppe.Where(z => z.Rolle == rolle))
                {
                    bereiche.Add(bereich, stand);
                    var pfad = DatenPfad(gruppe.Key, bereich);
                    if (stand.Status != Bereichsstand.NichtGelesen && dateien.ContainsKey(pfad)) daten[bereich] = Json(dateien, pfad);
                }
                systeme.Add(new(gruppe.Key, rolle, bereiche, daten));
            }
        }
        return systeme;
    }

    // Eine Liste mit einem Eintrag schreibt PowerShell 5.1 teils ohne Klammern.
    private static IEnumerable<JsonElement> Eintraege(JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray() : [e];

    private static JsonElement? Wahl(JsonElement e, string feld) =>
        e.TryGetProperty(feld, out var wert) && wert.ValueKind != JsonValueKind.Null ? wert : null;

    private static string PflichtText(JsonElement e, string feld) =>
        e.GetProperty(feld).GetString() is { Length: > 0 } text ? text : throw new FormatException();

    private static JsonElement Json(Dictionary<string, byte[]> dateien, string pfad)
    {
        if (!dateien.TryGetValue(pfad, out var bytes)) throw NichtLesbar(pfad);
        var json = Auswerten(pfad, () => Json(bytes));
        return Auswerten(pfad, () => ZuLang(bytes)) ? throw new Abgelehnt(400, $"Die Datei {pfad} im ZIP enthält einen ungewöhnlich langen Wert. {NichtImportiert}") : json;
    }

    /// <summary>Wirft bei einem Text, der kein gültiges Unicode ist.</summary>
    private static bool ZuLang(byte[] bytes)
    {
        var inhalt = bytes.AsSpan();
        if (inhalt.StartsWith(Encoding.UTF8.Preamble)) inhalt = inhalt[Encoding.UTF8.Preamble.Length..];
        var leser = new Utf8JsonReader(inhalt);
        while (leser.Read())
        {
            if (leser.ValueSpan.Length > LaengsterWert) return true;
            // Ein halbes Zeichen fiele sonst erst beim Bewerten auf, ohne verständlichen Grund
            if (leser.TokenType is JsonTokenType.String or JsonTokenType.PropertyName && (leser.ValueIsEscaped || !Utf8.IsValid(leser.ValueSpan))) _ = leser.GetString();
        }
        return false;
    }

    /// <summary>Set-Content -Encoding UTF8 stellt unter PowerShell 5.1 ein BOM voran.</summary>
    internal static JsonElement Json(byte[] bytes)
    {
        var inhalt = bytes.AsMemory();
        if (inhalt.Span.StartsWith(Encoding.UTF8.Preamble)) inhalt = inhalt[Encoding.UTF8.Preamble.Length..];
        using var d = JsonDocument.Parse(inhalt);
        return d.RootElement.Clone();
    }

    internal static string DatenPfad(string system, string bereich) => $"systeme/{system}/{bereich}.json";

    private static T Auswerten<T>(string datei, Func<T> lesen)
    {
        try { return lesen(); }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { throw NichtLesbar(datei); }
    }

    private static Abgelehnt NichtLesbar(string datei) => new(400, $"Die Datei {datei} im ZIP ist nicht lesbar. {NichtImportiert}");
    private static Abgelehnt KeinSammlerZip() => new(400, "Das ist kein ZIP des Sammlers.");
    private static Abgelehnt ZuGross() => new(400, "Das ZIP ist zu gross. Es wurde nicht importiert.");
    private static Abgelehnt UnzulaessigerPfad() => new(400, "Das ZIP enthält einen unzulässigen Pfad. Es wurde nicht importiert.");
}
