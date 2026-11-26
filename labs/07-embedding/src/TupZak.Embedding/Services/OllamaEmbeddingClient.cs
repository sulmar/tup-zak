using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TupZak.Embedding.Services;

/// <summary>Ollama jest niedostępna albo nie ma w niej wymaganego modelu. Komunikat jest przeznaczony dla studenta.</summary>
public sealed class OllamaUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Zamienia teksty na wektory. Osobny interfejs pozwala testować wyszukiwanie bez uruchomionej Ollamy.</summary>
public interface IEmbeddingClient
{
    Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken = default);
}

/// <summary>
/// Klient HTTP dla endpointu /api/embed Ollamy, np. z modelem embeddinggemma.
/// Model nie prowadzi rozmowy: tylko zwraca wektor dla każdego tekstu.
/// </summary>
public sealed class OllamaEmbeddingClient(HttpClient http, string model) : IEmbeddingClient
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string Model => model;

    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken = default)
    {
        if (inputs.Count == 0)
            return [];

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync("api/embed", new { model, input = inputs }, Options, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new OllamaUnavailableException(
                $"Nie mogę połączyć się z Ollamą ({http.BaseAddress}). Uruchom ją poleceniem `ollama serve`.", ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new OllamaUnavailableException(
                    $"Model „{model}” nie jest pobrany w Ollamie. Uruchom `ollama pull {model}`.");
            if (!response.IsSuccessStatusCode)
                throw new OllamaUnavailableException($"Ollama zwróciła błąd HTTP {(int)response.StatusCode}.");

            var body = await response.Content.ReadFromJsonAsync<EmbedResponse>(Options, cancellationToken);
            if (body?.Embeddings is null || body.Embeddings.Count != inputs.Count)
                throw new OllamaUnavailableException("Ollama zwróciła nieoczekiwaną odpowiedź na żądanie embeddingu.");

            return body.Embeddings;
        }
    }

    private sealed record EmbedResponse(List<float[]> Embeddings);
}
