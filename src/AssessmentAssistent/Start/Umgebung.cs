using System.Net;

namespace AssessmentAssistent.Start;

/// <summary>
/// Eigenes Gerät oder Container. Die Marke legt nur das Dockerfile an, neben das Programm:
/// Eine Umgebungsvariable könnte die App sonst aus Versehen für das ganze Netz öffnen.
/// </summary>
public sealed record Umgebung(bool ImContainer)
{
    public static Umgebung Lesen(string programmordner) => new(File.Exists(Path.Combine(programmordner, "im-container")));

    /// <summary>Im Container alle Adressen, sonst wäre er von aussen nicht erreichbar. Die Freigabe des Ports begrenzt docker-compose.yml.</summary>
    public IPEndPoint Lauscht => ImContainer ? new(IPAddress.Any, 8080) : new(IPAddress.Loopback, Programm.Port);

    /// <summary>«wal» braucht gemeinsamen Speicher neben der Datei. Auf Ordnern, die Docker vom Gerät einbindet, ist er nicht zugesichert.</summary>
    public string Journal => ImContainer ? "truncate" : "wal";
}
