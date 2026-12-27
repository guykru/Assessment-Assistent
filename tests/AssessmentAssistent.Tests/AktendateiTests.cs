using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using AssessmentAssistent.Weitergabe;

namespace AssessmentAssistent.Tests;

public sealed class AktendateiTests
{
    private const string Passwort = "k7Rm-Wq4x-T9ph", Block = "Das Passwort stimmt nicht, oder die Datei ist beschädigt.", Defekt = "Die Datei ist beschädigt oder unvollständig.";
    private const int Kopf = 37, MiB = 1024 * 1024; // Kennung 4, Version 1, Salz 16, Runden 4, Nonce 12

    private static byte[] Zu(byte[] inhalt, string passwort = Passwort)
    {
        using var ziel = new MemoryStream();
        Aktendatei.Schreibe(new MemoryStream(inhalt), ziel, passwort);
        return ziel.ToArray();
    }

    private static byte[] Auf(byte[] datei, string passwort = Passwort)
    {
        using var inhalt = new MemoryStream();
        Aktendatei.Lies(new MemoryStream(datei), inhalt, passwort);
        return inhalt.ToArray();
    }

    private static string Meldung(Action a)
    {
        var e = Assert.Throws<Abgelehnt>(a);
        Assert.Equal(400, e.Status);
        return e.Message;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(MiB)]
    [InlineData(MiB + 1)]
    [InlineData(3_000_000)]
    public void Hin_und_zurueck_ergibt_denselben_Inhalt(int laenge)
    {
        var inhalt = RandomNumberGenerator.GetBytes(laenge);
        Assert.Equal(inhalt, Auf(Zu(inhalt)));
    }

    [Fact]
    public void Zweimal_verschluesselt_ergibt_zwei_verschiedene_Dateien()
    {
        var (a, b) = (Zu("Muster AG"u8.ToArray()), Zu("Muster AG"u8.ToArray()));
        Assert.NotEqual(a[Kopf..], b[Kopf..]);
        Assert.DoesNotContain("Muster", Encoding.Latin1.GetString(a));
    }

    [Theory]
    [InlineData("elf-zeichen")]
    [InlineData("   elf-zeichen   ")]
    [InlineData("")]
    public void Elf_Zeichen_sind_zu_kurz(string passwort) =>
        Assert.Equal("Das Passwort braucht mindestens 12 Zeichen.", Meldung(() => Zu([1], passwort)));

    [Fact]
    public void Falsches_Passwort_ergibt_eine_klare_Meldung()
    {
        var datei = Zu([1, 2, 3]);
        Assert.Equal(Block, Meldung(() => Auf(datei, "k7Rm-Wq4x-T9pH")));
        Assert.Equal(Block, Meldung(() => Auf(datei, "")));
    }

    [Fact]
    public void Leerzeichen_am_Rand_und_die_Schreibweise_der_Umlaute_sind_egal()
    {
        // Der Mac setzt «ü» manchmal aus zwei Zeichen zusammen, Windows nie.
        var datei = Zu([1, 2, 3], "Schlüssel-Übergabe".Normalize(NormalizationForm.FormD));
        Assert.Equal([1, 2, 3], Auf(datei, " Schlüssel-Übergabe\n"));
    }

    [Fact]
    public void Jede_geaenderte_Stelle_faellt_auf()
    {
        var gut = Zu([1, 2, 3, 4, 5]);
        // Salz, Nonce, Länge, Geheimtext, Tag. Die Runden prüft ein eigener Test.
        foreach (var stelle in new[] { 5, 25, Kopf, Kopf + 4, gut.Length - 1 })
        {
            var datei = (byte[])gut.Clone();
            datei[stelle] ^= 1;
            Meldung(() => Auf(datei));
        }
    }

    [Fact]
    public void Abgeschnittene_vertauschte_oder_verdoppelte_Bloecke_fallen_auf()
    {
        var gut = Zu(RandomNumberGenerator.GetBytes(2 * MiB + 10));
        const int block = 4 + MiB + 16;
        var (kopf, a, b, rest) = (gut[..Kopf], gut[Kopf..(Kopf + block)], gut[(Kopf + block)..(Kopf + 2 * block)], gut[(Kopf + 2 * block)..]);
        Assert.Equal(gut, (byte[])[.. kopf, .. a, .. b, .. rest]);
        Assert.Equal(Defekt, Meldung(() => Auf([.. kopf, .. a, .. b])));
        Assert.Equal(Defekt, Meldung(() => Auf(gut[..^5])));
        Assert.Equal(Defekt, Meldung(() => Auf([.. gut, 0])));
        Assert.Equal(Defekt, Meldung(() => Auf([.. kopf, .. a, .. a, .. b, .. rest])));
        Assert.Equal(Block, Meldung(() => Auf([.. kopf, .. b, .. a, .. rest])));
        Assert.Equal(Defekt, Meldung(() => Auf(kopf)));
    }

    [Fact]
    public void Ein_ZIP_ist_keine_Akte()
    {
        Assert.Equal("Das ist keine Akte des Assessment Assistenten.", Meldung(() => Auf("PK\x03\x04 und noch etwas mehr"u8.ToArray())));
        Assert.Equal("Das ist keine Akte des Assessment Assistenten.", Meldung(() => Auf([])));
    }

    [Theory]
    [InlineData(99_999)]
    [InlineData(10_000_001)]
    [InlineData(int.MaxValue)]
    [InlineData(-1)]
    public void Absurde_Rundenzahl_wird_ohne_Rechnen_abgelehnt(int runden)
    {
        var datei = Zu([1]);
        BinaryPrimitives.WriteInt32LittleEndian(datei.AsSpan(21), runden);
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(Defekt, Meldung(() => Auf(datei)));
        Assert.True(uhr.ElapsedMilliseconds < 100);
    }

    [Fact]
    public void Neuere_Dateiversion_verlangt_ein_Update()
    {
        var datei = Zu([1]);
        datei[4] = 2;
        Assert.Equal("Diese Datei stammt aus einer neueren Version der App. Bitte zuerst die App aktualisieren.", Meldung(() => Auf(datei)));
    }
}
