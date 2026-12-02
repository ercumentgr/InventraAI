namespace InventraAI.Application;

public interface IInventoryAssistant
{
    string Provider { get; }
    string Model { get; }
    Task<string?> AnswerAsync(string instructions, string input, CancellationToken ct);
}
