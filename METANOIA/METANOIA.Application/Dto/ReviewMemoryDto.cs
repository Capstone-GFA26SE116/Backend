using System.Text.Json.Serialization;

namespace METANOIA.Application.Dto;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReviewVoteDto
{
    public required string Period { get; init; }
    public required bool Accepted { get; init; }
}

public sealed record ReviewMemoryDto(Guid UserId, Guid? Version, bool Enabled, ReviewVoteDto[] Votes);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReviewMemoryChange
{
    public required Guid ExpectedUserId { get; init; }
    public required Guid? Version { get; init; }
    public required string Action { get; init; }
    public ReviewVoteDto[] Votes { get; init; } = [];
}
