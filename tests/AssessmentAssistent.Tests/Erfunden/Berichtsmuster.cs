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

    public static Berichtsinhalt EineSeite(params Berichtsbefund[] befunde) => new(Berichtsart.EineSeite, "Muster AG", new(2026, 12, 26, 9, 0, 0), "0.3", new(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc), new(),
        new(befunde.Length, 0, 0, 2, 7, 0), befunde, Bereiche([], [], []), null, [], Quellen, false);

    public static Berichtsinhalt Voll(params Berichtsbefund[] befunde) => new(Berichtsart.Voll, "Muster AG", new(2026, 12, 26, 9, 0, 0), "0.3", new(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc), new(),
        new(befunde.Length, 0, 0, 1, 2, 0), [.. befunde.Take(3)],
        Bereiche(befunde, [new("Heikler Ordner ist ausgenommen", "2 Systeme nicht prüfbar: Administratorrechte nötig")], ["Heikler Dateityp ist ausgenommen", "Geplante Prüfung fehlt"]),
        new(5, 14, 2, 9, [new("EVT-001", "Programm stürzt ab: OUTLOOK.EXE", Schwere.Hoch, "beispiel-addin.dll", 23, 4), new("EVT-004", "Temporäres Profil", Schwere.Mittel, "", 3, 3)], new()),
        [new("Application Hang", 1002, 11, 2, "Das Programm reagiert nicht mehr (erfunden).", "Add-ins aktualisieren (erfunden).")], Quellen, false);

    private static Berichtsbereich[] Bereiche(Berichtsbefund[] befunde, Luecke[] luecken, string[] erfuellt) =>
    [
        new("Defender", true, "5 Worker", new(befunde.Length, 0, 0, luecken.Length, erfuellt.Length, 0), befunde, luecken, erfuellt, []),
        new("FSLogix", true, "5 Worker", new(0, 0, 0, 1, 0, 0), [], [new("Lokales Profil bleibt liegen", "1 System nicht prüfbar: FSLogix fehlt")], [], []),
        new("Versionen", true, "3 von 5 Workern", null, [], [], [], []),
        new("Ereignisse", true, "5 Worker", null, [], [], [], []),
        new("Active Directory", false, "nicht gelesen", null, [], [], [], []),
        new("Entra ID", false, "nicht gelesen", null, [], [], [], []),
    ];
}
