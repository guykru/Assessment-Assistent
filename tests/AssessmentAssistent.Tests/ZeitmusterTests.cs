using System.Text.Json;
using AssessmentAssistent.Regeln;

namespace AssessmentAssistent.Tests;

/// <summary>Alle Systeme und Zeiten sind erfunden.</summary>
public sealed class ZeitmusterTests
{
    private static readonly DateTime Beginn = new(2026, 12, 29, 7, 0, 0);

    /// <summary>Zeitpunkte aus Abständen in Minuten, neuste zuerst wie beim Sammler.</summary>
    private static DateTime[] Nach(params int[] abstaende)
    {
        List<DateTime> zeiten = [Beginn];
        foreach (var a in abstaende) zeiten.Add(zeiten[^1].AddMinutes(a));
        return [.. zeiten.OrderDescending()];
    }

    private static SystemDaten System(string name, DateTime[]? laeufe = null, DateTime? ab = null, string[]? doppelt = null) =>
        new(name, "Worker", new Dictionary<string, Bereichsstand>(), new Dictionary<string, JsonElement>
        {
            ["ereignis"] = JsonSerializer.SerializeToElement(new
            {
                DoppelteStunden = doppelt ?? [],
                Richtlinienlaeufe = laeufe is null ? null : new { Gelesen = true, Grund = "", AeltesterEintrag = ab ?? Beginn.AddDays(-14), Zeitpunkte = laeufe },
            }),
        });

    private static Musterquelle Quelle(string name, DateTime[] zeiten, int? anzahl = null, int benutzer = 0, int nachStart = 0) => new(name, anzahl ?? zeiten.Length, benutzer, nachStart, zeiten);

    private static Ereignismuster? Finde(Musterart art, Musterquelle[] quellen, SystemDaten[]? systeme = null, bool server = false) =>
        Zeitmuster.Rechne(quellen, systeme ?? [.. quellen.Select(q => System(q.System))], server).SingleOrDefault(m => m.Art == art);

    [Fact]
    public void Abstand_mit_ueblicher_Streuung() =>
        Assert.Equal(100, Finde(Musterart.Abstand, [Quelle("CTX-W001", Nach(101, 96, 108, 93, 112, 99))])!.Minuten);

    [Fact]
    public void Eine_Nachtpause_stoert_den_Abstand_nicht() =>
        Assert.Equal(100, Finde(Musterart.Abstand, [Quelle("CTX-W001", Nach(100, 99, 101, 100, 540, 100, 98, 102, 100, 100, 101))])!.Minuten);

    [Fact]
    public void Mehrere_Meldungen_je_Mal_zaehlen_als_eine() =>
        Assert.Equal(100, Finde(Musterart.Abstand, [Quelle("CTX-W001", [.. Nach(100, 100, 100, 100, 100, 100).SelectMany(t => new[] { t.AddSeconds(20), t })])])!.Minuten);

    [Theory]
    [InlineData(10, 300, 45, 700, 20, 90)]
    [InlineData(100, 100, 100, 100)]
    [InlineData(2, 2, 2, 2, 2, 2)]
    [InlineData(1440, 1440, 1440, 1440, 1440, 1440)]
    public void Kein_Abstand_bei_Streuung_wenigen_oder_extremen_Abstaenden(params int[] abstaende) =>
        Assert.Null(Finde(Musterart.Abstand, [Quelle("CTX-W001", Nach(abstaende))]));

    [Fact]
    public void Verschiedene_Abstaende_je_System_sind_kein_Muster()
    {
        Musterquelle q100 = Quelle("CTX-W001", Nach(100, 100, 100, 100, 100, 100)), q60 = Quelle("CTX-W002", Nach(60, 60, 60, 60, 60, 60)), ohne = Quelle("CTX-W003", Nach(7, 400)), auch = Quelle("CTX-W004", Nach(9, 200));
        Assert.Null(Finde(Musterart.Abstand, [q100, q60]));
        Assert.NotNull(Finde(Musterart.Abstand, [q100, ohne]));
        Assert.Null(Finde(Musterart.Abstand, [q100, ohne, auch]));
    }

    private static readonly DateTime[] Laeufe = Nach(100, 100, 100, 100, 100);

    [Fact]
    public void Kurz_nach_der_Aktualisierung_der_Richtlinien()
    {
        DateTime[] zeiten = [Beginn.AddMinutes(201), Beginn.AddMinutes(150), Beginn.AddMinutes(102), Beginn.AddMinutes(1)];
        Assert.Equal(new Ereignismuster(Musterart.Richtlinien, 0, 3, 4), Finde(Musterart.Richtlinien, [Quelle("CTX-W001", zeiten)], [System("CTX-W001", Laeufe)]));
        Assert.Null(Finde(Musterart.Richtlinien, [Quelle("CTX-W001", [.. zeiten.Select(z => z.AddMinutes(-3))])], [System("CTX-W001", Laeufe)]));
        Assert.Null(Finde(Musterart.Richtlinien, [Quelle("CTX-W001", zeiten[2..])], [System("CTX-W001", Laeufe)]));
        Assert.Null(Finde(Musterart.Richtlinien, [Quelle("CTX-W001", zeiten)], [System("CTX-W002", Laeufe), System("CTX-W001")]));
    }

    [Fact]
    public void Zeitpunkte_vor_dem_Protokoll_der_Richtlinien_sind_nicht_vergleichbar()
    {
        DateTime[] zeiten = [Beginn.AddMinutes(201), Beginn.AddMinutes(101), Beginn.AddMinutes(1), Beginn.AddDays(-5), Beginn.AddDays(-6), Beginn.AddDays(-7), Beginn.AddDays(-8)];
        Assert.Equal((3, 3), Zeitmuster.NachRichtlinien("CTX-W001", zeiten, [System("CTX-W001", Laeufe, Beginn.AddDays(-1))]));
    }

    /// <summary>Domänencontroller aktualisieren alle 5 Minuten, fast jeder zweite Zeitpunkt träfe zufällig.</summary>
    [Fact]
    public void Sehr_haeufige_Aktualisierung_zaehlt_nicht() =>
        Assert.Equal((0, 0), Zeitmuster.NachRichtlinien("SRV-DC01", [Beginn.AddMinutes(1), Beginn.AddMinutes(6), Beginn.AddMinutes(11)], [System("SRV-DC01", Nach(5, 5, 5, 5, 5))]));

    [Fact]
    public void Doppelte_Stunde_bei_der_Winterzeit_ist_nicht_vergleichbar() =>
        Assert.Equal((1, 1), Zeitmuster.NachRichtlinien("CTX-W001", [Beginn.AddMinutes(101), Beginn.AddMinutes(1)], [System("CTX-W001", Laeufe, doppelt: ["2026-12-29T07:00:00"])]));

    [Fact]
    public void Meist_kurz_nach_dem_Start()
    {
        Assert.Equal((3, 5), Finde(Musterart.Start, [Quelle("CTX-W001", Nach(9, 300, 2), nachStart: 2), Quelle("CTX-W002", Nach(), nachStart: 1)]) is { } m ? (m.Treffer, m.Vergleichbar) : default);
        Assert.Null(Finde(Musterart.Start, [Quelle("CTX-W001", Nach(), nachStart: 1)]));
        Assert.Null(Finde(Musterart.Start, [Quelle("CTX-W001", Nach(9, 300, 2, 50), nachStart: 2)]));
    }

    [Fact]
    public void Jeder_Benutzer_genau_einmal()
    {
        Musterquelle[] einmal = [Quelle("CTX-W001", [], 4, 4), Quelle("CTX-W002", [], 3, 3), Quelle("CTX-W003", [], 5, 5)];
        Assert.NotNull(Finde(Musterart.Benutzer, einmal));
        Assert.Null(Finde(Musterart.Benutzer, einmal, server: true));
        Assert.Null(Finde(Musterart.Benutzer, [einmal[0], Quelle("CTX-W002", [], 3, 2)]));
        Assert.Null(Finde(Musterart.Benutzer, [Quelle("CTX-W001", [], 4)]));
        Assert.Null(Finde(Musterart.Benutzer, [Quelle("CTX-W001", [], 2, 2)]));
    }

    [Fact]
    public void Auf_allen_Workern_aehnlich_oft()
    {
        Musterquelle[] Alle(params int[] n) => [.. n.Select((x, i) => Quelle($"CTX-W00{i + 1}", [], x))];
        Assert.NotNull(Finde(Musterart.Ueberall, Alle(4, 5, 6)));
        Assert.Null(Finde(Musterart.Ueberall, Alle(2, 5, 6)));
        Assert.Null(Finde(Musterart.Ueberall, Alle(4, 5)));
        Assert.Null(Finde(Musterart.Ueberall, Alle(4, 5, 6), [.. Enumerable.Range(1, 4).Select(i => System($"CTX-W00{i}"))]));
        Assert.Null(Finde(Musterart.Ueberall, Alle(4, 5, 6), server: true));
    }

    [Fact]
    public void Reihenfolge_wie_im_Konzept()
    {
        DateTime[] zeiten = [.. Laeufe.Select(l => l.AddMinutes(1))];
        Assert.Equal([Musterart.Richtlinien, Musterart.Abstand, Musterart.Ueberall], Zeitmuster.Rechne([.. Enumerable.Range(1, 3).Select(i => Quelle($"CTX-W00{i}", zeiten))], [.. Enumerable.Range(1, 3).Select(i => System($"CTX-W00{i}", Laeufe))], false).Select(m => m.Art));
    }
}
