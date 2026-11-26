using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TupZak.Embedding.Models;

namespace TupZak.Embedding.Services;

/// <summary>
/// Trwały cache embeddingów opisów miejsc (data/place-embeddings.json).
/// Embedding każdego miejsca liczymy raz. Przy kolejnych pytaniach korzystamy z zapisanych wektorów.
/// Ponowne liczenie następuje tylko wtedy, gdy zmieni się tekst opisu albo model.
/// </summary>
public sealed class PlaceEmbeddingStore(string path, string model)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public async Task<IReadOnlyDictionary<string, float[]>> GetOrComputeAsync(
        IReadOnlyList<Place> places,
        IEmbeddingClient client,
        bool rebuild = false,
        CancellationToken cancellationToken = default)
    {
        var cache = !rebuild ? Load() : null;
        var entries = cache?.Model == model ? cache.Places : new Dictionary<string, CacheEntry>();

        var result = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<(Place Place, string Hash)>();

        foreach (var place in places)
        {
            string hash = Hash(PlaceSearch.DocumentText(place));
            if (entries.TryGetValue(place.Id, out var entry) && entry.Hash == hash && entry.Vector.Length > 0)
                result[place.Id] = entry.Vector;
            else
                missing.Add((place, hash));
        }

        bool changed = missing.Count > 0 || entries.Count != places.Count || cache?.Model != model;
        if (missing.Count > 0)
        {
            var vectors = await client.EmbedAsync(
                missing.Select(m => PlaceSearch.DocumentText(m.Place)).ToList(), cancellationToken);

            for (int i = 0; i < missing.Count; i++)
            {
                result[missing[i].Place.Id] = vectors[i];
                entries[missing[i].Place.Id] = new CacheEntry(missing[i].Hash, vectors[i]);
            }
        }

        // Usuń z cache miejsca, których już nie ma w danych.
        var known = places.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var stale in entries.Keys.Where(k => !known.Contains(k)).ToList())
        {
            entries.Remove(stale);
            changed = true;
        }

        if (changed)
            Save(new CacheFile(model, entries));

        return result;
    }

    private CacheFile? Load()
    {
        if (!File.Exists(path))
            return null;
        try
        {
            return JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(path), Options);
        }
        catch (JsonException)
        {
            // Uszkodzony cache nie blokuje pracy: zostanie odtworzony.
            return null;
        }
    }

    private void Save(CacheFile file) => File.WriteAllText(path, JsonSerializer.Serialize(file, Options));

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public sealed record CacheFile(string Model, Dictionary<string, CacheEntry> Places);

    public sealed record CacheEntry(string Hash, float[] Vector);
}
