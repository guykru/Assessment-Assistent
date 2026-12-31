using System.Globalization;

namespace AssessmentAssistent.Ki;

public enum Quellenurteil { Bekannt, Bestaetigen, Gesperrt }

/// <summary>Entscheidet, ob der Name einer Ereignisquelle das Haus verlassen darf. Eigene Programme heissen oft wie der Kunde.</summary>
public static class Quellenpruefung
{
    private const int LaengsterName = 128;

    // Vollständige Namen. Ein Anfang wie «Microsoft-» oder «Citrix» beweist nichts: So kann auch ein eigenes Programm des Kunden heissen.
    private static readonly HashSet<string> Bekannte = new(StringComparer.OrdinalIgnoreCase)
    {
        "Application Error", "Application Hang", ".NET Runtime", "Windows Error Reporting", "EventLog", "Service Control Manager", "NETLOGON", "LsaSrv", "Schannel",
        "Ntfs", "disk", "volsnap", "VSS", "ESENT", "SideBySide", "MsiInstaller", "DCOM", "Outlook", "Microsoft Office 16", "Windows Search Service",
        "TermDD", "TermService", "User32", "Tcpip", "Dhcp", "Group Policy Printers", "Group Policy Drive Maps", "Group Policy Registry",
        "Microsoft-Windows-DistributedCOM", "Microsoft-Windows-Security-Auditing", "Microsoft-Windows-Security-SPP", "Microsoft-Windows-Security-Kerberos", "Microsoft-Windows-GroupPolicy",
        "Microsoft-Windows-User Profiles Service", "Microsoft-Windows-Winlogon", "Microsoft-Windows-Kernel-General", "Microsoft-Windows-Kernel-Power", "Microsoft-Windows-Kernel-Boot",
        "Microsoft-Windows-WindowsUpdateClient", "Microsoft-Windows-WER-SystemErrorReporting", "Microsoft-Windows-Time-Service", "Microsoft-Windows-DNS-Client", "Microsoft-Windows-Dhcp-Client",
        "Microsoft-Windows-WMI", "Microsoft-Windows-Perflib", "Microsoft-Windows-PrintService", "Microsoft-Windows-RestartManager", "Microsoft-Windows-TaskScheduler", "Microsoft-Windows-WinRM",
        "Microsoft-Windows-Windows Defender", "Microsoft-Windows-AppModel-Runtime", "Microsoft-Windows-AppXDeployment-Server", "Microsoft-Windows-CAPI2", "Microsoft-Windows-Folder Redirection",
        "Microsoft-Windows-TerminalServices-RemoteConnectionManager", "Microsoft-Windows-TerminalServices-LocalSessionManager", "Microsoft-Windows-Ntfs", "Microsoft-FSLogix-Apps",
        "Citrix Desktop Service",
    };

    internal static readonly HashSet<string> Rechtsformen = ["ag", "gmbh", "sa", "sarl", "kg", "klg", "ltd", "inc", "se", "genossenschaft", "stiftung", "verein"];

    /// <param name="ausRegeln">Quellen aus den mitgelieferten Regeln, nie aus einer Akte: Die kann von anderen stammen.</param>
    public static Quellenurteil Pruefe(string quelle, string kunde, IEnumerable<string> systeme, IReadOnlySet<string> ausRegeln)
    {
        if (quelle.Length > LaengsterName || quelle.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format)) return Quellenurteil.Gesperrt;
        var woerter = Woerter(quelle);
        string[][] namen = [[.. Woerter(kunde).Where(w => !Rechtsformen.Contains(w))], .. systeme.Select(Woerter)];
        if (namen.Any(Kommt)) return Quellenurteil.Gesperrt;
        if (Bekannte.Contains(quelle) || ausRegeln.Contains(quelle)) return Quellenurteil.Bekannt;
        // Bei einem eigenen Programm verrät schon ein einzelnes Wort des Namens den Kunden. Bei Windows wäre es Zufall, etwa «Print».
        return namen.SelectMany(n => n).Any(w => w.Length >= 4 && Kommt([w])) ? Quellenurteil.Gesperrt : Quellenurteil.Bestaetigen;

        // Ein kurzer Name wie «IT» steckt zufällig in vielen Wörtern und zählt nur als eigenes Wort.
        bool Kommt(IEnumerable<string> name) => string.Concat(name) is { Length: > 0 } n && (n.Length < 4 ? woerter.Contains(n) : string.Concat(woerter).Contains(n));
    }

    /// <summary>Kleingeschrieben, ohne Satzzeichen, Umlaute ausgeschrieben.</summary>
    internal static string[] Woerter(string text) =>
        [.. new string([.. text.ToLowerInvariant().Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("à", "a").Replace("é", "e").Replace("è", "e")
            .Select(c => char.IsLetterOrDigit(c) ? c : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries)];
}
