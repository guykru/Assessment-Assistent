using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AssessmentAssistent.Sammler;

public enum Signaturart { Unsigniert, KundeSigniert }

/// <param name="Sha256">Prüfsumme von Sammler.ps1, so wie das Skript im Paket liegt.</param>
public sealed record Paketangaben(string Version, Signaturart Signatur, string Sha256);

/// <summary>Stellt den mitgelieferten Sammler als ZIP bereit. Die App signiert nichts und verändert das Skript nie.</summary>
public sealed partial class Sammlerpaket(string ordner)
{
    private const string Skript = "Sammler.ps1", Startdatei = "Sammler-starten.cmd", Umgehung = " -ExecutionPolicy Bypass";

    public Paketangaben Angaben(Signaturart art)
    {
        var skript = Lies(Skript);
        return new(Version().Match(Encoding.UTF8.GetString(skript)).Groups[1].Value, art, Convert.ToHexString(SHA256.HashData(skript)));
    }

    /// <param name="auftrag">Inhalt von kontrolle.json. Die Datei liegt neben dem Skript und verändert es nicht.</param>
    public byte[] Zip(Signaturart art, byte[]? auftrag = null)
    {
        using var ziel = new MemoryStream();
        using (var zip = new ZipArchive(ziel, ZipArchiveMode.Create, leaveOpen: true))
        {
            Schreibe(zip, Skript, Lies(Skript));
            // Mit eigener Signatur gilt die Execution Policy des Kunden unverändert.
            var start = Lies(Startdatei);
            if (art == Signaturart.KundeSigniert) start = Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(start).Replace(Umgehung, "", StringComparison.Ordinal));
            Schreibe(zip, Startdatei, start);
            Schreibe(zip, "LIESMICH.txt", Lies("LIESMICH.txt"));
            if (auftrag is not null) Schreibe(zip, Akten.Kontrollauftrag.Datei, auftrag);
            if (art == Signaturart.KundeSigniert) Schreibe(zip, "SIGNIEREN.txt", Lies("SIGNIEREN.txt"));
        }
        return ziel.ToArray();
    }

    private byte[] Lies(string name) => File.ReadAllBytes(Path.Combine(ordner, name));

    private static void Schreibe(ZipArchive zip, string name, byte[] inhalt)
    {
        using var s = zip.CreateEntry(name).Open();
        s.Write(inhalt);
    }

    [GeneratedRegex(@"\$script:Version = '([0-9.]+)'")]
    private static partial Regex Version();
}
