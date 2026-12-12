using METANOIA.Application.Dto;

namespace METANOIA.Application.Interfaces.Services
{
    // Hạn mức theo gói đang Active: project cá nhân + group sở hữu và dung lượng file. Không có gói Active thì không chặn.
    // Vượt hạn mức chỉ chặn TẠO MỚI (không xóa gì của người dùng), ví dụ hết kỳ về gói Free khi đang có nhiều dự án.
    public interface IPlanLimitService
    {
        // Kiểm tra hạn mức dùng chung trước khi tạo hoặc khôi phục Project/Group.
        Task EnsureCanCreateProjectOrGroupAsync(Guid userId, CancellationToken cancellationToken = default);

        // Alias giữ tương thích với các caller cũ.
        Task EnsureCanCreateProjectAsync(Guid userId, CancellationToken cancellationToken = default);

        // Tải thêm một file dung lượng newBytes
        Task EnsureCanAddFileAsync(Guid userId, long newBytes, CancellationToken cancellationToken = default);

        Task<PlanUsageDto> GetUsageAsync(Guid userId, CancellationToken cancellationToken = default);
    }
}
