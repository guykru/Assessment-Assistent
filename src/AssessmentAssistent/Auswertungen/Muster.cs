using System.Text.RegularExpressions;

namespace AssessmentAssistent.Auswertungen;

/// <summary>Muster in den mitgelieferten Listen: «*» steht für beliebigen Text, «?» für ein Zeichen. Gross und klein zählt nicht.</summary>
internal static class Muster
{
    public static bool Passt(string muster, string text) =>
        Regex.IsMatch(text, "^" + Regex.Escape(muster).Replace(@"\*", ".*", StringComparison.Ordinal).Replace(@"\?", ".", StringComparison.Ordinal) + @"\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
}
