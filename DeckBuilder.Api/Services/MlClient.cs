namespace DeckBuilder.Api.Services;

public record DeckRequest(List<string> SeedCardIds, string Format = "standard");
public record DeckCard(string CardId, int Count);
public record DeckResponse(List<DeckCard> Cards, string ModelVersion);

public class MlClient(HttpClient http)
{
    public async Task<DeckResponse?> CompleteDeckAsync(DeckRequest request, CancellationToken ct = default)
    {
        var response = await http.PostAsJsonAsync("/complete-deck", request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DeckResponse>(cancellationToken: ct);
    }
}