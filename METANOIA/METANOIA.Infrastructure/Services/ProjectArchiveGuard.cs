using METANOIA.Application.Exceptions;
using METANOIA.Application.Interfaces.Repositories;
using METANOIA.Application.Interfaces.Services;

namespace METANOIA.Infrastructure.Services
{
    public sealed class ProjectArchiveGuard : IProjectArchiveGuard
    {
        private readonly IProjectRepository _projects;

        public ProjectArchiveGuard(IProjectRepository projects) => _projects = projects;

        public Task EnsureProjectActiveAsync(Guid userId, Guid projectId, CancellationToken cancellationToken = default) =>
            EnsureAsync(_projects.IsActiveForUserAsync(projectId, userId, cancellationToken));

        public Task EnsureTaskProjectActiveAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default) =>
            EnsureAsync(_projects.TaskBelongsToActiveProjectAsync(taskId, userId, cancellationToken));

        public Task EnsureSubTaskProjectActiveAsync(Guid userId, Guid subTaskId, CancellationToken cancellationToken = default) =>
            EnsureAsync(_projects.SubTaskBelongsToActiveProjectAsync(subTaskId, userId, cancellationToken));

        public Task EnsureMilestoneProjectActiveAsync(Guid userId, Guid milestoneId, CancellationToken cancellationToken = default) =>
            EnsureAsync(_projects.MilestoneBelongsToActiveProjectAsync(milestoneId, userId, cancellationToken));

        private static async Task EnsureAsync(Task<bool> check)
        {
            if (!await check)
            {
                throw new UserFriendlyException("Archived projects are read-only. Restore the project before making changes.");
            }
        }
    }
}
