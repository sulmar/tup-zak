using System.Net.Http;
using TupZak.Embedding.Models;
using TupZak.Embedding.Services;

namespace TupZak.Embedding.Tests;

/// <summary>Atrapa klienta: zwraca z góry ustalone wektory, bez uruchamiania Ollamy.</summary>
public sealed class FakeEmbeddingClient(Dictionary<string, float[]> vectors) : IEmbeddingClient
{
    public int CallCount { get; private set; }
    public List<string> Inputs { get; } = [];

    public Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken = default)
    {
        CallCount++;
        Inputs.AddRange(inputs);
        IReadOnlyList<float[]> result = inputs.Select(i => vectors[i]).ToList();
        return Task.FromResult(result);
    }
}

public class SearchTests
{
    private static Place MakePlace(string id, bool stepFree = true, string description = "opis") =>
        new(id, $"Miejsce {id}", "A", "A2", description, ["tag"], ["udogodnienie"], Quiet: true, Food: false, StepFreeEntrance: stepFree);

    [Fact]
    public void Cosine_IdenticalVectors_ReturnsOne()
    {
        Assert.Equal(1, VectorMath.Cosine([1f, 2f, 3f], [1f, 2f, 3f]), 6);
    }

    [Fact]
    public void Cosine_OrthogonalVectors_ReturnsZero()
    {
        Assert.Equal(0, VectorMath.Cosine([1f, 0f], [0f, 1f]), 6);
    }

    [Fact]
    public void Cosine_OppositeVectors_ReturnsMinusOne()
    {
        Assert.Equal(-1, VectorMath.Cosine([1f, 1f], [-2f, -2f]), 6);
    }

    [Fact]
    public void Cosine_IgnoresLength()
    {
        Assert.Equal(1, VectorMath.Cosine([1f, 1f], [10f, 10f]), 6);
    }

    [Fact]
    public void Cosine_ZeroVector_ReturnsZeroInsteadOfNaN()
    {
        Assert.Equal(0, VectorMath.Cosine([0f, 0f], [1f, 1f]));
    }

    [Fact]
    public void Cosine_DifferentDimensions_Throws()
    {
        Assert.Throws<ArgumentException>(() => VectorMath.Cosine([1f], [1f, 2f]));
    }

    [Fact]
    public async Task Search_RanksByCosineSimilarity_AndReturnsTopThree()
    {
        var places = new[] { MakePlace("P1"), MakePlace("P2"), MakePlace("P3"), MakePlace("P4") };
        var vectors = new Dictionary<string, float[]>
        {
            ["P1"] = [0f, 1f],
            ["P2"] = [1f, 0f],
            ["P3"] = [0.9f, 0.1f],
            ["P4"] = [-1f, 0f],
        };
        var client = new FakeEmbeddingClient(new()
        {
            [PlaceSearch.QueryText("pytanie")] = [1f, 0f],
        });
        var search = new PlaceSearch(places, vectors, client);

        var result = await search.SearchAsync("pytanie");

        Assert.False(result.NoCandidates);
        Assert.Equal(["P2", "P3", "P1"], result.Matches.Select(m => m.Place.Id).ToArray());
        Assert.True(result.Matches[0].Similarity >= result.Matches[1].Similarity);
    }

    [Fact]
    public async Task Search_WithStepFreeRequirement_ExcludesPlacesWithStairs()
    {
        var places = new[] { MakePlace("P1", stepFree: false), MakePlace("P2", stepFree: true) };
        var vectors = new Dictionary<string, float[]> { ["P1"] = [1f, 0f], ["P2"] = [0f, 1f] };
        var client = new FakeEmbeddingClient(new() { [PlaceSearch.QueryText("szukam miejsca bez schodów")] = [1f, 0f] });
        var search = new PlaceSearch(places, vectors, client);

        var result = await search.SearchAsync("szukam miejsca bez schodów");

        Assert.Equal(["P2"], result.Matches.Select(m => m.Place.Id).ToArray());
    }

    [Fact]
    public async Task Search_NoPlaceMatchesRequirement_ReportsNoCandidatesWithoutCallingModel()
    {
        var places = new[] { MakePlace("P1", stepFree: false) };
        var vectors = new Dictionary<string, float[]> { ["P1"] = [1f, 0f] };
        var client = new FakeEmbeddingClient(new());
        var search = new PlaceSearch(places, vectors, client);

        var result = await search.SearchAsync("wejście bez schodów");

        Assert.True(result.NoCandidates);
        Assert.Empty(result.Matches);
        Assert.Equal(0, client.CallCount);
    }

    [Theory]
    [InlineData("Szukam miejsca z wejściem bez schodów", true)]
    [InlineData("Wejście dla wózka?", true)]
    [InlineData("wózek", true)]
    [InlineData("Gdzie mogę w ciszy przygotować się do egzaminu?", false)]
    public void Filter_DetectsStepFreeRequirementFromText(string query, bool expected)
    {
        Assert.Equal(expected, PlaceFilter.FromQuery(query).RequireStepFreeEntrance);
    }

    [Fact]
    public async Task Store_ComputesOnce_ThenReusesCachedVectors()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var places = new[] { MakePlace("P1", description: "a"), MakePlace("P2", description: "b") };
            var vectors = new Dictionary<string, float[]>
            {
                [PlaceSearch.DocumentText(places[0])] = [1f, 0f],
                [PlaceSearch.DocumentText(places[1])] = [0f, 1f],
            };
            var client = new FakeEmbeddingClient(vectors);
            var store = new PlaceEmbeddingStore(Path.Combine(dir, "cache.json"), "test-model");

            var first = await store.GetOrComputeAsync(places, client);
            var second = await store.GetOrComputeAsync(places, client);

            Assert.Equal(1, client.CallCount);
            Assert.Equal(first["P1"], second["P1"]);
            Assert.Equal([0f, 1f], second["P2"]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Store_RecomputesOnlyChangedDescription()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var original = new[] { MakePlace("P1", description: "stary opis"), MakePlace("P2", description: "bez zmian") };
            var updated = new[] { MakePlace("P1", description: "nowy opis"), MakePlace("P2", description: "bez zmian") };
            var vectors = new Dictionary<string, float[]>
            {
                [PlaceSearch.DocumentText(original[0])] = [1f, 0f],
                [PlaceSearch.DocumentText(original[1])] = [0f, 1f],
                [PlaceSearch.DocumentText(updated[0])] = [0.5f, 0.5f],
            };
            var client = new FakeEmbeddingClient(vectors);
            var store = new PlaceEmbeddingStore(Path.Combine(dir, "cache.json"), "test-model");

            await store.GetOrComputeAsync(original, client);
            var result = await store.GetOrComputeAsync(updated, client);

            Assert.Equal(2, client.CallCount);
            Assert.Equal([0.5f, 0.5f], result["P1"]);
            Assert.Equal(3, client.Inputs.Count); // 2 przy pierwszym zapisie + 1 zmieniony opis
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Client_WhenOllamaIsDown_ThrowsFriendlyException()
    {
        using var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:1/"), Timeout = TimeSpan.FromSeconds(5) };
        var client = new OllamaEmbeddingClient(http, "embeddinggemma");

        var ex = await Assert.ThrowsAsync<OllamaUnavailableException>(() => client.EmbedAsync(["test"]));

        Assert.Contains("ollama serve", ex.Message);
    }

    [Fact]
    public void Repository_RejectsEntranceFromAnotherBuilding()
    {
        var map = TestData.LoadMap();
        var bad = new[] { new Place("X1", "Złe", "A", "B1", "opis", [], [], false, false, true) };

        var ex = Assert.Throws<InvalidDataException>(() => PlaceRepository.Validate(bad, map));

        Assert.Contains("należy do budynku B", ex.Message);
    }

    [Fact]
    public void RealData_LoadsAndValidates()
    {
        var map = TestData.LoadMap();
        var places = PlaceRepository.Load(Path.Combine(TestData.DataDirectory, "campus-places.json"), map);

        Assert.True(places.Count >= 5);
        Assert.Contains(places, p => p.StepFreeEntrance);
        Assert.Contains(places, p => !p.StepFreeEntrance);
    }
}

public static class TestData
{
    /// <summary>Szuka katalogu data/ w górę od katalogu bin testów.</summary>
    public static string DataDirectory
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "data", "campus-places.json")))
                dir = dir.Parent;
            return dir is null
                ? throw new DirectoryNotFoundException("Nie znaleziono data/campus-places.json.")
                : Path.Combine(dir.FullName, "data");
        }
    }

    public static CampusMap LoadMap() => CampusMap.Load(DataDirectory);
}
