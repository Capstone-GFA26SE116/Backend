using METANOIA.Domain.Entities;
using Task = System.Threading.Tasks.Task;

namespace METANOIA.Application.Interfaces.Repositories
{
    public interface IProjectRepository
    {
        Task<IReadOnlyList<Project>> GetByUserIdAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<Project>> GetProjectByUserIdAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken = default);

        // Lọc dự án của user theo name (chứa chuỗi, không phân biệt hoa thường), status (đúng giá trị) và clientId. Tham số trống = không lọc
        Task<IReadOnlyList<Project>> SearchByUserAsync(
            Guid userId, string? name, string? status, Guid? clientId, CancellationToken cancellationToken = default);

        Task<Project?> GetByIdForUserAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default);
        Task<Project?> GetWithArchiveDataAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default);
        Task<bool> IsActiveForUserAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default);
        Task<bool> TaskBelongsToActiveProjectAsync(Guid taskId, Guid userId, CancellationToken cancellationToken = default);
        Task<bool> SubTaskBelongsToActiveProjectAsync(Guid subTaskId, Guid userId, CancellationToken cancellationToken = default);
        Task<bool> MilestoneBelongsToActiveProjectAsync(Guid milestoneId, Guid userId, CancellationToken cancellationToken = default);

        Task<Project?> GetWithProgressDataAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default);

        Task<bool> ClientBelongsToUserAsync(Guid clientId, Guid userId, CancellationToken cancellationToken = default);

        // Số dự án tính vào hạn mức của gói: chưa lưu trữ và không phải dự án "Cá nhân" mặc định
        Task<int> CountCountableAsync(Guid userId, CancellationToken cancellationToken = default);

        Task AddAsync(Project project, CancellationToken cancellationToken = default);
    }
}
