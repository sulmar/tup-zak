using TupZak.Embedding.Models;
using TupZak.Embedding.Services;

namespace TupZak.Embedding.Web;

public sealed record SearchRequest(string? Query);

public sealed record PlaceView(
    string Id,
    string Name,
    string Description,
    string[] Tags,
    string[] Amenities,
    string BuildingId,
    string BuildingName,
    string EntranceId,
    string EntranceName,
    double X,
    double Y,
    bool Quiet,
    bool Food,
    bool StepFreeEntrance);

public sealed record ResultView(int Rank, double Similarity, PlaceView Place);

public sealed record SearchResponse(
    string Query,
    IReadOnlyList<string> Requirements,
    bool NoCandidates,
    string? Message,
    IReadOnlyList<ResultView> Results);

/// <summary>
/// Serwer HTTP z UI (wwwroot/) i małym API. Logika wyszukiwania jest w Services,
/// a tu tylko przekładamy wyniki na JSON dla przeglądarki.
/// </summary>
public static class WebHost
{
    public static async Task RunAsync(AppSettings settings)
    {
        // Brak argumentów dla WebApplication: konfiguracja idzie przez zmienne środowiskowe (AppSettings).
        var builder = WebApplication.CreateBuilder(Array.Empty<string>());
        builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "http://localhost:5155");

        var map = CampusMap.Load(settings.DataDirectory);
        var places = PlaceRepository.Load(Path.Combine(settings.DataDirectory, "campus-places.json"), map);

        builder.Services.AddSingleton(map);
        builder.Services.AddSingleton<IReadOnlyList<Place>>(places);
        builder.Services.AddSingleton(new PlaceSearchService(settings, places));

        var app = builder.Build();
        app.UseDefaultFiles();
        app.UseStaticFiles();

        app.MapGet("/api/campus", (CampusMap m, IReadOnlyList<Place> ps) => new
        {
            buildings = m.Buildings.Values,
            entrances = m.Entrances.Values,
            places = ps.Select(p => ToView(p, m)),
        });

        app.MapPost("/api/search", async (SearchRequest request, CampusMap m, PlaceSearchService search, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Query))
                return Results.BadRequest(new { error = "Opisz, czego szukasz." });

            string query = request.Query.Trim();
            try
            {
                var result = await search.SearchAsync(query, ct);
                var requirements = result.Filter.Describe();

                if (result.NoCandidates)
                    return Results.Ok(new SearchResponse(query, requirements, true,
                        "Brak miejsc spełniających wymagania. Spróbuj złagodzić wymaganie albo dodaj dane o miejscach.",
                        []));

                var results = result.Matches
                    .Select((match, i) => new ResultView(i + 1, Math.Round(match.Similarity, 3), ToView(match.Place, m)))
                    .ToList();

                return Results.Ok(new SearchResponse(query, requirements, false, null, results));
            }
            catch (OllamaUnavailableException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });

        app.Lifetime.ApplicationStarted.Register(() =>
            Console.WriteLine($"Tup Żak — wyszukiwanie miejsc: {app.Urls.FirstOrDefault()}  (Ctrl+C kończy)"));

        await app.RunAsync();
    }

    private static PlaceView ToView(Place p, CampusMap m)
    {
        m.Buildings.TryGetValue(p.BuildingId, out var building);
        m.Entrances.TryGetValue(p.EntranceId, out var entrance);
        return new PlaceView(
            p.Id, p.Name, p.Description, p.Tags, p.Amenities,
            p.BuildingId, building?.Name ?? p.BuildingId,
            p.EntranceId, entrance?.Name ?? p.EntranceId,
            entrance?.X ?? 0, entrance?.Y ?? 0,
            p.Quiet, p.Food, p.StepFreeEntrance);
    }
}
