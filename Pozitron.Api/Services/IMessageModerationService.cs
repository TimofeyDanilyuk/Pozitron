namespace Pozitron.Api.Services;

public record ModerationResult(
    bool IsUnwanted,
    double Score,
    string Category,
    string Reason);

public interface IMessageModerationService
{
    Task<ModerationResult> EvaluateAsync(string content, CancellationToken cancellationToken = default);
}
