using TupZak.Embedding.Models;

namespace TupZak.Embedding.Services;

/// <summary>
/// Wspólny serwis wyszukiwania dla UI. Embeddingi miejsc są ładowane przy pierwszym zapytaniu,
/// a nie przy starcie, więc aplikacja uruchamia się nawet bez Ollamy. Błąd wraca do klienta jako 503.
/// </summary>
public sealed class PlaceSearchService : IDisposable
{
    private readonly IReadOnlyList<Place> _places;
    private readonly HttpClient _http;
    private readonly OllamaEmbeddingClient _client;
    private readonly PlaceEmbeddingStore _store;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private PlaceSearch? _search;

    public PlaceSearchService(AppSettings settings, IReadOnlyList<Place> places)
    {
        _places = places;
        _http = new HttpClient
        {
            BaseAddress = new Uri(settings.OllamaUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(60),
        };
        _client = new OllamaEmbeddingClient(_http, settings.Model);
        _store = new PlaceEmbeddingStore(Path.Combine(settings.DataDirectory, "place-embeddings.json"), settings.Model);
    }

    public async Task<PlaceSearchResult> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        var search = await GetSearchAsync(cancellationToken);
        return await search.SearchAsync(query, null, 3, cancellationToken);
    }

    private async Task<PlaceSearch> GetSearchAsync(CancellationToken cancellationToken)
    {
        if (_search is not null)
            return _search;

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            _search ??= new PlaceSearch(
                _places,
                await _store.GetOrComputeAsync(_places, _client, rebuild: false, cancellationToken),
                _client);
            return _search;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public void Dispose()
    {
        _http.Dispose();
        _initLock.Dispose();
    }
}
