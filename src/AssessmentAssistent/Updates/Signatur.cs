using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AssessmentAssistent.Updates;

public sealed record Signaturangaben(string Datei, string Version, string Sha256);

/// <summary>
/// Signaturdatei (.sig) neben jeder Datei eines Releases. Signiert sind Name, Version und Prüfsumme, mit ECDSA P-256.
/// Vorbild ist UpdateSignature.cs aus Release Master.
/// </summary>
public static class Signatur
{
    private sealed record Inhalt(string? Datei, string? Version, string? Sha256, string? Signatur);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static byte[] Botschaft(string datei, string version, string sha256) =>
        Encoding.UTF8.GetBytes($"AssessmentAssistent-Update\n{datei}\n{version}\n{sha256}");

    private static string Pruefsumme(string pfad)
    {
        using var strom = File.OpenRead(pfad);
        return Convert.ToHexStringLower(SHA256.HashData(strom));
    }

    public static string Signiere(string pfad, string version, ECDsa schluessel)
    {
        var (datei, sha256) = (Path.GetFileName(pfad), Pruefsumme(pfad));
        var signatur = schluessel.SignData(Botschaft(datei, version, sha256), HashAlgorithmName.SHA256);
        return JsonSerializer.Serialize(new Inhalt(datei, version, sha256, Convert.ToBase64String(signatur)), Json);
    }

    public static Signaturangaben Pruefe(string pfad, string sigJson, IReadOnlyCollection<string> vertraute)
    {
        if (vertraute.Count == 0) throw new Abgelehnt(409, "In dieser Version ist kein Schlüssel für Updates eingebaut. Updates sind abgeschaltet.");

        var (datei, version, sha256, signatur) = Lies(sigJson);
        if (datei != Path.GetFileName(pfad)) throw new Abgelehnt(409, "Die Signatur gehört zu einer anderen Datei.");
        if (!vertraute.Any(pem => Passt(pem, Botschaft(datei, version, sha256), signatur)))
            throw new Abgelehnt(409, "Die Signatur ist ungültig. Das Update wird nicht installiert.");
        if (Pruefsumme(pfad) != sha256) throw new Abgelehnt(409, "Die Datei ist beschädigt oder verändert. Das Update wird nicht installiert.");
        return new(datei, version, sha256);
    }

    private static bool Passt(string pem, byte[] botschaft, byte[] signatur)
    {
        using var schluessel = ECDsa.Create();
        schluessel.ImportFromPem(pem);
        return schluessel.VerifyData(botschaft, signatur, HashAlgorithmName.SHA256);
    }

    private static (string Datei, string Version, string Sha256, byte[] Signatur) Lies(string sigJson)
    {
        try
        {
            if (JsonSerializer.Deserialize<Inhalt>(sigJson, Json) is { Datei: { } d, Version: { } v, Sha256: { } s, Signatur: { } g })
                return (d, v, s, Convert.FromBase64String(g));
        }
        catch (Exception e) when (e is JsonException or FormatException) { }
        throw new Abgelehnt(409, "Die Signatur ist unlesbar. Das Update wird nicht installiert.");
    }
}
