using System.Text.Json;
using System.Text.Json.Nodes;
using AssessmentAssistent.Auswertungen;

namespace AssessmentAssistent.Regeln;

/// <summary>
/// Leitet aus den gelesenen Einstellungen ab, was die Regeln zur Absicherung vergleichen. Reine Logik.
/// Im Zweifel «Offen» mit Grund: Was Windows ohne Eintrag tut, hängt teils von seiner Version ab.
/// </summary>
public static class Absicherung
{
    public const string Bereich = "absicherung";
    internal const string StandardUnklar = "Kein Eintrag vorhanden. Ab Windows Server 2025 gilt je nach Entstehung des Domänencontrollers ein anderer Standard";

    internal const string NichtInEntra = "LAPS soll das Kennwort in Entra ID ablegen, das System ist dort aber nicht bekannt";

    private static readonly Dictionary<string, string> Profile = new(StringComparer.OrdinalIgnoreCase) { ["Domain"] = "Domäne", ["Private"] = "Privat", ["Public"] = "Öffentlich" };
    /// <summary>Erster Build von Windows Server 2025.</summary>
    private static readonly Version Server2025 = new(10, 0, 26100);

    public static SystemDaten Ergaenze(SystemDaten s)
    {
        if (s.Bereich(Bereich) is not { ValueKind: JsonValueKind.Object } gelesen) return s;
        var daten = JsonNode.Parse(gelesen.GetRawText())!.AsObject();
        var stand = s.Bereiche[Bereich];
        daten["Smb1"] = Smb1(gelesen, stand);

        var firewall = gelesen.Feld("Firewall");
        string[] aus = firewall is { ValueKind: JsonValueKind.Object } f ? [.. f.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.False).Select(p => Profile.GetValueOrDefault(p.Name, p.Name))] : [];
        daten["FirewallAus"] = new JsonObject
        {
            ["Anzahl"] = firewall is { ValueKind: JsonValueKind.Object } ? aus.Length : Offen(Warum(stand, "Firewall")),
            ["Profile"] = new JsonArray([.. aus.Select(p => JsonValue.Create(p))]),
        };
        // Ohne Konto in Entra ID kann Windows LAPS das Kennwort dort nicht ablegen: Die Richtlinie ist da, wirkt aber nicht sicher
        if (gelesen.Text("Laps") == "Entra ID" && Schalter(s.Bereich("version").Feld("Geraet").Feld("InEntra")) == false) daten["Laps"] = Offen(NichtInEntra);
        if (gelesen.Feld("Ldap") is { ValueKind: JsonValueKind.Object } ldap)
        {
            bool? ab2025 = Version.TryParse(s.Bereich("version").Feld("Windows").Feld("Build").Text(), out var build) ? build >= Server2025 : null;
            daten["LdapSignatur"] = Signatur(ldap, ab2025);
            // Vor 2025 heisst kein Eintrag: nie
            daten["Kanalbindung"] = Zahl(ldap, "Kanalbindung") is { } bindung ? bindung : ab2025 == false ? 0 : Offen(StandardUnklar);
        }
        else daten["LdapSignatur"] = daten["Kanalbindung"] = null;
        if (daten["LdapSignatur"] is null && stand.NichtLesbar.Contains("Ldap")) (daten["LdapSignatur"], daten["Kanalbindung"]) = (Offen(Warum(stand, "Ldap")), Offen(Warum(stand, "Ldap")));
        return s with { Daten = new Dictionary<string, JsonElement>(s.Daten) { [Bereich] = JsonSerializer.SerializeToElement(daten) } };
    }

    /// <summary>Nur wenn der Dienst SMB 1 annimmt und der Teil von Windows installiert ist. Auf manchen Systemen steht die Einstellung auf «ein», obwohl der Teil fehlt.</summary>
    private static JsonNode Smb1(JsonElement gelesen, Bereichsstand stand)
    {
        var (dienst, teil) = (Schalter(gelesen.Feld("SmbServer").Feld("Smb1")), Schalter(gelesen.Feld("Smb1Teil")));
        if (dienst == false || teil == false) return "Nein";
        if (dienst == true && teil == true) return "Ja";
        return Offen(Warum(stand, dienst is null ? "SmbServer" : "Smb1Teil"));
    }

    /// <summary>Die Einstellung von Windows Server 2025 gilt auch dort zuerst. Auf älteren Systemen kennt Windows sie nicht.</summary>
    private static JsonNode Signatur(JsonElement ldap, bool? ab2025)
    {
        if (Zahl(ldap, "Integritaet") == 2) return "Ja";
        if (ab2025 == false) return "Nein";
        return Zahl(ldap, "Erzwungen") switch { 1 => "Ja", 0 => "Nein", _ => Offen(StandardUnklar) };
    }

    private static string Warum(Bereichsstand stand, string teil) => stand.NichtLesbar.Contains(teil) ? Pruefer.NichtLesbar(stand, [teil]) : Pruefer.EinstellungNichtLesbar;
    private static bool? Schalter(JsonElement? e) => e switch { { ValueKind: JsonValueKind.True } => true, { ValueKind: JsonValueKind.False } => false, _ => null };
    private static int? Zahl(JsonElement e, string feld) => e.Feld(feld) is { ValueKind: JsonValueKind.Number } w && w.TryGetInt32(out var n) ? n : null;
    private static JsonObject Offen(string grund) => new() { ["Offen"] = grund };
}
