using System.IO.Enumeration;

namespace AssessmentAssistent.Auswertungen;

/// <summary>Muster in den mitgelieferten Listen: «*» steht für beliebigen Text, «?» für ein Zeichen. Gross und klein zählt nicht.</summary>
internal static class Muster
{
    public static bool Passt(string muster, string text) => FileSystemName.MatchesSimpleExpression(muster, text);
}
