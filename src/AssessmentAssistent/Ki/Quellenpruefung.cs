using System.Globalization;
using System.Text;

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

    /// <summary>Wörter, die in vielen Namen stehen und niemanden verraten. In einer Frage kämen sie sonst dauernd vor.</summary>
    private static readonly HashSet<string> Fuellwoerter = [.. "und oder der die das den des für von vom zum zur im am an bei de la le les du et di del della il the and of".Split(' ').SelectMany(Woerter)];
    // Teile, die in fast jeder Domäne vorkommen
    private static readonly HashSet<string> Domaenenteile = ["ad", "dc", "intra", "intranet", "intern", "internal", "corp", "local", "lokal", "lan", "net", "netz", "www", "domain", "dom", "test", "home", "mail"];

    /// <summary>Die Wörter, an denen man den Kunden erkennt: aus seinem Namen und aus den Namen seiner Domänen.</summary>
    internal static string[] Kennwoerter(string kunde, IEnumerable<string> domaenen)
    {
        string[] ohneForm = [.. Woerter(kunde).Where(w => !Rechtsformen.Contains(w))];
        string[] name = ohneForm.All(Fuellwoerter.Contains) ? ohneForm : [.. ohneForm.Where(w => !Fuellwoerter.Contains(w))];
        return [.. name, .. domaenen.SelectMany(d => d.Split('.', StringSplitOptions.RemoveEmptyEntries).SkipLast(1)).SelectMany(t => new[] { string.Concat(Woerter(t)) }.Concat(Woerter(t).Where(w => w.Length >= Kurz)))
            .Where(w => w.Length > 1 && !Domaenenteile.Contains(w)).Distinct()];
    }

    internal const int Kurz = 4; // Ein kürzerer Name steckt zufällig in vielen Wörtern

    /// <param name="ausRegeln">Quellen aus den mitgelieferten Regeln, nie aus einer Akte: Die kann von anderen stammen.</param>
    public static Quellenurteil Pruefe(string quelle, string kunde, IEnumerable<string> systeme, IReadOnlySet<string> ausRegeln, IReadOnlyList<string>? domaenen = null)
    {
        if (quelle.Length > LaengsterName || quelle.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format)) return Quellenurteil.Gesperrt;
        var woerter = Woerter(quelle);
        var zusammen = string.Concat(woerter);
        string[][] vonSystemen = [.. systeme.SelectMany(s => new[] { s, s.Split('.')[0] }).Distinct().Select(Woerter)];
        string[] ganzerKunde = [.. Woerter(kunde).Where(w => !Rechtsformen.Contains(w))], kennwoerter = Kennwoerter(kunde, domaenen ?? []);
        if (new[] { ganzerKunde }.Concat(vonSystemen).Any(n => Kommt(string.Concat(n)))) return Quellenurteil.Gesperrt;
        if (Bekannte.Contains(quelle) || ausRegeln.Contains(quelle)) return Quellenurteil.Bekannt;
        // Bei einem eigenen Programm verrät schon ein einzelnes Wort des Namens den Kunden. Bei Windows wäre es Zufall, etwa «Print».
        // Ein kurzer Name zählt hier auch am Anfang eines Worts, etwa «ABCTool». Das ersetzt eher zu viel.
        return kennwoerter.Concat(vonSystemen.SelectMany(n => n).Where(w => w.Length >= Kurz)).Any(Kommt)
            || kennwoerter.Concat(vonSystemen.Select(n => string.Concat(n))).Append(string.Concat(ganzerKunde)).Any(n => n.Length is > 1 and < Kurz && woerter.Any(w => w.StartsWith(n, StringComparison.Ordinal)))
            ? Quellenurteil.Gesperrt : Quellenurteil.Bestaetigen;

        // Ein kurzer Name wie «IT» zählt bei bekannten Namen nur als eigenes Wort.
        bool Kommt(string n) => n.Length > 0 && (n.Length < Kurz ? woerter.Contains(n) : zusammen.Contains(n, StringComparison.Ordinal));
    }

    /// <summary>Kleingeschrieben, ohne Satzzeichen, Akzente und unsichtbare Zeichen. «Müller», «Mueller» und «Muller» sind dasselbe, «Weiß» und «Weiss» auch.</summary>
    internal static string[] Woerter(string text)
    {
        var b = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormKD).ToLowerInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.Format) continue;
            b.Append(c switch { 'ß' => "ss", 'æ' => "ae", 'œ' => "oe", 'ø' => "o", 'ł' => "l", 'đ' or 'ð' => "d", 'ı' => "i", _ => char.IsLetterOrDigit(c) ? c.ToString() : " " });
        }
        return b.Replace("ae", "a").Replace("oe", "o").Replace("ue", "u").ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }
}
