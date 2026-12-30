using System.Text.RegularExpressions;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Prüft die Form der mitgelieferten Regeln. Ob eine Aussage fachlich stimmt, prüft nur ein Mensch an der Quelle.</summary>
public sealed partial class EreignisregelnTests
{
    private static readonly string[] Hersteller =
        ["learn.microsoft.com", "docs.microsoft.com", "technet.microsoft.com", "support.microsoft.com", "support.citrix.com"];

    private static readonly Regelsatz Satz = RegelLader.Laden(Path.Combine(AppContext.BaseDirectory, "regeln"));
    private static IEnumerable<Regel> Regeln => Satz.Regeln.Where(r => r.Ereignis is not null);

    [Fact]
    public void Alle_Dateien_laden()
    {
        Assert.Empty(Satz.Fehler);
        Assert.Equal((42, 2), (Regeln.Count(), Satz.Ausnahmen.Count));
    }

    [Fact]
    public void Quellen_sind_Seiten_des_Herstellers() =>
        Assert.All(Regeln.Select(r => r.Quelle).Concat(Satz.Ausnahmen.Select(a => a.Quelle)), q =>
        {
            Assert.Contains(new Uri(q).Host, Hersteller);
            // Forenbeiträge auf derselben Adresse sind keine Aussage des Herstellers
            Assert.DoesNotContain("/answers/", q);
        });

    /// <summary>Eine ID, die der Sammler nicht liest, ergäbe immer «nicht prüfbar».</summary>
    [Fact]
    public void Der_Sammler_liest_jede_ID()
    {
        var gelesen = Zeile().Matches(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sammler", "Sammler.ps1")))
            .SelectMany(m => m.Groups[2].Value.Split(',').Select(id => new EreignisId(m.Groups[1].Value, int.Parse(id)))).ToHashSet();
        Assert.True(gelesen.Count > 40);
        var gebraucht = Regeln.SelectMany(r => r.Ereignis!.NichtNeben is { } n ? r.Ereignis.Ereignisse.Append(n) : r.Ereignis.Ereignisse).Concat(Satz.Ausnahmen.Select(a => a.Ereignis));
        Assert.All(gebraucht, e => Assert.Contains(e, gelesen));
    }

    [Fact]
    public void Kein_Ereignis_in_zwei_Regeln()
    {
        // Worker und Server haben eigene Befunde zum selben Ereignis
        Assert.All(Regeln.GroupBy(r => r.GiltFuer[0]), ziel =>
        {
            var alle = ziel.SelectMany(r => r.Ereignis!.Ereignisse).ToArray();
            Assert.Equal(alle.Length, alle.Distinct().Count());
        });
    }

    [Fact]
    public void Texte_behaupten_keine_Ursache() =>
        Assert.All(Regeln, r => Assert.DoesNotContain("verursacht", $"{r.Titel} {r.Begruendung} {r.Massnahme}", StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Schweizer_Rechtschreibung() =>
        Assert.All(Regeln, r => Assert.DoesNotContain("ß", $"{r.Titel} {r.Begruendung} {r.Massnahme}"));

    [GeneratedRegex(@"@\{ Quelle = '([^']+)'; Protokoll = [^;]+; Ids = @\(([0-9, ]+)\)")]
    private static partial Regex Zeile();
}
