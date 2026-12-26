using System.Security.Cryptography;
using AssessmentAssistent.Updates;

namespace AssessmentAssistent.Tests;

public sealed class SignaturTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("aa-sig-").FullName;
    private readonly ECDsa _schluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly string _datei;
    private readonly string _sig;

    public SignaturTests()
    {
        _datei = Path.Combine(_ordner, "AssessmentAssistent-1.2.3.msi");
        File.WriteAllText(_datei, "Inhalt");
        _sig = Signatur.Signiere(_datei, "1.2.3", _schluessel);
    }

    public void Dispose()
    {
        _schluessel.Dispose();
        Directory.Delete(_ordner, recursive: true);
    }

    private string Oeffentlich => _schluessel.ExportSubjectPublicKeyInfoPem();
    private string Fehler(string datei, string sig, params string[] vertraute) =>
        Assert.Throws<Abgelehnt>(() => Signatur.Pruefe(datei, sig, vertraute)).Message;

    [Fact]
    public void Echte_Datei()
    {
        using var alter = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var a = Signatur.Pruefe(_datei, _sig, [alter.ExportSubjectPublicKeyInfoPem(), Oeffentlich]);
        Assert.Equal(("AssessmentAssistent-1.2.3.msi", "1.2.3"), (a.Datei, a.Version));
    }

    [Fact]
    public void Ein_Byte_geaendert()
    {
        File.WriteAllText(_datei, "inhalt");
        Assert.Contains("beschädigt oder verändert", Fehler(_datei, _sig, Oeffentlich));
    }

    [Fact]
    public void Anderer_Name()
    {
        var andere = Path.Combine(_ordner, "AssessmentAssistent-9.9.9.msi");
        File.Copy(_datei, andere);
        Assert.Contains("gehört zu einer anderen Datei", Fehler(andere, _sig, Oeffentlich));
    }

    [Fact]
    public void Andere_Version_in_der_Signatur() =>
        Assert.Contains("Signatur ist ungültig", Fehler(_datei, _sig.Replace("\"version\":\"1.2.3\"", "\"version\":\"9.9.9\""), Oeffentlich));

    [Fact]
    public void Fremder_Schluessel()
    {
        using var fremd = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.Contains("Signatur ist ungültig", Fehler(_datei, _sig, fremd.ExportSubjectPublicKeyInfoPem()));
    }

    [Fact]
    public void Kein_Schluessel_eingebaut() => Assert.Contains("Updates sind abgeschaltet", Fehler(_datei, _sig));

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"datei":"AssessmentAssistent-1.2.3.msi","version":"1.2.3","sha256":"00","signatur":"kein Base64"}""")]
    public void Unlesbare_Signatur(string sig) => Assert.Contains("Signatur", Fehler(_datei, sig, Oeffentlich));

    [Fact]
    public void Befehl_signiert_wie_beim_Bau()
    {
        var aus = new StringWriter();
        Assert.Equal(0, Signierbefehl.Ausfuehren(["signiere", _datei, "1.2.3"], _schluessel.ExportECPrivateKeyPem(), aus, [Oeffentlich]));
        Assert.Equal("1.2.3", Signatur.Pruefe(_datei, File.ReadAllText(_datei + ".sig"), [Oeffentlich]).Version);
        Assert.DoesNotContain("PRIVATE", aus.ToString());
    }

    [Fact]
    public void Befehl_lehnt_einen_unpassenden_Schluessel_ab()
    {
        // Sonst könnte keine installierte App das veröffentlichte Update annehmen.
        using var fremd = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.Equal(1, Signierbefehl.Ausfuehren(["signiere", _datei, "1.2.3"], fremd.ExportECPrivateKeyPem(), TextWriter.Null, [Oeffentlich]));
        Assert.Equal(1, Signierbefehl.Ausfuehren(["signiere", _datei, "1.2.3"], "", TextWriter.Null, [Oeffentlich]));
        Assert.Equal(1, Signierbefehl.Ausfuehren(["signiere", _datei, "1.2.3"], "Unsinn", TextWriter.Null, [Oeffentlich]));
        Assert.Equal(1, Signierbefehl.Ausfuehren(["signiere", _datei, "v1"], _schluessel.ExportECPrivateKeyPem(), TextWriter.Null, [Oeffentlich]));
        Assert.False(File.Exists(_datei + ".sig"));
    }
}
