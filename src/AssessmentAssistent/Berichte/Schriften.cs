using System.Buffers.Binary;
using System.Text;
using PdfSharp.Fonts;

namespace AssessmentAssistent.Berichte;

/// <summary>Inter aus der App selbst. Schriften des Systems braucht es nicht, im Container gibt es keine.</summary>
public sealed class Schriften : IFontResolver
{
    public const string Familie = "Inter";

    private Schriften() { }

    // Gilt für das ganze Programm und lässt sich nur einmal setzen.
    static Schriften() => GlobalFontSettings.FontResolver = new Schriften();

    /// <summary>Muss vor der ersten Verwendung von PDFsharp laufen.</summary>
    public static void Bereitstellen() { }

    public FontResolverInfo ResolveTypeface(string familie, bool fett, bool kursiv) => new(fett ? "Inter-SemiBold" : "Inter-Regular");

    public byte[] GetFont(string name) => Datei(name + ".ttf");

    private static readonly Lazy<HashSet<int>> Vorhanden = new(() => LiesZeichen(Datei("Inter-Regular.ttf")));

    /// <summary>Ob Inter dieses Zeichen hat. Beide Schnitte enthalten dieselben.</summary>
    public static bool Kann(System.Text.Rune zeichen) => Vorhanden.Value.Contains(zeichen.Value);

    /// <summary>Liest die Tabelle «cmap» im Format 12, siehe https://learn.microsoft.com/en-us/typography/opentype/spec/cmap.</summary>
    private static HashSet<int> LiesZeichen(byte[] datei)
    {
        int Kurz(int ort) => BinaryPrimitives.ReadUInt16BigEndian(datei.AsSpan(ort));
        int Lang(int ort) => (int)BinaryPrimitives.ReadUInt32BigEndian(datei.AsSpan(ort));
        var tabelle = Lang(Enumerable.Range(0, Kurz(4)).Select(n => 12 + 16 * n).Single(o => Encoding.ASCII.GetString(datei, o, 4) == "cmap") + 8);
        var format12 = Enumerable.Range(0, Kurz(tabelle + 2)).Select(n => tabelle + Lang(tabelle + 4 + 8 * n + 4)).First(o => Kurz(o) == 12);
        return [.. Enumerable.Range(0, Lang(format12 + 12)).Select(n => format12 + 16 + 12 * n).SelectMany(o => Enumerable.Range(Lang(o), Lang(o + 4) - Lang(o) + 1))];
    }

    /// <summary>Eine Datei, die in der App eingebettet ist.</summary>
    internal static byte[] Datei(string name)
    {
        using var quelle = typeof(Schriften).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        using var ziel = new MemoryStream();
        quelle.CopyTo(ziel);
        return ziel.ToArray();
    }
}
