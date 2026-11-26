using TupZak.Embedding.Models;

namespace TupZak.Embedding.Services;

/// <summary>
/// Wymagania konieczne, sprawdzane na danych miejsca, a nie przez podobieństwo.
/// Podobieństwo mówi, co jest zbliżone znaczeniowo. Wymaganie „bez schodów” musi być spełnione dosłownie.
/// </summary>
public sealed record PlaceFilter(bool RequireStepFreeEntrance)
{
    public static PlaceFilter None { get; } = new(false);

    // Prosta reguła słów kluczowych: przejrzysta dla studenta, łatwa do zmiany.
    private static readonly string[] StepFreeKeywords =
    [
        "bez schod", "bez stopni", "wózk", "wózek", "wozek", "niepełnospraw", "niepelnospraw",
    ];

    /// <summary>Wyciąga wymagania konieczne z pytania. Reguły są jawne, nie wnioskuje ich model.</summary>
    public static PlaceFilter FromQuery(string query)
    {
        string normalized = query.ToLowerInvariant();
        bool stepFree = StepFreeKeywords.Any(k => normalized.Contains(k, StringComparison.Ordinal));
        return new PlaceFilter(stepFree);
    }

    public bool Matches(Place place) => !RequireStepFreeEntrance || place.StepFreeEntrance;

    public IReadOnlyList<string> Describe()
    {
        var list = new List<string>();
        if (RequireStepFreeEntrance)
            list.Add("wejście bez schodów");
        return list;
    }
}
