using METANOIA.Application.Interfaces.Repositories;
using METANOIA.Application.Interfaces.Services;
using METANOIA.Domain.Entities;
using METANOIA.Domain.Enums;
using Task = System.Threading.Tasks.Task;

namespace METANOIA.Infrastructure.Services
{
    public sealed class GroupArchiveWorkflow
    {
        private readonly IGroupRepository _groups;
        private readonly IGroupWorkRepository _work;
        private readonly GroupSlotCleanup _slotCleanup;
        private readonly IGroupNotifier _notifier;
        private readonly IUnitOfWork _unitOfWork;
        private readonly TimeProvider _timeProvider;

        public GroupArchiveWorkflow(
            IGroupRepository groups,
            IGroupWorkRepository work,
            GroupSlotCleanup slotCleanup,
            IGroupNotifier notifier,
            IUnitOfWork unitOfWork,
            TimeProvider timeProvider)
        {
            _groups = groups;
            _work = work;
            _slotCleanup = slotCleanup;
            _notifier = notifier;
            _unitOfWork = unitOfWork;
            _timeProvider = timeProvider;
        }

        public async Task ArchiveAsync(
            WorkGroup group,
            Guid actorId,
            string activityAction,
            string activityValue,
            CancellationToken cancellationToken = default)
        {
            var members = await _groups.GetMembersAsync(group.Id, cancellationToken);
            var invitations = await _groups.GetInvitationsOfGroupAsync(group.Id, cancellationToken);
            var pendingRequests = await _work.GetChangeRequestsOfGroupForUpdateAsync(group.Id, cancellationToken);
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var cleanup = new GroupSlotCleanup.Result();

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                foreach (var member in members)
                {
                    var staged = await _slotCleanup.StageAllOfUserInGroupAsync(
                        group.Id, member.UserId, cancellationToken, "Tự dừng vì nhóm đã được lưu trữ.");
                    cleanup.Cancelled.AddRange(staged.Cancelled);
                    cleanup.StoppedSessions += staged.StoppedSessions;
                }

                foreach (var invitation in invitations.Where(i => i.Status == GroupInvitationStatuses.Pending))
                {
                    invitation.Status = GroupInvitationStatuses.Revoked;
                    invitation.RespondedAt = now;
                }

                foreach (var request in pendingRequests)
                {
                    request.Status = GroupChangeRequestStatuses.Cancelled;
                    request.DecidedAt = now;
                    request.DecisionNote = "Tự hủy vì nhóm đã được lưu trữ.";
                }

                var oldStatus = group.Status;
                group.Status = GroupStatuses.Archived;
                await _work.AddActivityAsync(GroupRules.Log(group.Id, actorId, GroupEntityTypes.Group, group.Id,
                    activityAction, oldStatus, activityValue), cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            await _slotCleanup.FinishAsync(cleanup, "Nhóm đã được lưu trữ; lịch chưa hoàn thành của bạn đã bị hủy.", cancellationToken);
            foreach (var member in members)
            {
                await _notifier.NotifyAsync(member.UserId, GroupNotificationTypes.StatusChanged, "Nhóm đã được lưu trữ",
                    $"Nhóm \"{group.Name}\" đã được lưu trữ và chuyển sang chế độ chỉ đọc.", group.Id);
            }
        }
    }
}
