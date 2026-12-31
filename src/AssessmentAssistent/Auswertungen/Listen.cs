using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using AssessmentAssistent.Regeln;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace AssessmentAssistent.Auswertungen;

/// <summary>Support-Ende eines Produkts. Genau eines von WindowsBuild, Programm oder OfficeAufBuild sagt, woran es zu erkennen ist.</summary>
/// <param name="WindowsBuild">Dritte Stelle des Builds, zum Beispiel «20348».</param>
/// <param name="Server">Windows Server und Windows 11 teilen sich manche Builds.</param>
/// <param name="Programm">Name in der Liste der Programme, «*» steht für beliebigen Text.</param>
/// <param name="OfficeAufBuild">Microsoft 365 Apps: Der Support hängt vom Windows Server darunter ab.</param>
/// <param name="Tag">Leer, wenn der Hersteller nur den Monat nennt.</param>
public sealed record Termin(string Id, string Produkt, string? WindowsBuild, bool Server, string? Programm, string? VersionBeginnt, string? OfficeAufBuild,
    int Jahr, int Monat, int? Tag, string Hinweis, string Quelle, DateOnly GeprueftAm)
{
    private static readonly string[] Monate = ["Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember"];

    public string Anzeige => Tag is null ? $"{Monate[Monat - 1]} {Jahr}" : $"{Tag:00}.{Monat:00}.{Jahr}";

    /// <summary>Weitere Namen desselben Produkts. Microsoft führt .NET unter vier Namen.</summary>
    public IReadOnlyList<string> Auch { get; init; } = [];

    public bool Passt(string programm) => Programm is { } m && Auch.Prepend(m).Any(x => Muster.Passt(x, programm));

    public DateOnly Letzter => new(Jahr, Monat, Tag ?? DateTime.DaysInMonth(Jahr, Monat));
}

/// <summary>Bekanntes Produkt. Findet sich dazu kein Termin, sagt die App das, statt zu schweigen.</summary>
public sealed record Familie(string Name, string Programm);

/// <summary>Dienste und Aufgaben, die Microsoft für VDI zum Abschalten vorschlägt.</summary>
public sealed record Ballastliste(IReadOnlyList<string> Dienste, IReadOnlyList<string> Aufgaben, string Quelle, DateOnly GeprueftAm);

/// <summary>Rolle in Entra ID mit hohen Rechten.</summary>
public sealed record Rolle(string Id, string Name);

/// <summary>Bedeutung eines Codes in einem Ereignis.</summary>
/// <param name="Titel">Mögliche Ursache in wenigen Worten. Leer bei Bluescreens und Abstürzen, dort genügt der Name.</param>
/// <param name="Schritte">Erfahrungswert fleXunite, sonst stünde dort die Massnahme der Regel.</param>
public sealed record Codeeintrag(string Art, string Code, string Name, string Text, string Quelle, DateOnly GeprueftAm, string Titel, IReadOnlyList<string> Schritte)
{
    public const string Bluescreen = "bluescreen", Absturz = "absturz", Neustart = "neustart", Dienst = "dienst", Richtlinie = "richtlinie", Einstellung = "einstellung", Netzanmeldung = "netzanmeldung", Defender = "defender";
    internal static readonly string[] Neustartarten = ["Bluescreen", "Einschaltknopf", "keine Angabe"];

    /// <summary>Eigene Schritte für gewöhnliche Server, wo die üblichen vom Image oder vom Wartungsmodus sprechen.</summary>
    [JsonIgnore]
    public IReadOnlyList<string>? SchritteServer { get; init; }

    public Codeeintrag FuerServer()
    {
        static string Server(string text) => text.Replace("Worker", "Server", StringComparison.Ordinal); // «des Workers» und «dem Worker» passen auch für Server
        return this with { Titel = Server(Titel), Text = Server(Text), Schritte = [.. (SchritteServer ?? Schritte).Select(Server)] };
    }
}

/// <summary>Geprüfte Angaben der Hersteller, die keine Regel sind. Ein Fehler darin verhindert den Start: Die Listen kommen mit der App.</summary>
public sealed partial record Listen(IReadOnlyList<Termin> Termine, IReadOnlyList<Familie> OhneTermin, Ballastliste Ballast)
{
    private const string Terminliste = "support-ende.yaml", Ballastdatei = "ballast.yaml", Rollendatei = "entra-rollen.yaml", Codedatei = "codes.yaml", Aufgabendatei = "aufgaben.yaml";

    [JsonIgnore]
    public IReadOnlyList<Rolle> HoheRollen { get; private init; } = [];
    [JsonIgnore]
    public IReadOnlyDictionary<string, string> Rollennamen => HoheRollen.ToDictionary(r => r.Id, r => r.Name);
    [JsonIgnore]
    public DateOnly RollenGeprueftAm { get; private init; }
    [JsonIgnore]
    public string RollenQuelle { get; private init; } = "";

    /// <summary>Erläutert nur. Deshalb steht die Liste nicht in der Bewertung und gilt auch für Bewertungen von früher.</summary>
    [JsonIgnore]
    public IReadOnlyList<Codeeintrag> Codes { get; private init; } = [];

    /// <summary>Wozu die App Befunde zusammenfasst. Gilt wie die Codes auch für Bewertungen von früher.</summary>
    [JsonIgnore]
    public IReadOnlyList<Aufgabenvorlage> Aufgaben { get; private init; } = [];

    /// <summary>Windows schreibt denselben Code mit und ohne führende Nullen.</summary>
    public Codeeintrag? Code(string art, string code) => Schluessel(art, code) is { } gesucht ? Codes.FirstOrDefault(c => c.Art == art && Schluessel(art, c.Code) == gesucht) : null;

    /// <summary>Leer, wenn der Code nicht die Form hat, in der Windows Codes dieser Art schreibt.</summary>
    private static string? Schluessel(string art, string code) => art switch
    {
        Codeeintrag.Neustart => Codeeintrag.Neustartarten.Contains(code) ? code : null,
        Codeeintrag.Dienst or Codeeintrag.Richtlinie => int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n.ToString(CultureInfo.InvariantCulture) : null,
        _ => Codezahl(code)?.ToString(CultureInfo.InvariantCulture),
    };

    private static ulong? Codezahl(string code) => code.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && ulong.TryParse(code.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var z) ? z : null;

    public static Listen Laden(string ordner)
    {
        var termine = Lies(ordner, Terminliste, w =>
        {
            var f = Felder(w, "termine", "ohne_termin");
            var alle = Eintraege(f, "termine").Select(LiesTermin).ToArray();
            if (alle.GroupBy(t => t.Id).FirstOrDefault(g => g.Count() > 1) is { } doppelt) throw new InvalidDataException($"{doppelt.Key}: ID ist doppelt");
            return (alle, Eintraege(f, "ohne_termin").Select(e => { var x = Felder(e, "name", "programm"); return new Familie(Pflicht(x, "name"), Pflicht(x, "programm")); }).ToArray());
        });
        var ballast = Lies(ordner, Ballastdatei, w =>
        {
            var f = Felder(w, "dienste", "aufgaben", "quelle", "stand_der_quelle");
            return new Ballastliste(Texte(f, "dienste"), Texte(f, "aufgaben"), LiesQuelle(f), Datum(f));
        });
        var (rollen, am, quelle) = Lies(ordner, Rollendatei, w =>
        {
            var f = Felder(w, "rollen", "quelle", "stand_der_quelle");
            Rolle[] alle = [.. Eintraege(f, "rollen").Select(e => { var x = Felder(e, "id", "name"); return new Rolle(Kennung(Pflicht(x, "id")), Pflicht(x, "name")); })];
            if (alle.GroupBy(r => r.Id).FirstOrDefault(g => g.Count() > 1) is { } doppelt) throw new InvalidDataException($"{doppelt.Key}: ID ist doppelt");
            return (alle, Datum(f), LiesQuelle(f));
        });
        return new(termine.alle, termine.Item2, ballast) { HoheRollen = rollen, RollenGeprueftAm = am, RollenQuelle = quelle, Codes = Lies(ordner, Codedatei, LiesCodes), Aufgaben = Lies(ordner, Aufgabendatei, LiesAufgaben) };
    }

    private static Aufgabenvorlage[] LiesAufgaben(YamlMappingNode w)
    {
        Aufgabenvorlage[] alle = [.. Eintraege(Felder(w, "aufgaben"), "aufgaben").Select(e =>
        {
            var f = Felder(e, "id", "titel", "wendung", "regeln", "aufwand", "schritte", "schritte_server");
            var id = Pflicht(f, "id");
            try
            {
                Aufwand? aufwand = Text(f, "aufwand") switch { null => null, "klein" => Aufwand.Klein, "mittel" => Aufwand.Mittel, "gross" => Aufwand.Gross, var fremd => throw new InvalidDataException($"Unbekannter Aufwand: {fremd}") };
                return new Aufgabenvorlage(id, Pflicht(f, "titel"), Text(f, "wendung"), Texte(f, "regeln"), aufwand, Texte(f, "schritte") is { Length: > 0 } s ? s : throw new InvalidDataException("Schritte fehlen")) { SchritteServer = f.ContainsKey("schritte_server") ? Texte(f, "schritte_server") : [] };
            }
            catch (InvalidDataException x) { throw new InvalidDataException($"{id}: {x.Message}"); }
        })];
        if (alle.GroupBy(a => a.Id).FirstOrDefault(g => g.Count() > 1) is { } doppelt) throw new InvalidDataException($"{doppelt.Key}: ID ist doppelt");
        return alle.SelectMany(a => a.Regeln).GroupBy(r => r).FirstOrDefault(g => g.Count() > 1) is { } zweimal ? throw new InvalidDataException($"{zweimal.Key} gehört zu zwei Aufgaben") : alle;
    }

    private static Codeeintrag[] LiesCodes(YamlMappingNode w)
    {
        Codeeintrag[] alle = [.. Eintraege(Felder(w, "codes"), "codes").Select(e =>
        {
            var f = Felder(e, "art", "code", "name", "titel", "text", "schritte", "schritte_server", "quelle", "stand_der_quelle");
            var code = Pflicht(f, "code");
            try
            {
                var art = Pflicht(f, "art");
                var alt = art is Codeeintrag.Bluescreen or Codeeintrag.Absturz;
                if (!alt && art is not (Codeeintrag.Neustart or Codeeintrag.Dienst or Codeeintrag.Richtlinie or Codeeintrag.Einstellung or Codeeintrag.Netzanmeldung or Codeeintrag.Defender)) throw new InvalidDataException($"Unbekannte Art: {art}");
                if (Schluessel(art, code) is null) throw new InvalidDataException(art switch
                {
                    Codeeintrag.Neustart => "Code ist keine Angabe zu einem Neustart",
                    Codeeintrag.Dienst or Codeeintrag.Richtlinie => "Code braucht die Form 1069",
                    _ => "Code braucht die Form 0x9F",
                });
                return new Codeeintrag(art, code, Pflicht(f, "name"), Pflicht(f, "text"), LiesQuelle(f), Datum(f), alt ? Text(f, "titel") ?? "" : Pflicht(f, "titel"), alt && !f.ContainsKey("schritte") ? [] : Texte(f, "schritte")) { SchritteServer = f.ContainsKey("schritte_server") ? Texte(f, "schritte_server") : null };
            }
            catch (InvalidDataException x) { throw new InvalidDataException($"{code}: {x.Message}"); }
        })];
        return alle.GroupBy(c => (c.Art, Schluessel(c.Art, c.Code))).FirstOrDefault(g => g.Count() > 1) is { } doppelt ? throw new InvalidDataException($"{doppelt.Last().Code}: Code ist doppelt") : alle;
    }

    /// <summary>Einträge und fest eingebaute Angaben, deren Stand der Quelle länger als die Warnfrist zurückliegt.</summary>
    public IReadOnlyList<string> Veraltet(DateOnly heute, int warnfristTage) =>
        [.. Termine.Select(t => (t.Id, t.GeprueftAm)).Concat([("Liste Ballast", Ballast.GeprueftAm), ("Rollen Entra ID", GeprueftAm: RollenGeprueftAm), .. Codes.Select(c => ("Liste Fehlercodes", c.GeprueftAm)).OrderBy(c => c.GeprueftAm).Take(1), ("Voraussetzungen Teams", TeamsEdge.GeprueftAm), ("Quellen Betrieb", Betrieb.GeprueftAm)])
            .Where(x => heute.DayNumber - x.GeprueftAm.DayNumber > warnfristTage).Select(x => x.Item1)];

    private static Termin LiesTermin(YamlMappingNode knoten)
    {
        var id = knoten.Children.TryGetValue("id", out var k) && k is YamlScalarNode { Value: { Length: > 0 } wert } ? wert : throw new InvalidDataException("Feld fehlt: id");
        try
        {
            var f = Felder(knoten, "id", "produkt", "windows_build", "server", "programm", "programm_auch", "version_beginnt", "office_auf_build", "termin", "hinweis", "quelle", "stand_der_quelle");
            var (build, programm, office) = (Text(f, "windows_build"), Text(f, "programm"), Text(f, "office_auf_build"));
            if (new[] { build, programm, office }.Count(x => x is not null) != 1) throw new InvalidDataException("Genau eines von windows_build, programm und office_auf_build ist nötig");
            if (Terminform().Match(Pflicht(f, "termin")) is not { Success: true } m || !DateOnly.TryParseExact(m.Value.Length == 7 ? m.Value + "-01" : m.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tag))
                throw new InvalidDataException("Termin braucht die Form 2027-03 oder 2027-03-31");
            return new(id, Pflicht(f, "produkt"), build, Text(f, "server") == "true", programm, Text(f, "version_beginnt"), office,
                tag.Year, tag.Month, m.Value.Length == 7 ? null : tag.Day, Text(f, "hinweis") ?? "", LiesQuelle(f), Datum(f))
            { Auch = !f.ContainsKey("programm_auch") ? [] : programm is null ? throw new InvalidDataException("programm_auch braucht programm") : Texte(f, "programm_auch") };
        }
        catch (InvalidDataException e) { throw new InvalidDataException($"{id}: {e.Message}"); }
    }

    internal static T Lies<T>(string ordner, string datei, Func<YamlMappingNode, T> lesen)
    {
        try
        {
            var strom = new YamlStream();
            strom.Load(new StringReader(File.ReadAllText(Path.Combine(ordner, datei))));
            return lesen(strom.Documents is [{ RootNode: YamlMappingNode w }] ? w : throw new InvalidDataException("Datei ist nicht lesbar"));
        }
        catch (Exception e) when (e is InvalidDataException or YamlException) { throw new InvalidDataException($"{datei}: {e.Message}", e); }
    }

    [GeneratedRegex(@"^[0-9]{4}-[0-9]{2}(-[0-9]{2})?\z")]
    private static partial Regex Terminform();

    internal static Dictionary<string, YamlNode> Felder(YamlMappingNode knoten, params string[] erlaubt)
    {
        var f = knoten.Children.ToDictionary(c => (c.Key as YamlScalarNode)?.Value ?? "?", c => c.Value);
        return f.Keys.FirstOrDefault(n => !erlaubt.Contains(n)) is { } fremd ? throw new InvalidDataException($"Unbekanntes Feld: {fremd}") : f;
    }

    internal static string? Text(Dictionary<string, YamlNode> f, string feld) => f.GetValueOrDefault(feld) is YamlScalarNode { Value: { Length: > 0 } wert } ? wert.Trim() : null;
    internal static string Pflicht(Dictionary<string, YamlNode> f, string feld) => Text(f, feld) ?? throw new InvalidDataException($"Feld fehlt: {feld}");
    internal static IEnumerable<YamlMappingNode> Eintraege(Dictionary<string, YamlNode> f, string feld) =>
        f.GetValueOrDefault(feld) is YamlSequenceNode s ? s.Children.Select(c => c as YamlMappingNode ?? throw new InvalidDataException($"{feld}: Eintrag ist nicht lesbar")) : throw new InvalidDataException($"Feld fehlt: {feld}");
    internal static string[] Texte(Dictionary<string, YamlNode> f, string feld) =>
        f.GetValueOrDefault(feld) is YamlSequenceNode s ? [.. s.Children.Select(c => (c as YamlScalarNode)?.Value ?? throw new InvalidDataException($"{feld}: Eintrag ist nicht lesbar"))] : throw new InvalidDataException($"Feld fehlt: {feld}");

    private static string Kennung(string id) => Guid.TryParseExact(id, "D", out var g) && g.ToString() == id ? id : throw new InvalidDataException($"{id}: ID ist keine Kennung in Kleinbuchstaben");

    internal static string LiesQuelle(Dictionary<string, YamlNode> f)
    {
        var quelle = Pflicht(f, "quelle");
        return Uri.TryCreate(quelle, UriKind.Absolute, out var a) && a.Scheme == Uri.UriSchemeHttps ? quelle : throw new InvalidDataException("Quelle ist keine https-Adresse");
    }

    internal static DateOnly Datum(Dictionary<string, YamlNode> f, string feld = "stand_der_quelle") =>
        DateOnly.TryParseExact(Pflicht(f, feld), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d
            : throw new InvalidDataException($"{(feld == "stand_der_quelle" ? "Stand der Quelle" : feld)} ist kein Datum in der Form 2026-12-26");
}
