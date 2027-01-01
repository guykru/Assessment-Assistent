using System.Security.Cryptography;
using System.Text;

namespace AssessmentAssistent;

/// <summary>
/// Der Port der App steht jedem Benutzer dieses Geräts offen. Deshalb öffnet sie die Akten nur dem Browser, der den Code aus dem
/// Datenordner kennt. Den Ordner liest nur der eigene Benutzer. Der Starter schickt den Code selbst, im Container gibt man ihn ein.
/// </summary>
public sealed class Zugang
{
    public const string Cookiename = "assessment-assistent";
    public const string Kopfzeile = "X-Zugang";
    public const string Seitenkopf = "X-Seite";
    public const string Dateiname = "zugangscode.txt";

    public string Code { get; }

    /// <summary>Abgeleitet: Aus dem Cookie lässt sich der Code nicht zurückrechnen.</summary>
    public string Cookiewert => Ableiten("cookie");

    /// <summary>
    /// Der Browser schickt ein Cookie an jeden Dienst auf 127.0.0.1, gleich an welchem Port. Ein fremdes Programm käme damit an die Akten.
    /// Diesen zweiten Wert hält die Seite im Speicher des Browsers, den er nach Port trennt, und schickt ihn bei jeder Anfrage selbst mit.
    /// </summary>
    public string Seitenwert => Ableiten("seite");

    /// <summary>Damit beendet der Starter die App, und nur das. Eine ältere Version auf dem Port erfährt so nie den Code.</summary>
    public string Beendewert => Ableiten("beenden");

    public Zugang(string datenordner)
    {
        var datei = Path.Combine(datenordner, Dateiname);
        if (Lesen(datei) is { } code) { Code = code; return; }
        File.Delete(datei);
        Code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        SchreibeNurFuerMich(datei, Code + "\n");
    }

    /// <summary>Weist die App gegenüber dem Starter aus: Nur wer den Code kennt, kann auf eine zufällige Anfrage richtig antworten.</summary>
    public string Nachweis(string anfrage) => Ableiten("nachweis:" + anfrage);

    public bool Stimmt(string? cookie) => Gleich(cookie, Cookiewert);
    public bool StimmtSeite(HttpRequest anfrage) => Stimmt(anfrage.Cookies[Cookiename]) && Gleich(anfrage.Headers[Seitenkopf], Seitenwert);
    public bool DarfBeenden(string? wert) => Gleich(wert, Beendewert);
    public bool StimmtCode(string? eingabe) => Gleich(eingabe?.Trim().ToLowerInvariant(), Code);

    /// <summary>Vergleicht in gleichbleibender Zeit.</summary>
    public static bool Gleich(string? a, string b) => a is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

    /// <summary>Unter Windows schützt der Ordner im Profil die Datei, sonst ihre Rechte.</summary>
    public static void SchreibeNurFuerMich(string datei, string text)
    {
        File.Delete(datei); // Rechte gelten nur beim Anlegen
        var angaben = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) angaben.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var schreiber = new StreamWriter(datei, angaben);
        schreiber.Write(text);
    }

    private string Ableiten(string zweck) => Convert.ToHexStringLower(HMACSHA256.HashData(Convert.FromHexString(Code), Encoding.UTF8.GetBytes(zweck)));

    private static string? Lesen(string datei) =>
        File.Exists(datei) && File.ReadAllText(datei).Trim().ToLowerInvariant() is { Length: 32 } s && s.All(char.IsAsciiHexDigit) ? s : null;
}
