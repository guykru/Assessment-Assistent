using System.Security.Cryptography;

namespace AssessmentAssistent.Updates;

/// <summary>«signiere &lt;Datei&gt; &lt;Version&gt;» schreibt beim Bau die Datei .sig. Der private Schlüssel kommt nur aus der Umgebungsvariable.</summary>
public static class Signierbefehl
{
    public const string Variable = "AA_UPDATE_SCHLUESSEL";

    public static int Ausfuehren(string[] args, string? pem, TextWriter aus, IReadOnlyCollection<string> vertraute)
    {
        if (args is not [_, var datei, var version] || !Versionen.Gueltig(version) || !File.Exists(datei))
            return Fehler("Aufruf: signiere <Datei> <Version mit drei Zahlen>");
        if (string.IsNullOrWhiteSpace(pem)) return Fehler($"Die Variable {Variable} ist leer.");
        try
        {
            using var schluessel = ECDsa.Create();
            schluessel.ImportFromPem(pem);
            var sig = Signatur.Signiere(datei, version, schluessel);
            Signatur.Pruefe(datei, sig, vertraute); // Passt er nicht zum eingebauten, könnte keine App das Update annehmen
            File.WriteAllText(datei + ".sig", sig);
            aus.WriteLine($"Signiert: {Path.GetFileName(datei)}");
            return 0;
        }
        catch (Exception e) when (e is ArgumentException or CryptographicException or Abgelehnt)
        {
            return Fehler("Der Schlüssel ist ungültig oder passt nicht zum eingebauten öffentlichen Schlüssel.");
        }

        int Fehler(string text) { aus.WriteLine(text); return 1; }
    }
}
