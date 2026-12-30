using System.Security.Cryptography;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Updates;

namespace AssessmentAssistent.Sicherheit;

/// <summary>Womit eine Akte bewertet wird.</summary>
/// <param name="Liste">Leer, solange keine geladen ist.</param>
public sealed record Programmgrundlage(IReadOnlyList<Produkt> Produkte, Sicherheitsliste? Liste, string? Pruefsumme)
{
    public static Programmgrundlage Aus(IReadOnlyList<Produkt> produkte, byte[] liste) => new(produkte, Sicherheitsliste.Lies(liste, produkte), Convert.ToHexString(SHA256.HashData(liste)));
}

/// <param name="Produkte">So viele Produkte nennt die Liste, ohne Liste die App.</param>
/// <param name="Alt">Die Liste ist mindestens so alt wie in den Einstellungen angegeben.</param>
public sealed record Listenstand(DateTime? Erstellt, int Produkte, int NichtAusgewertet, int Tage, bool Alt)
{
    public static Listenstand Aus(Programmgrundlage g, int listeTage)
    {
        if (g.Liste is not { } liste) return new(null, g.Produkte.Count, 0, 0, false);
        var tage = Math.Max(0, (int)(DateTime.UtcNow - liste.Erstellt).TotalDays);
        return new(liste.Erstellt, liste.Produkte.Count, liste.Produkte.Sum(p => p.Offen.Count), tage, tage >= listeTage);
    }
}

/// <summary>Die Sicherheitsliste auf diesem Gerät. Geladen wird nur auf Klick und immer die ganze: Die Anfrage verrät nichts über einen Kunden.</summary>
public sealed class Listenablage(string ordner, IReadOnlyList<Produkt> produkte, GitHubLader lader, string adresse = Listenablage.Adresse)
{
    public const string Adresse = "https://raw.githubusercontent.com/guykru/Assessment-Assistent/sicherheitsliste/sicherheitsliste.json";
    private const string Folge = "Die bisherige Liste bleibt.";

    private readonly string _datei = Path.Combine(ordner, "sicherheitsliste.json");
    private readonly SemaphoreSlim _einzeln = new(1, 1);
    private readonly Lock _sperre = new();
    private volatile Programmgrundlage? _grundlage;

    public Programmgrundlage Grundlage
    {
        get
        {
            if (_grundlage is { } fertig) return fertig;
            lock (_sperre) return _grundlage ??= LiesDatei();
        }
    }

    public Listenstand Stand(int listeTage) => Listenstand.Aus(Grundlage, listeTage);

    public async Task<Listenstand> Laden(int listeTage, CancellationToken ct)
    {
        if (!_einzeln.Wait(0, CancellationToken.None)) throw new Abgelehnt(409, "Die Liste wird schon geladen.");
        try
        {
            using var inhalt = new MemoryStream();
            var ziel = new Uri(adresse);
            await lader.Laden(ziel, ziel, new("application/json", Sicherheitsliste.HoechstensBytes, $"Bei GitHub liegt keine Sicherheitsliste. {Folge}", Folge), inhalt, ct);
            var neu = Lies(inhalt.ToArray());
            if (neu.Liste!.Erstellt < Grundlage.Liste?.Erstellt) throw new Abgelehnt(409, $"Die Liste bei GitHub ist älter als die vorhandene. {Folge}");
            Speichern(inhalt.ToArray());
            _grundlage = neu;
            return Stand(listeTage);
        }
        finally { _einzeln.Release(); }
    }

    private Programmgrundlage Lies(byte[] inhalt)
    {
        try { return Programmgrundlage.Aus(produkte, inhalt); }
        catch (InvalidDataException e) { throw new Abgelehnt(409, $"{e.Message} {Folge}"); }
    }

    /// <summary>Erst ganz schreiben, dann ersetzen: Ein Abbruch lässt nie eine halbe Liste zurück.</summary>
    private void Speichern(byte[] inhalt)
    {
        var halb = _datei + ".neu";
        try
        {
            File.WriteAllBytes(halb, inhalt);
            File.Move(halb, _datei, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new Abgelehnt(409, $"Die Liste lässt sich nicht speichern. {Folge}");
        }
    }

    /// <summary>Unlesbar zählt wie nicht vorhanden. Ein neues Laden behebt es, und bis dahin heisst es «nicht prüfbar».</summary>
    private Programmgrundlage LiesDatei()
    {
        try { if (File.Exists(_datei)) return Programmgrundlage.Aus(produkte, File.ReadAllBytes(_datei)); }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { }
        return new(produkte, null, null);
    }
}
