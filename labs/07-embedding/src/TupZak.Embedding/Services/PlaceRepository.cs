using System.Text.Json;
using TupZak.Embedding.Models;

namespace TupZak.Embedding.Services;

/// <summary>
/// Wczytuje campus-places.json i sprawdza spójność z danymi GeoJSON.
/// Błędne dane zatrzymują aplikację od razu, zamiast po cichu dawać złe wyniki.
/// </summary>
public static class PlaceRepository
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static IReadOnlyList<Place> Load(string path, CampusMap map)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Brak pliku z miejscami: {path}", path);

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var places = doc.RootElement.GetProperty("places").Deserialize<List<Place>>(Options) ?? [];

        Validate(places, map);
        return places;
    }

    public static void Validate(IReadOnlyList<Place> places, CampusMap map)
    {
        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var place in places)
        {
            if (!seen.Add(place.Id))
                errors.Add($"Powtórzony identyfikator miejsca: {place.Id}.");
            if (string.IsNullOrWhiteSpace(place.Description))
                errors.Add($"Miejsce {place.Id} nie ma opisu. Bez opisu nie da się policzyć embeddingu.");
            if (!map.Buildings.ContainsKey(place.BuildingId))
                errors.Add($"Miejsce {place.Id}: nieznany budynek {place.BuildingId}.");
            if (!map.Entrances.TryGetValue(place.EntranceId, out var entrance))
                errors.Add($"Miejsce {place.Id}: nieznane wejście {place.EntranceId}.");
            else if (!entrance.BuildingId.Equals(place.BuildingId, StringComparison.OrdinalIgnoreCase))
                errors.Add($"Miejsce {place.Id}: wejście {place.EntranceId} należy do budynku {entrance.BuildingId}, a nie {place.BuildingId}.");
        }

        if (errors.Count > 0)
            throw new InvalidDataException("Niespójne dane miejsc:\n" + string.Join("\n", errors));
    }
}
