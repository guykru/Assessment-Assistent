using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AssessmentAssistent.Sicherheit;

/// <summary>Version aus Zahlen und Punkten. Fehlende Stellen gelten als 0, alles andere ist keine Version.</summary>
[JsonConverter(typeof(Umwandler))]
public sealed partial class Produktversion : IComparable<Produktversion>, IEquatable<Produktversion>
{
    private const int Stellen = 6;
    private readonly string _text;
    private readonly long[] _zahlen;

    private Produktversion(string text, long[] zahlen) => (_text, _zahlen) = (text, zahlen);

    public static Produktversion? Lies(string? text)
    {
        if (text is null || !Form().IsMatch(text)) return null;
        var zahlen = new long[Stellen];
        foreach (var (i, teil) in text.Split('.').Index()) zahlen[i] = long.Parse(teil, NumberStyles.None, CultureInfo.InvariantCulture);
        return new(text, zahlen);
    }

    /// <summary>Die ersten Stellen, zum Beispiel «10.0.17763» als Build von Windows oder «8.0» als Zweig von .NET.</summary>
    public string Beginn(int stellen) => string.Join('.', _zahlen.Take(stellen));

    public int CompareTo(Produktversion? andere) => andere is null ? 1 : _zahlen.AsSpan().SequenceCompareTo(andere._zahlen);

    public bool Equals(Produktversion? andere) => andere is not null && CompareTo(andere) == 0;

    public override bool Equals(object? obj) => Equals(obj as Produktversion);

    public override int GetHashCode() => _zahlen.Aggregate(0, HashCode.Combine);

    public override string ToString() => _text;

    [GeneratedRegex(@"^[0-9]{1,12}(\.[0-9]{1,12}){0,5}\z")]
    private static partial Regex Form();

    private sealed class Umwandler : JsonConverter<Produktversion>
    {
        public override Produktversion Read(ref Utf8JsonReader leser, Type typ, JsonSerializerOptions optionen) =>
            Lies(leser.TokenType == JsonTokenType.String ? leser.GetString() : null) ?? throw new JsonException("Version ist nicht lesbar");

        public override void Write(Utf8JsonWriter schreiber, Produktversion wert, JsonSerializerOptions optionen) => schreiber.WriteStringValue(wert.ToString());
    }
}
