namespace AssessmentAssistent.Ki;

public enum Quellenurteil { Bekannt, Bestaetigen, Gesperrt }

/// <summary>Entscheidet, ob der Name einer Ereignisquelle das Haus verlassen darf. Eigene Programme heissen oft wie der Kunde.</summary>
public static class Quellenpruefung
{
    // Quellen von Windows und Office, deren Name nicht mit «Microsoft-» beginnt.
    private static readonly HashSet<string> Bekannte = new(StringComparer.OrdinalIgnoreCase)
    {
        "Application Error", "Application Hang", ".NET Runtime", "Windows Error Reporting", "EventLog", "Service Control Manager", "NETLOGON", "LsaSrv", "Schannel",
        "Ntfs", "disk", "volsnap", "VSS", "ESENT", "SideBySide", "MsiInstaller", "DCOM", "Outlook", "Microsoft Office 16", "Windows Search Service",
        "TermDD", "TermService", "User32", "Tcpip", "Dhcp", "Group Policy Printers", "Group Policy Drive Maps", "Group Policy Registry",
    };

    private static readonly HashSet<string> Rechtsformen = ["ag", "gmbh", "sa", "sarl", "kg", "klg", "ltd", "inc", "se", "genossenschaft", "stiftung", "verein"];

    public static Quellenurteil Pruefe(string quelle, string kunde, IEnumerable<string> systeme)
    {
        var woerter = Woerter(quelle);
        string[][] namen = [[.. Woerter(kunde).Where(w => !Rechtsformen.Contains(w))], .. systeme.Select(Woerter)];
        if (namen.Any(Kommt)) return Quellenurteil.Gesperrt;
        if (quelle.StartsWith("Microsoft-", StringComparison.OrdinalIgnoreCase) || quelle.StartsWith("Citrix", StringComparison.OrdinalIgnoreCase) || Bekannte.Contains(quelle))
            return Quellenurteil.Bekannt;
        // Bei einem eigenen Programm verrät schon ein einzelnes Wort des Namens den Kunden. Bei Windows wäre es Zufall, etwa «Print».
        return namen.SelectMany(n => n).Any(w => w.Length >= 4 && Kommt([w])) ? Quellenurteil.Gesperrt : Quellenurteil.Bestaetigen;

        // Ein kurzer Name wie «IT» steckt zufällig in vielen Wörtern und zählt nur als eigenes Wort.
        bool Kommt(IEnumerable<string> name) => string.Concat(name) is { Length: > 0 } n && (n.Length < 4 ? woerter.Contains(n) : string.Concat(woerter).Contains(n));
    }

    /// <summary>Kleingeschrieben, ohne Satzzeichen, Umlaute ausgeschrieben.</summary>
    private static string[] Woerter(string text) =>
        [.. new string([.. text.ToLowerInvariant().Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("à", "a").Replace("é", "e").Replace("è", "e")
            .Select(c => char.IsLetterOrDigit(c) ? c : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries)];
}
