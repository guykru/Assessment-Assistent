using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace AssessmentAssistent.Weitergabe;

/// <summary>
/// Verschlüsselte Hülle einer weitergegebenen Akte: AES-256-GCM in Blöcken zu 1 MiB. Jeder Block trägt den Kopf, seine Nummer und das
/// Kennzeichen «letzter Block» als mitgeschützte Daten, damit Vertauschen, Weglassen und Abschneiden auffallen. Vorbild ist BackupFile.cs aus Release Master.
/// </summary>
public static class Aktendatei
{
    public const int KuerzestesPasswort = 12;

    private const int Blockgroesse = 1024 * 1024, Runden = 600_000;
    private const byte Version = 1;
    private const int SalzAb = 5, SalzLaenge = 16, RundenAb = SalzAb + SalzLaenge, NonceAb = RundenAb + 4, NonceLaenge = 12, Kopflaenge = NonceAb + NonceLaenge, Taglaenge = 16;

    private static ReadOnlySpan<byte> Kennung => "AAKT"u8;

    /// <summary>Schreibt den ganzen Strom verschlüsselt ins Ziel.</summary>
    public static void Schreibe(Stream inhalt, Stream ziel, string passwort)
    {
        PruefePasswort(passwort);
        var kopf = new byte[Kopflaenge];
        Kennung.CopyTo(kopf);
        kopf[4] = Version;
        RandomNumberGenerator.Fill(kopf.AsSpan(SalzAb, SalzLaenge));
        BinaryPrimitives.WriteInt32LittleEndian(kopf.AsSpan(RundenAb), Runden);
        RandomNumberGenerator.Fill(kopf.AsSpan(NonceAb, NonceLaenge));
        ziel.Write(kopf);

        using var aes = new AesGcm(Schluessel(passwort, kopf, Runden), Taglaenge);
        var (jetzt, danach, geheim) = (new byte[Blockgroesse], new byte[Blockgroesse], new byte[Blockgroesse]);
        Span<byte> laenge = stackalloc byte[4], tag = stackalloc byte[Taglaenge];
        var n = inhalt.ReadAtLeast(jetzt, Blockgroesse, throwOnEndOfStream: false);
        for (long nummer = 0; ; nummer++)
        {
            var folgt = n == Blockgroesse ? inhalt.ReadAtLeast(danach, Blockgroesse, throwOnEndOfStream: false) : 0;
            aes.Encrypt(Nonce(kopf, nummer), jetzt.AsSpan(0, n), geheim.AsSpan(0, n), tag, Mitgeschuetzt(kopf, nummer, letzter: folgt == 0));
            BinaryPrimitives.WriteInt32LittleEndian(laenge, n);
            ziel.Write(laenge);
            ziel.Write(geheim, 0, n);
            ziel.Write(tag);
            if (folgt == 0) return;
            (jetzt, danach, n) = (danach, jetzt, folgt);
        }
    }

    /// <summary>Entschlüsselt ins Ziel. Bei einer Ablehnung können dort schon geprüfte Blöcke liegen: Der Aufrufer verwirft sie.</summary>
    public static void Lies(Stream quelle, Stream inhalt, string passwort)
    {
        var kopf = new byte[Kopflaenge];
        var gelesen = quelle.ReadAtLeast(kopf, Kopflaenge, throwOnEndOfStream: false);
        if (gelesen < SalzAb || !kopf.AsSpan(0, 4).SequenceEqual(Kennung)) throw new Abgelehnt(400, "Das ist keine Akte des Assessment Assistenten.");
        if (kopf[4] != Version) throw NeuereApp();
        var runden = BinaryPrimitives.ReadInt32LittleEndian(kopf.AsSpan(RundenAb));
        // Eine präparierte Datei soll die App nicht mit Milliarden Runden beschäftigen.
        if (gelesen < Kopflaenge || runden is < 100_000 or > 10_000_000) throw Defekt();

        using var aes = new AesGcm(Schluessel(passwort, kopf, runden), Taglaenge);
        var (geheim, klar) = (new byte[Blockgroesse], new byte[Blockgroesse]);
        Span<byte> laenge = stackalloc byte[4], tag = stackalloc byte[Taglaenge];
        if (quelle.ReadAtLeast(laenge, 4, throwOnEndOfStream: false) != 4) throw Defekt();
        for (long nummer = 0; ; nummer++)
        {
            var n = BinaryPrimitives.ReadInt32LittleEndian(laenge);
            if (n is < 0 or > Blockgroesse || quelle.ReadAtLeast(geheim.AsSpan(0, n), n, throwOnEndOfStream: false) != n
                || quelle.ReadAtLeast(tag, Taglaenge, throwOnEndOfStream: false) != Taglaenge) throw Defekt();
            // Ob ein weiterer Block folgt, zeigt erst die nächste Längenangabe.
            var mehr = quelle.ReadAtLeast(laenge, 4, throwOnEndOfStream: false);
            if (mehr is > 0 and < 4) throw Defekt();
            try { aes.Decrypt(Nonce(kopf, nummer), geheim.AsSpan(0, n), tag, klar.AsSpan(0, n), Mitgeschuetzt(kopf, nummer, letzter: mehr == 0)); }
            catch (AuthenticationTagMismatchException) { throw nummer == 0 ? new Abgelehnt(400, "Das Passwort stimmt nicht, oder die Datei ist beschädigt.") : Defekt(); }
            inhalt.Write(klar, 0, n);
            if (mehr == 0) return;
        }
    }

    public static void PruefePasswort(string? passwort)
    {
        if (Einheitlich(passwort).Length < KuerzestesPasswort) throw new Abgelehnt(400, $"Das Passwort braucht mindestens {KuerzestesPasswort} Zeichen.");
    }

    internal static Abgelehnt NeuereApp() => new(400, "Diese Datei stammt aus einer neueren Version der App. Bitte zuerst die App aktualisieren.");

    private static Abgelehnt Defekt() => new(400, "Die Datei ist beschädigt oder unvollständig.");

    /// <summary>Beim Kopieren kommen oft Leerzeichen mit, und Umlaute lassen sich auf zwei Arten schreiben.</summary>
    private static string Einheitlich(string? passwort)
    {
        try { return (passwort ?? "").Trim().Normalize(NormalizationForm.FormC); }
        catch (ArgumentException) { throw new Abgelehnt(400, "Das Passwort enthält ungültige Zeichen."); }
    }

    private static byte[] Schluessel(string passwort, byte[] kopf, int runden) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(Einheitlich(passwort)), kopf.AsSpan(SalzAb, SalzLaenge), runden, HashAlgorithmName.SHA256, 32);

    /// <summary>Jeder Block braucht eine eigene Nonce: die zufällige aus dem Kopf, verrechnet mit der Blocknummer.</summary>
    private static byte[] Nonce(byte[] kopf, long nummer)
    {
        var nonce = kopf.AsSpan(NonceAb, NonceLaenge).ToArray();
        var zaehler = nonce.AsSpan(4);
        BinaryPrimitives.WriteInt64LittleEndian(zaehler, BinaryPrimitives.ReadInt64LittleEndian(zaehler) ^ nummer);
        return nonce;
    }

    private static byte[] Mitgeschuetzt(byte[] kopf, long nummer, bool letzter)
    {
        var daten = new byte[Kopflaenge + 9];
        kopf.CopyTo(daten, 0);
        BinaryPrimitives.WriteInt64LittleEndian(daten.AsSpan(Kopflaenge), nummer);
        daten[^1] = letzter ? (byte)1 : (byte)0;
        return daten;
    }
}
