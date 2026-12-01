namespace DeckBuilder.Api.Services;

public record DeckRequest(List<string> SeedCardIds, string Format = "standard", List<string>? SeedNames = null);
public record DeckCard(string CardId, int Count, string? Name = null, string? ImageUrl = null);
public record DeckResponse(List<DeckCard> Cards, string ModelVersion);

/// <summary>Thrown when the ML service rejects the seeds (e.g. none are Standard-legal).</summary>
public class DeckRejectedException(string message) : Exception(message);

public class MlClient(HttpClient http)
{
    public async Task<DeckResponse?> CompleteDeckAsync(DeckRequest request, CancellationToken ct = default)
    {
        var response = await http.PostAsJsonAsync("/complete-deck", request, ct);
        if ((int)response.StatusCode == 422)
        {
            var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(cancellationToken: ct);
            var detail = body.TryGetProperty("detail", out var d) && d.ValueKind == System.Text.Json.JsonValueKind.String
                ? d.GetString()! : "Those cards couldn't be used to build a deck.";
            throw new DeckRejectedException(detail);
        }
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DeckResponse>(cancellationToken: ct);
    }
}