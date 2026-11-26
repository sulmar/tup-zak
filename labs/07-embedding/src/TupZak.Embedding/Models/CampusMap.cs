using System.Text.Json;

namespace TupZak.Embedding.Models;

/// <summary>Obrys budynku jako wierzchołki [x, y] w metrach (pierwszy pierścień Polygon).</summary>
public sealed record Building(string Id, string Name, double[][] Outline);

public sealed record Entrance(string Id, string BuildingId, string Name, double X, double Y);

/// <summary>
/// Budynki i wejścia wczytane z plików GeoJSON (data/building-*.geojson).
/// Współrzędne są lokalne, w metrach: x rośnie na wschód, y na północ.
/// </summary>
public sealed class CampusMap
{
    public IReadOnlyDictionary<string, Building> Buildings { get; }
    public IReadOnlyDictionary<string, Entrance> Entrances { get; }

    private CampusMap(IReadOnlyDictionary<string, Building> buildings, IReadOnlyDictionary<string, Entrance> entrances)
    {
        Buildings = buildings;
        Entrances = entrances;
    }

    public static CampusMap Load(string dataDirectory)
    {
        if (!Directory.Exists(dataDirectory))
            throw new DirectoryNotFoundException($"Brak katalogu danych: {dataDirectory}");

        var buildings = new Dictionary<string, Building>(StringComparer.OrdinalIgnoreCase);
        var entrances = new Dictionary<string, Entrance>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in Directory.GetFiles(dataDirectory, "building-*.geojson").OrderBy(f => f, StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var feature in doc.RootElement.GetProperty("features").EnumerateArray())
            {
                var props = feature.GetProperty("properties");
                string id = props.GetProperty("id").GetString()!;
                string kind = props.GetProperty("kind").GetString()!;
                string name = props.TryGetProperty("name", out var n) ? n.GetString() ?? id : id;

                switch (kind)
                {
                    case "building":
                        buildings[id] = new Building(id, name, ReadOutline(feature.GetProperty("geometry")));
                        break;
                    case "entrance":
                        var coords = feature.GetProperty("geometry").GetProperty("coordinates");
                        entrances[id] = new Entrance(
                            id,
                            props.GetProperty("buildingId").GetString()!,
                            name,
                            coords[0].GetDouble(),
                            coords[1].GetDouble());
                        break;
                }
            }
        }

        return new CampusMap(buildings, entrances);
    }

    private static double[][] ReadOutline(JsonElement geometry)
    {
        if (!geometry.TryGetProperty("type", out var type) || type.GetString() != "Polygon")
            return [];

        return geometry.GetProperty("coordinates")[0]
            .EnumerateArray()
            .Select(p => new[] { p[0].GetDouble(), p[1].GetDouble() })
            .ToArray();
    }

}
