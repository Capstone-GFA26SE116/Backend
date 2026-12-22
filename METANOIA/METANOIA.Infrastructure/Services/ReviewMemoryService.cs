using System.Text.Json;
using METANOIA.Application.Dto;
using METANOIA.Application.Exceptions;
using METANOIA.Application.Interfaces.Services;
using METANOIA.Domain.Entities;
using METANOIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace METANOIA.Infrastructure.Services;

public sealed class ReviewMemoryService(AppDbContext db) : IReviewMemoryService
{
    private const int Limit = 20;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static ReviewMemoryDto Snapshot(Guid userId, ScheduleReviewMemory? row) =>
        new(userId, row?.Version, row?.Enabled == true,
            row?.Enabled == true ? JsonSerializer.Deserialize<ReviewVoteDto[]>(row.Votes, Json)! : []);

    public async Task<ReviewMemoryDto> ReadAsync(Guid userId, CancellationToken ct) =>
        Snapshot(userId, await db.Set<ScheduleReviewMemory>().AsNoTracking()
            .SingleOrDefaultAsync(m => m.UserId == userId, ct));

    public async Task<ReviewMemoryDto?> ChangeAsync(Guid userId, ReviewMemoryChange request, CancellationToken ct)
    {
        var votes = request.Votes;
        if (votes is null || votes.Length > Limit ||
            votes.Any(v => v is null || v.Period is not ("morning" or "afternoon" or "night")))
            throw new UserFriendlyException("Phản hồi không hợp lệ.");

        var records = db.Set<ScheduleReviewMemory>();
        var row = await records.SingleOrDefaultAsync(m => m.UserId == userId, ct);
        if (row?.Version != request.Version) return null;

        var current = Snapshot(userId, row);
        ReviewVoteDto[] next = request.Action switch
        {
            // Import existing browser votes only on first opt-in. After a reset,
            // old devices cannot re-import their stale local history.
            "enable" when !current.Enabled && (row is null || votes.Length == 0) => votes,
            "append" when current.Enabled && votes.Length is >= 1 and <= 3 &&
                votes.DistinctBy(v => v.Period).Count() == votes.Length
                    => current.Votes.Concat(votes).TakeLast(Limit).ToArray(),
            "disable" when votes.Length == 0 => [],
            _ => throw new UserFriendlyException("Thao tác ghi nhớ không hợp lệ.")
        };

        if (row is null)
        {
            row = new ScheduleReviewMemory { UserId = userId };
            records.Add(row);
        }
        row.Version = Guid.NewGuid();
        row.Enabled = request.Action != "disable";
        row.Votes = JsonSerializer.Serialize(next, Json);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException) { return null; }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another device made the first choice while this request was in flight.
            return null;
        }
        return Snapshot(userId, row);
    }
}
