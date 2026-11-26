using TupZak.Embedding.Models;

namespace TupZak.Embedding.Services;

public sealed record PlaceMatch(Place Place, double Similarity);

public sealed record PlaceSearchResult(PlaceFilter Filter, IReadOnlyList<PlaceMatch> Matches, bool NoCandidates);

/// <summary>
/// Wyszukiwanie miejsc: filtr wymagań → embedding pytania → podobieństwo cosinusowe → top N.
/// Embeddingi miejsc są przekazane z cache, więc przy zapytaniu liczony jest tylko wektor pytania.
/// </summary>
public sealed class PlaceSearch(
    IReadOnlyList<Place> places,
    IReadOnlyDictionary<string, float[]> placeVectors,
    IEmbeddingClient client)
{
    // Prefiksy zgodne z kartą modelu EmbeddingGemma: inaczej formatujemy zapytanie, a inaczej dokument.
    public static string QueryText(string query) => $"task: search result | query: {query}";

    public static string DocumentText(Place place) =>
        $"title: {place.Name} | text: {place.Description} " +
        $"Słowa kluczowe: {string.Join(", ", place.Tags)}. " +
        $"Udogodnienia: {string.Join(", ", place.Amenities)}.";

    public async Task<PlaceSearchResult> SearchAsync(
        string query,
        PlaceFilter? filter = null,
        int top = 3,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("Pytanie nie może być puste.", nameof(query));

        filter ??= PlaceFilter.FromQuery(query);

        var candidates = places.Where(filter.Matches).ToList();
        if (candidates.Count == 0)
            return new PlaceSearchResult(filter, [], NoCandidates: true);

        var queryVector = (await client.EmbedAsync([QueryText(query)], cancellationToken))[0];

        var matches = candidates
            .Select(p => new PlaceMatch(p, VectorMath.Cosine(queryVector, placeVectors[p.Id])))
            .OrderByDescending(m => m.Similarity)
            .ThenBy(m => m.Place.Id, StringComparer.Ordinal)
            .Take(top)
            .ToList();

        return new PlaceSearchResult(filter, matches, NoCandidates: false);
    }
}
