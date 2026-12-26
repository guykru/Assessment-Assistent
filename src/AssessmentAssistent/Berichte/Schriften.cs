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

    /// <summary>Eine Datei, die in der App eingebettet ist.</summary>
    internal static byte[] Datei(string name)
    {
        using var quelle = typeof(Schriften).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        using var ziel = new MemoryStream();
        quelle.CopyTo(ziel);
        return ziel.ToArray();
    }
}
