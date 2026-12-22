using METANOIA.Application.Dto;

namespace METANOIA.Application.Interfaces.Services;

public interface IReviewMemoryService
{
    Task<ReviewMemoryDto> ReadAsync(Guid userId, CancellationToken ct);
    // Null means the client must reload before issuing another change.
    Task<ReviewMemoryDto?> ChangeAsync(Guid userId, ReviewMemoryChange request, CancellationToken ct);
}
