using System.Security.Claims;
using METANOIA.Application.Dto;
using METANOIA.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace METANOIA.Controllers;

[Authorize]
[ApiController]
[Route("api/me/review-memory")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReviewMemoryController(IReviewMemoryService service) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public Task<ReviewMemoryDto> Get(CancellationToken ct) => service.ReadAsync(UserId, ct);

    [HttpPost]
    public async Task<ActionResult<ReviewMemoryDto>> Change(ReviewMemoryChange request, CancellationToken ct)
    {
        if (request.ExpectedUserId != UserId) return Forbid();
        var result = await service.ChangeAsync(UserId, request, ct);
        if (result is null)
            return Conflict(new { code = "REVIEW_MEMORY_CHANGED", message = "Phản hồi đã thay đổi. Hãy tải lại." });
        return Ok(result);
    }
}
