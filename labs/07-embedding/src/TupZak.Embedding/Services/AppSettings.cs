namespace TupZak.Embedding.Services;

/// <summary>Konfiguracja przez zmienne środowiskowe, z wartościami domyślnymi dla labu.</summary>
public sealed record AppSettings(string OllamaUrl, string Model, string DataDirectory)
{
    public static AppSettings FromEnvironment() => new(
        Environment.GetEnvironmentVariable("TUPZAK_OLLAMA_URL") ?? "http://localhost:11434",
        Environment.GetEnvironmentVariable("TUPZAK_EMBEDDING_MODEL") ?? "embeddinggemma",
        Environment.GetEnvironmentVariable("TUPZAK_DATA_DIR") is { } dir
            ? Path.GetFullPath(dir)
            : FindDataDirectory());

    /// <summary>
    /// Szuka katalogu data/ z campus-places.json w górę od bieżącego katalogu i od katalogu programu.
    /// Dzięki temu aplikacja działa niezależnie od tego, skąd ją uruchomiono.
    /// </summary>
    public static string FindDataDirectory()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "data");
                if (File.Exists(Path.Combine(candidate, "campus-places.json")))
                    return candidate;
            }
        }

        return Path.GetFullPath("data");
    }
}
