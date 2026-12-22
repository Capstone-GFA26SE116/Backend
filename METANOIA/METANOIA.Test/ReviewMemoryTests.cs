using System.Net;
using System.Net.Http.Json;
using METANOIA.Application.Dto;
using METANOIA.Test.Infrastructure;
using Xunit;

namespace METANOIA.Test;

public class ReviewMemoryTests
{
    private const string Path = "/api/me/review-memory";
    private static readonly ReviewVoteDto Yes = new() { Period = "morning", Accepted = true };
    private static readonly ReviewVoteDto No = new() { Period = "night", Accepted = false };

    private static async Task<ReviewMemoryDto> Read(HttpClient client)
    {
        var response = await client.GetAsync(Path);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<ReviewMemoryDto>())!;
    }

    private static Task<HttpResponseMessage> Change(HttpClient client, ReviewMemoryDto state, string action, params ReviewVoteDto[] votes) =>
        client.PostAsJsonAsync(Path, new { expectedUserId = state.UserId, state.Version, action, votes });

    [Fact]
    public async Task VotesArePrivateAndAnOldDeviceCannotRestoreDeletedHistory()
    {
        using var factory = new ApiFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Path)).StatusCode);
        var (first, auth) = await TestHelpers.LoginAsync(factory);
        var (second, _) = await TestHelpers.LoginAsync(factory);
        var (other, _) = await TestHelpers.LoginAsync(factory, "other");
        var empty = await Read(first);
        Assert.False(empty.Enabled);
        Assert.Equal(auth.UserId, empty.UserId);
        Assert.Null(empty.Version);
        Assert.Equal(HttpStatusCode.Forbidden, (await Change(other, empty, "enable", Yes)).StatusCode);
        (await Change(first, empty, "enable", Yes, No)).EnsureSuccessStatusCode();
        var synced = await Read(second);
        Assert.True(synced.Enabled);
        Assert.Equal(new[] { Yes, No }, synced.Votes);
        Assert.Empty((await Read(other)).Votes);
        Assert.Equal(HttpStatusCode.Conflict, (await Change(second, empty, "enable", Yes)).StatusCode);
        (await Change(first, synced, "disable")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Change(second, synced, "append", Yes)).StatusCode);
        var erased = await Read(second);
        Assert.False(erased.Enabled);
        Assert.Empty(erased.Votes);
        Assert.Equal(HttpStatusCode.BadRequest, (await Change(second, erased, "enable", Yes)).StatusCode);
        (await Change(second, erased, "enable")).EnsureSuccessStatusCode();
        Assert.Empty((await Read(first)).Votes);
    }

    [Fact]
    public async Task AppendsOnceAndRetainsOnlyTheLastTwentyVotes()
    {
        using var factory = new ApiFactory();
        var (client, _) = await TestHelpers.LoginAsync(factory);
        var state = await Read(client);
        (await Change(client, state, "enable", Enumerable.Repeat(Yes, 20).ToArray())).EnsureSuccessStatusCode();
        var before = await Read(client);
        (await Change(client, before, "append", No)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await Change(client, before, "append", No)).StatusCode);
        var final = await Read(client);
        Assert.Equal(20, final.Votes.Length);
        Assert.Equal(No, final.Votes.Last());
        Assert.Single(final.Votes, v => !v.Accepted);
        Assert.Equal(HttpStatusCode.BadRequest, (await Change(client, final, "append", No, No)).StatusCode);
    }

    [Fact]
    public async Task RejectsMalformedVotesAndExtraCalendarData()
    {
        using var factory = new ApiFactory();
        var (client, _) = await TestHelpers.LoginAsync(factory);
        var state = await Read(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await Change(client, state, "append", No)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Change(client, state, "enable", Enumerable.Repeat(Yes, 21).ToArray())).StatusCode);
        foreach (var vote in new object[] {
            new { period = "morning" }, new { period = "noon", accepted = true },
            new { period = "night", accepted = false, title = "private" }
        })
        {
            var result = await client.PostAsJsonAsync(Path, new { expectedUserId = state.UserId, state.Version, action = "enable", votes = new[] { vote } });
            Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        }
        Assert.Null((await Read(client)).Version);
    }
}
