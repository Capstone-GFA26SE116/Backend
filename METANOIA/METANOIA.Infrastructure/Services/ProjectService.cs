using METANOIA.Application.Dto;
using METANOIA.Application.Exceptions;
using METANOIA.Application.Interfaces.Repositories;
using METANOIA.Application.Interfaces.Services;
using METANOIA.Domain.Entities;
using Task = System.Threading.Tasks.Task;

namespace METANOIA.Infrastructure.Services
{
    public class ProjectService : IProjectService
    {
        private const string ActiveStatus = "Active";
        private const string ArchivedStatus = "Archived";
        private const string DoneStatus = "Done";
        private const int MaxNameLength = 150;

        private readonly IProjectRepository _projectRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPlanLimitService _planLimits;
        private readonly IScheduleChangeLogRepository _changeLogs;
        private readonly IScheduleJobService _scheduleJobs;
        private readonly TimeProvider _timeProvider;

        public ProjectService(
            IProjectRepository projectRepository,
            IUnitOfWork unitOfWork,
            IPlanLimitService planLimits,
            IScheduleChangeLogRepository changeLogs,
            IScheduleJobService scheduleJobs,
            TimeProvider timeProvider)
        {
            _projectRepository = projectRepository;
            _unitOfWork = unitOfWork;
            _planLimits = planLimits;
            _changeLogs = changeLogs;
            _scheduleJobs = scheduleJobs;
            _timeProvider = timeProvider;
        }

        public async Task<IReadOnlyList<ProjectWithClientDto>> GetProjectsAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken = default)
        {
            var projects = await _projectRepository.GetByUserIdAsync(userId, includeArchived, cancellationToken);
            return projects.Select(ToProjectWithClient).ToList();
        }

        public async Task<IReadOnlyList<ProjectWithClientDto>> GetProjectsByUserIdAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken = default)
        {
            var projects = await _projectRepository.GetProjectByUserIdAsync(userId, includeArchived, cancellationToken);
            return projects.Select(ToProjectWithClient).ToList();
        }

        public async Task<IReadOnlyList<ProjectWithClientDto>> FilterProjectsAsync(
            Guid userId, string? name, string? status, Guid? clientId, CancellationToken cancellationToken = default)
        {
            var projects = await _projectRepository.SearchByUserAsync(userId, name, status, clientId, cancellationToken);
            return projects.Select(ToProjectWithClient).ToList();
        }

        public async Task<ProjectDto> GetProjectAsync(Guid userId, Guid projectId, CancellationToken cancellationToken = default)
        {
            var project = await GetOwnedProjectAsync(userId, projectId, cancellationToken);
            return ToDto(project);
        }

        public async Task<ProjectDto> CreateProjectAsync(Guid userId, ProjectRequestDto request, CancellationToken cancellationToken = default)
        {
            await ValidateRequestAsync(userId, request, cancellationToken);

            var project = new Project
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Status = ActiveStatus,
                IsDefault = false
            };
            ApplyRequest(project, request);

            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                await _planLimits.EnsureCanCreateProjectOrGroupAsync(userId, cancellationToken);
                await _projectRepository.AddAsync(project, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            return ToDto(project);
        }

        public async Task<ProjectDto> UpdateProjectAsync(Guid userId, Guid projectId, ProjectRequestDto request, CancellationToken cancellationToken = default)
        {
            var project = await GetOwnedProjectAsync(userId, projectId, cancellationToken);
            EnsureActive(project);
            await ValidateRequestAsync(userId, request, cancellationToken);
            ApplyRequest(project, request);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return ToDto(project);
        }

        public async Task<ProjectDto> ArchiveProjectAsync(Guid userId, Guid projectId, CancellationToken cancellationToken = default)
        {
            var project = await _projectRepository.GetWithArchiveDataAsync(projectId, userId, cancellationToken)
                ?? throw new NotFoundException("Không tìm thấy dự án.");
            if (project.Status == ArchivedStatus)
            {
                return ToDto(project);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var cancelledSlots = new List<Guid>();
            await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                foreach (var task in project.Tasks)
                {
                    foreach (var session in task.FocusSessions.Where(s => s.EndedAt is null))
                    {
                        session.EndedAt = now;
                        session.StopReason = nameof(METANOIA.Domain.Enums.FocusStopReason.Other);
                        session.Note = "Tự dừng vì dự án đã được lưu trữ.";
                    }

                    foreach (var slot in task.ScheduleSlots.Where(s => s.Status is "Proposed" or "Approved" or "Due" or "InProgress" or "Overrun"))
                    {
                        var oldStart = slot.StartTime;
                        var oldEnd = slot.EndTime;
                        if (slot.Status is "InProgress" or "Overrun")
                        {
                            StatusRules.EnsureSlot(slot.Status, "Due");
                            slot.Status = "Due";
                        }
                        StatusRules.EnsureSlot(slot.Status, "Cancelled");
                        slot.Status = "Cancelled";
                        await _changeLogs.AddAsync(new ScheduleChangeLog
                        {
                            Id = Guid.NewGuid(),
                            ScheduleSlotId = slot.Id,
                            ChangeType = "Deleted",
                            Source = "Manual",
                            OldStart = oldStart,
                            OldEnd = oldEnd,
                            ChangedAt = now
                        }, cancellationToken);
                        cancelledSlots.Add(slot.Id);
                    }
                }

                project.Status = ArchivedStatus;
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            foreach (var slotId in cancelledSlots)
            {
                _scheduleJobs.CancelAllJobs(slotId);
            }

            return ToDto(project);
        }

        public async Task<ProjectDto> RestoreProjectAsync(Guid userId, Guid projectId, CancellationToken cancellationToken = default)
        {
            var project = await GetOwnedProjectAsync(userId, projectId, cancellationToken);

            if (project.Status == ArchivedStatus && !project.IsDefault)
            {
                await _unitOfWork.ExecuteInTransactionAsync(async () =>
                {
                    await _planLimits.EnsureCanCreateProjectOrGroupAsync(userId, cancellationToken);
                    project.Status = ActiveStatus;
                    await _unitOfWork.SaveChangesAsync(cancellationToken);
                }, cancellationToken);
                return ToDto(project);
            }

            project.Status = ActiveStatus;
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return ToDto(project);
        }

        public async Task<ProjectProgressDto> GetProgressAsync(Guid userId, Guid projectId, CancellationToken cancellationToken = default)
        {
            var project = await _projectRepository.GetWithProgressDataAsync(projectId, userId, cancellationToken)
                ?? throw new NotFoundException("Không tìm thấy dự án.");

            var tasks = project.Tasks
                .Select(t => new ProjectTaskProgressDto
                {
                    TaskId = t.Id,
                    Title = t.Title,
                    Status = t.Status,
                    IsCompleted = t.CompletedAt.HasValue || t.Status == DoneStatus,
                    EstimatedMinutes = t.EstimatedMinutes ?? t.SubTasks.Sum(s => s.EstimatedMinutes),
                    ActualMinutes = (int)Math.Round(t.FocusSessions
                        .Where(f => f.EndedAt.HasValue)
                        .Sum(f => (f.EndedAt!.Value - f.StartedAt).TotalMinutes))
                })
                .OrderBy(t => t.Title)
                .ToList();

            var totalTasks = tasks.Count;
            var completedTasks = tasks.Count(t => t.IsCompleted);
            var estimatedMinutes = tasks.Sum(t => t.EstimatedMinutes);
            var actualMinutes = tasks.Sum(t => t.ActualMinutes);

            return new ProjectProgressDto
            {
                ProjectId = project.Id,
                Name = project.Name,
                Status = project.Status,
                Deadline = project.Deadline,
                TotalTasks = totalTasks,
                CompletedTasks = completedTasks,
                ProgressPercent = totalTasks == 0 ? 0 : Math.Round(completedTasks * 100.0 / totalTasks, 1),
                EstimatedMinutes = estimatedMinutes,
                ActualMinutes = actualMinutes,
                VarianceMinutes = actualMinutes - estimatedMinutes,
                Tasks = tasks
            };
        }

        private async Task<Project> GetOwnedProjectAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
        {
            return await _projectRepository.GetByIdForUserAsync(projectId, userId, cancellationToken)
                ?? throw new NotFoundException("Không tìm thấy dự án.");
        }

        private async Task ValidateRequestAsync(Guid userId, ProjectRequestDto request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > MaxNameLength)
            {
                throw new UserFriendlyException($"Tên dự án không được để trống và tối đa {MaxNameLength} ký tự.");
            }

            if (request.StartDate is { } start && request.Deadline is { } deadline && deadline < start)
            {
                throw new UserFriendlyException("Deadline không được trước ngày bắt đầu.");
            }

            if (request.ClientId is { } clientId
                && !await _projectRepository.ClientBelongsToUserAsync(clientId, userId, cancellationToken))
            {
                throw new UserFriendlyException("Khách hàng không tồn tại.");
            }
        }

        private static void EnsureActive(Project project)
        {
            if (project.Status == ArchivedStatus)
            {
                throw new UserFriendlyException("Archived projects are read-only. Restore the project before making changes.");
            }
        }

        private static void ApplyRequest(Project project, ProjectRequestDto request)
        {
            project.Name = request.Name.Trim();
            project.Description = request.Description;
            project.StartDate = request.StartDate;
            project.Deadline = request.Deadline;
            project.ClientId = request.ClientId;
        }

        // Kết quả của API danh sách và API lọc: thêm userId và object client (null nếu dự án không có khách hàng)
        private static ProjectWithClientDto ToProjectWithClient(Project project)
        {
            return new ProjectWithClientDto
            {
                Id = project.Id,
                UserId = project.UserId,
                Name = project.Name,
                Description = project.Description,
                StartDate = project.StartDate,
                Deadline = project.Deadline,
                Status = project.Status,
                ClientId = project.ClientId,
                Client = project.Client is null
                    ? null
                    : new ProjectClientDto
                    {
                        Id = project.Client.Id,
                        Name = project.Client.Name,
                        ContactEmail = project.Client.ContactEmail,
                        Phone = project.Client.Phone
                    },
                CreatedAt = project.CreatedAt
            };
        }

        private static ProjectDto ToDto(Project project)
        {
            return new ProjectDto
            {
                Id = project.Id,
                Name = project.Name,
                Description = project.Description,
                StartDate = project.StartDate,
                Deadline = project.Deadline,
                Status = project.Status,
                ClientId = project.ClientId,
                CreatedAt = project.CreatedAt
            };
        }

        
    }
}
