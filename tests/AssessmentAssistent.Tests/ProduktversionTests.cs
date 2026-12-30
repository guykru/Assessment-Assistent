using AssessmentAssistent.Sicherheit;

namespace AssessmentAssistent.Tests;

public sealed class ProduktversionTests
{
    private static Produktversion V(string text) => Produktversion.Lies(text) ?? throw new InvalidOperationException(text);

    [Theory]
    [InlineData("9.0", "10.0")]
    [InlineData("10.0.20348.999", "10.0.20348.5256")]
    [InlineData("25.0", "25.0.0.1")]
    [InlineData("148.0.7778.215", "148.0.7778.216")]
    public void Stellen_vergleichen_als_Zahlen(string alt, string neu)
    {
        Assert.True(V(alt).CompareTo(V(neu)) < 0);
        Assert.True(V(neu).CompareTo(V(alt)) > 0);
    }

    [Theory]
    [InlineData("25.0", "25.00")]
    [InlineData("0.84", "0.84.0.0")]
    [InlineData("24.001.30362", "24.1.30362")]
    public void Fuehrende_und_fehlende_Nullen_zaehlen_nicht(string a, string b)
    {
        Assert.Equal(0, V(a).CompareTo(V(b)));
        Assert.Equal(V(a), V(b));
        Assert.Equal(V(a).GetHashCode(), V(b).GetHashCode());
    }

    [Theory]
    [InlineData("2402 LTSR CU2")]
    [InlineData("24.09 (x64)")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("-1")]
    [InlineData("1..2")]
    [InlineData("1.2.")]
    [InlineData("1.2.3.4.5.6.7")]
    [InlineData("99999999999999999999")]
    [InlineData("１.２")]
    [InlineData("1.2\n")]
    public void Alles_andere_ist_nicht_lesbar(string? text) => Assert.Null(Produktversion.Lies(text));

    [Fact]
    public void Der_Text_bleibt_wie_gelesen() => Assert.Equal("24.001.30362", V("24.001.30362").ToString());

    [Fact]
    public void Ende_gehoert_nur_dazu_wenn_eingeschlossen()
    {
        Assert.False(Versionsbereich.Lies("1.0", "2.0", false)!.Enthaelt(V("2.0")));
        Assert.True(Versionsbereich.Lies("1.0", "2.0", true)!.Enthaelt(V("2.0")));
        Assert.True(Versionsbereich.Lies("1.0", "2.0", false)!.Enthaelt(V("1.0")));
    }

    [Fact]
    public void Gleicher_Beginn_und_gleiches_Ende_heisst_alles_davor()
    {
        var bereich = Versionsbereich.Lies("148.0.7778.216", "148.0.7778.216", false)!;
        Assert.True(bereich.Enthaelt(V("120.0")));
        Assert.False(bereich.Enthaelt(V("148.0.7778.216")));
        var genau = Versionsbereich.Lies("8.9.6.1", "8.9.6.1", true)!;
        Assert.True(genau.Enthaelt(V("8.9.6.1")));
        Assert.False(genau.Enthaelt(V("8.9.6")));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("unspecified")]
    [InlineData("")]
    [InlineData(null)]
    public void Ohne_Beginn_gilt_von_Anfang_an(string? von) => Assert.True(Versionsbereich.Lies(von, "2.0", false)!.Enthaelt(V("0.1")));

    [Fact]
    public void Ein_anderer_Zweig_ist_nicht_betroffen() => Assert.False(Versionsbereich.Lies("140.0", "140.10.1", false)!.Enthaelt(V("128.5")));

    [Theory]
    [InlineData("2402 LTSR", "2503")]
    [InlineData("1.0", "https://aka.ms/OfficeSecurityReleases")]
    [InlineData("3.0", "2.0")]
    public void Unlesbare_oder_verkehrte_Grenzen_ergeben_keinen_Bereich(string von, string bis) => Assert.Null(Versionsbereich.Lies(von, bis, false));
}
