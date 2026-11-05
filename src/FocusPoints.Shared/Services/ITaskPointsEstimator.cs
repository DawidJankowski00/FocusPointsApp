using FocusPoints.Shared.Contracts;

namespace FocusPoints.Shared.Services;

public interface ITaskPointsEstimator
{
    Task<TaskEstimationResult> EstimateAsync(string userId, TaskEstimationRequest request, CancellationToken ct);
}
