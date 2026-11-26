namespace TupZak.Embedding.Models;

/// <summary>
/// Miejsce na kampusie zapisane w data/campus-places.json.
/// Opis (Description, Tags, Amenities) jest tekstem, z którego liczony jest embedding.
/// Flagi (Quiet, Food, StepFreeEntrance) są danymi, po których filtrujemy — nie są częścią embeddingu.
/// </summary>
public sealed record Place(
    string Id,
    string Name,
    string BuildingId,
    string EntranceId,
    string Description,
    string[] Tags,
    string[] Amenities,
    bool Quiet,
    bool Food,
    bool StepFreeEntrance);
