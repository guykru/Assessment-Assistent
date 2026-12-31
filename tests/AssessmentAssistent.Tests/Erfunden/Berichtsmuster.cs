using AssessmentAssistent.Akten;
using AssessmentAssistent.Berichte;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests.Erfunden;

/// <summary>Fertige Berichtsinhalte für die Tests von PDF und Word. Alles erfunden.</summary>
public static class Berichtsmuster
{
    public static readonly string[] Quellen = ["https://learn.microsoft.com/en-us/fslogix/erfunden-eins", "https://learn.microsoft.com/en-us/defender-endpoint/erfunden-zwei"];

    public static Berichtsbefund Befund(int nr, Schwere schwere = Schwere.Hoch, string? warum = null, string? tun = null) => new($"DEF-{nr:000}", $"Echtzeitschutz {nr} ist ausgeschaltet", "Defender", schwere,
        warum ?? $"Ohne Schutz {nr} bleiben Dateien ungeprüft. Betroffen sind Zürich, Grösse und «Änderung».", tun ?? $"Schutz {nr} per Richtlinie einschalten.",
        "False", "true", false, 1, 5, ["CTX-W003"], "", null, nr % 2 + 1, new(2026, 12, 6));

    /// <summary>Eine Analyse, wie der Berichtssammler sie liefert.</summary>
    public static Analysebild Analyse => new(0, "DEF-001", [new(1, "Erste Angabe."), new(2, "Unbenutzt."), new(3, "Dritte Angabe.")], [], new([
        new("Add-in BEISPIEL.DLL in Outlook (erfunden)", [new("Jeder Absturz nennt das Add-in.", [1, 3])], [new("Auf CTX-W002 lief es ohne Absturz.", [])], "Das Add-in auf CTX-W001 abschalten.", "Bleibt es ruhig, liegt es am Add-in."),
        new("Beschädigte Installation (erfunden)", [], [], "Office auf CTX-W001 reparieren.", "Hört es auf, war die Installation beschädigt.")], ["Ein Speicherabbild."], "Am ehesten das Add-in."),
        "Claude Opus 5.6", new(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc), new(2026, 12, 25, 9, 0, 0), true, true, [new("Eine Nachfrage?", "Eine Antwort.", [], "Claude Opus 5.6", default)]);

    /// <summary>Was PDF und Word zu dieser Analyse sagen müssen.</summary>
    public static readonly string[] Analysesaetze = ["KI-Vermutung, nicht geprüft", "Claude Opus 5.6 · 27.12.2026", "Beruht auf Daten vom 25.12.2026", "Am ehesten das Add-in.", "KI-Vermutung 1: Add-in BEISPIEL.DLL in Outlook (erfunden)", "Dafür: Jeder Absturz nennt das Add-in. (Angabe 1 und 3)",
        "Dagegen: Auf CTX-W002 lief es ohne Absturz. (ohne Beleg in den Angaben)", "Prüfen: Das Add-in auf CTX-W001 abschalten. Bleibt es ruhig, liegt es am Add-in.", "KI-Vermutung 2: Beschädigte Installation (erfunden)", "Was der KI fehlt: Ein Speicherabbild.", "Genannte Angaben: 1. Erste Angabe. 3. Dritte Angabe."];

    public static Berichtsinhalt EineSeite(params Berichtsbefund[] befunde) => new(Berichtsart.EineSeite, "Muster AG", new(2026, 12, 26, 9, 0, 0), "0.3", new(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc), new(),
        new(befunde.Length, 0, 0, 2, 7, 0), befunde, Bereiche([], [], []), null, [], Quellen, false);

    public static Berichtsinhalt Voll(params Berichtsbefund[] befunde) => new(Berichtsart.Voll, "Muster AG", new(2026, 12, 26, 9, 0, 0), "0.3", new(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc), new(),
        new(befunde.Length, 0, 0, 1, 2, 0), [.. befunde.Take(3)],
        Bereiche(befunde, [Zeile("Heikler Ordner ist ausgenommen", "DEF-901", "2 Systeme nicht prüfbar: Administratorrechte nötig")], [Zeile("Heikler Dateityp ist ausgenommen", "DEF-902"), Zeile("Geplante Prüfung fehlt", "DEF-903")]),
        new(5, 14, 2, 9, [new("EVT-001", "Programm stürzt ab: OUTLOOK.EXE", Schwere.Hoch, "beispiel-addin.dll", 23, 4), new("EVT-004", "Temporäres Profil", Schwere.Mittel, "", 3, 3)], new()),
        [new("Application Hang", 1002, 11, 2, "Das Programm reagiert nicht mehr (erfunden).", "Add-ins aktualisieren (erfunden).")], Quellen, false)
        {
            Auswertungen =
            [
                new("Support-Ende", "", ["Produkt", "Worker", "Termin", "Stand", "Quelle"], [["Windows Server 2016", "1 (CTX-W005)", "12.01.2027", "noch 17 Tage", "[1], geprüft 25.12.2026"], ["Windows Server 2022", "4", "14.10.2031", "noch 4 Jahre 10 Monate", "[1], geprüft 25.12.2026"]],
                    "Vorwarnung ab 365 Tagen, Erfahrungswert fleXunite.", []),
                new("Zertifikate", "", ["Name", "Worker", "Läuft ab"], [["ctx-w001.muster.example", "1 (CTX-W001)", "04.01.2027, noch 9 Tage"]], "Vorwarnung ab 90 Tagen.", ["Zugriff verweigert: CTX-W002"]),
                new("Möglicher Ballast", "", [], [], "", ["Mit diesem Sammler nicht gelesen"]),
            ],
        };

    private static Regelzeile Zeile(string titel, string id, string grund = "") => new(titel, id, 1, new(2026, 12, 6), grund);

    private static Berichtsbereich[] Bereiche(Berichtsbefund[] befunde, Regelzeile[] luecken, Regelzeile[] erfuellt) =>
    [
        new("Defender", true, "5 Worker", new(befunde.Length, 0, 0, luecken.Length, erfuellt.Length, 0), befunde, luecken, erfuellt, [], befunde.Length > 0 ? ["CTX-W004: Nicht lesbar, Rechte als Administrator nötig"] : []),
        new("FSLogix", true, "5 Worker", new(0, 0, 0, 1, 0, 0), [], [Zeile("Lokales Profil bleibt liegen", "FSL-901", "1 System nicht prüfbar: FSLogix fehlt")], [], [], []),
        new("Versionen", true, "3 von 5 Workern", null, [], [], [], [], []),
        new("Ereignisse", true, "5 Worker", null, [], [], [], [], []),
        new("Active Directory", false, "nicht gelesen", null, [], [], [], [], []),
        new("Entra ID", false, "nicht gelesen", null, [], [], [], [], []),
    ];
}
