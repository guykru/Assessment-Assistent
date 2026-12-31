using System.Text.RegularExpressions;

namespace AssessmentAssistent.Regeln;

/// <summary>Der Berater kopiert Befehle beim Kunden. Was als lesend gilt, steht hier abschliessend: Alles andere ändert.</summary>
public static partial class Lesebefehl
{
    public static bool Ist(string befehl) => NurLesend().IsMatch(befehl) && !Aendernd().IsMatch(befehl);

    [GeneratedRegex(@"^\(?(Get-|Search-ADAccount |gpresult |dsregcmd |Test-NetConnection |Test-ComputerSecureChannel\z|Resolve-DnsName |w32tm /query |nltest /(sc_query|dsgetdc)|chkdsk( [^/]+)?\z|setspn -[QL] [^ ]+\z|netstat -[anob]+\z)")]
    private static partial Regex NurLesend();

    [GeneratedRegex(@"\b(Set|Remove|Add|New|Disable|Enable|Clear|Invoke|Start|Stop|Update|Out|Export|Reset|Restart|Unlock|Move|Rename|ForEach|Repair|Install|Uninstall|Register|Unregister|Suspend|Resume)-|[;>&`]", RegexOptions.IgnoreCase)]
    private static partial Regex Aendernd();
}
