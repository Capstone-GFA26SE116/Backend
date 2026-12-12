using METANOIA.Application.Dto;
using METANOIA.Application.Exceptions;
using METANOIA.Application.Interfaces.Repositories;
using METANOIA.Application.Interfaces.Services;

namespace METANOIA.Infrastructure.Services
{
    public class PlanLimitService : IPlanLimitService
    {
        private const long BytesPerMb = 1024L * 1024;

        private readonly IUserSubscriptionRepository _subscriptions;
        private readonly IProjectRepository _projects;
        private readonly IGroupRepository _groups;
        private readonly IProjectDocumentRepository _documents;

        public PlanLimitService(
            IUserSubscriptionRepository subscriptions,
            IProjectRepository projects,
            IGroupRepository groups,
            IProjectDocumentRepository documents)
        {
            _subscriptions = subscriptions;
            _projects = projects;
            _groups = groups;
            _documents = documents;
        }

        public Task EnsureCanCreateProjectAsync(Guid userId, CancellationToken cancellationToken = default) =>
            EnsureCanCreateProjectOrGroupAsync(userId, cancellationToken);

        public async Task EnsureCanCreateProjectOrGroupAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            await _subscriptions.LockUserForProjectLimitAsync(userId, cancellationToken);
            var limits = await _subscriptions.GetActivePlanLimitsAsync(userId, cancellationToken);
            if (limits?.ProjectLimit is not { } max)
            {
                return;
            }

            var used = await GetTotalProjectsUsedAsync(userId, cancellationToken);
            if (used >= max)
            {
                throw new UserFriendlyException("You have reached your project and group limit. Archive an existing project or group, or upgrade your subscription.");
            }
        }

        public async Task EnsureCanAddFileAsync(Guid userId, long newBytes, CancellationToken cancellationToken = default)
        {
            var limits = await _subscriptions.GetActivePlanLimitsAsync(userId, cancellationToken);
            if (limits is null)
            {
                return;
            }

            var used = await _documents.SumFileBytesByUserAsync(userId, cancellationToken);
            var maxBytes = limits.StorageLimitMb * BytesPerMb;
            if (used + newBytes > maxBytes)
            {
                throw new UserFriendlyException(
                    $"Gói {limits.PlanName} cho tối đa {limits.StorageLimitMb} MB dung lượng file. " +
                    $"Bạn đã dùng {ToMb(used)} MB, tải thêm {ToMb(newBytes)} MB sẽ vượt hạn mức. " +
                    "Hãy xóa bớt file hoặc nâng cấp gói.");
            }
        }

        public async Task<PlanUsageDto> GetUsageAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var limits = await _subscriptions.GetActivePlanLimitsAsync(userId, cancellationToken);
            var personalProjectsUsed = await _projects.CountCountableAsync(userId, cancellationToken);
            var ownedGroupsUsed = await _groups.CountOwnedActiveGroupsAsync(userId, cancellationToken);
            var totalProjectsUsed = personalProjectsUsed + ownedGroupsUsed;

            return new PlanUsageDto
            {
                PlanName = limits?.PlanName,
                ProjectLimit = limits?.ProjectLimit,
                ProjectsUsed = personalProjectsUsed,
                PersonalProjectsUsed = personalProjectsUsed,
                OwnedGroupsUsed = ownedGroupsUsed,
                TotalProjectsUsed = totalProjectsUsed,
                RemainingProjects = limits?.ProjectLimit is { } projectLimit
                    ? Math.Max(0, projectLimit - totalProjectsUsed)
                    : null,
                StorageLimitMb = limits?.StorageLimitMb,
                SubscriptionStartAt = limits is null ? null : UtcTime.ToApi(limits.StartAt),
                SubscriptionEndAt = UtcTime.ToApi(limits?.EndAt),
                RemainingDays = UtcTime.RemainingDays(limits?.EndAt, DateTime.UtcNow),
                StorageUsedBytes = await _documents.SumFileBytesByUserAsync(userId, cancellationToken)
            };
        }

        private async Task<int> GetTotalProjectsUsedAsync(Guid userId, CancellationToken cancellationToken) =>
            await _projects.CountCountableAsync(userId, cancellationToken)
            + await _groups.CountOwnedActiveGroupsAsync(userId, cancellationToken);

        private static string ToMb(long bytes) => (bytes / (double)BytesPerMb).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }
}
