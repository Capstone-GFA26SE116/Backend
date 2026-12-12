namespace METANOIA.Application.Interfaces.Services
{
    public interface IProjectArchiveGuard
    {
        Task EnsureProjectActiveAsync(Guid userId, Guid projectId, CancellationToken cancellationToken = default);
        Task EnsureTaskProjectActiveAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default);
        Task EnsureSubTaskProjectActiveAsync(Guid userId, Guid subTaskId, CancellationToken cancellationToken = default);
        Task EnsureMilestoneProjectActiveAsync(Guid userId, Guid milestoneId, CancellationToken cancellationToken = default);
    }
}
