using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AssessmentAssistent.Akten;
using AssessmentAssistent.Start;
using AssessmentAssistent.Updates;

namespace AssessmentAssistent.Tests;

/// <summary>Antwortet wie die Schnittstelle von GitHub: Die Datei liegt hinter einer Weiterleitung auf einen anderen Rechner.</summary>
public sealed class NachgestelltesGitHub : HttpMessageHandler
{
    private readonly ECDsa _signierer = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public string Version { get; set; } = "0.2.1";
    public byte[] Datei { get; set; } = Encoding.ASCII.GetBytes("Neues Programm");
    public string? Sig { get; set; }
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public string Speicher { get; set; } = "https://speicher.example/datei";
    public bool Abbruch { get; set; }
    public bool KeinNetz { get; set; }
    public Action? BeimLaden { get; set; }
    public byte[]? Liste { get; set; }
    public string? ListeNach { get; set; }
    public List<string> Kopfzeilen { get; } = [];
    public List<(string Adresse, bool Angemeldet)> Anfragen { get; } = [];

    public string Oeffentlich => _signierer.ExportSubjectPublicKeyInfoPem();
    public string Name => $"AssessmentAssistent-{Version}.msi";

    public Updatequelle Quelle(string installiert = "0.2.0") => new(installiert, v => $"AssessmentAssistent-{v}.msi", OhneSchluessel ? [] : [Oeffentlich]);
    public bool OhneSchluessel { get; init; }

    public string Signiert(string name, string version)
    {
        var ordner = Directory.CreateTempSubdirectory("aa-gh-");
        try
        {
            var pfad = Path.Combine(ordner.FullName, name);
            File.WriteAllBytes(pfad, Datei);
            return Signatur.Signiere(pfad, version, _signierer);
        }
        finally { ordner.Delete(recursive: true); }
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
    {
        if (KeinNetz) throw new HttpRequestException("kein Netz");
        var adresse = anfrage.RequestUri!.AbsoluteUri;
        lock (Anfragen) Anfragen.Add((adresse, anfrage.Headers.Authorization is not null));
        if (adresse == Sicherheit.Listenablage.Adresse)
        {
            Kopfzeilen.AddRange(anfrage.Headers.Select(k => k.Key).Order());
            if (Abbruch) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new Abbrechend(Liste!)) });
            if (ListeNach is not null) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new(ListeNach) } });
            if (Status != HttpStatusCode.OK) return Antwort(Status, "");
            return Liste is null ? Antwort(HttpStatusCode.NotFound, "") : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Liste) });
        }
        const string api = "https://api.github.com/repos/guykru/Assessment-Assistent/releases/";
        if (adresse == api + "latest")
            return Antwort(Status, JsonSerializer.Serialize(new
            {
                tag_name = "v" + Version,
                body = "Schnellerer Import <b>neu</b>",
                published_at = "2027-01-09T08:00:00Z",
                assets = new[]
                {
                    new { name = Name, url = api + "assets/1", size = Datei.Length },
                    new { name = Name + ".sig", url = api + "assets/2", size = 300 },
                },
            }));
        if (adresse == api + "assets/2") return Antwort(HttpStatusCode.OK, Sig ?? Signiert(Name, Version));
        if (adresse == api + "assets/1")
        {
            var weiter = new HttpResponseMessage(HttpStatusCode.Found);
            weiter.Headers.Location = new(Speicher);
            return Task.FromResult(weiter);
        }
        if (adresse == Speicher)
        {
            BeimLaden?.Invoke();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = Abbruch ? new StreamContent(new Abbrechend(Datei)) : new ByteArrayContent(Datei) });
        }
        return Antwort(HttpStatusCode.NotFound, "{}");
    }

    private static Task<HttpResponseMessage> Antwort(HttpStatusCode status, string text) =>
        Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(text) });

    private sealed class Abbrechend(byte[] anfang) : MemoryStream(anfang)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> ziel, CancellationToken ct = default) =>
            Position == Length ? throw new IOException("Verbindung weg") : base.ReadAsync(ziel, ct);
    }
}

public sealed class SchluesselImSpeicher : ISchluesselablage
{
    public string? Wert { get; set; }
    public bool Aenderbar { get; init; } = true;
    public bool Unlesbar { get; set; }
    public bool Vorhanden => Wert is not null;
    public string? Lesen() => Unlesbar ? throw Schluesselart.NichtLesbar() : Wert;
    public void Speichern(string schluessel) => Wert = schluessel;
    public void Entfernen() => Wert = null;
}

public sealed class NachgestellterInstallierer : IInstallierer
{
    public string? Hindernis { get; set; }
    public bool Temporaer { get; set; }
    public Exception? Fehler { get; set; }
    public Action? BeimStart { get; set; }
    public List<string> Gestartet { get; } = [];
    public void Pruefe() { if (Hindernis is not null) throw new Abgelehnt(409, Hindernis); }
    public void Starte(string datei, string version)
    {
        if (Fehler is not null) throw Fehler;
        BeimStart?.Invoke();
        Gestartet.Add(File.ReadAllText(datei));
    }
    public void Aufraeumen() { }
}
