using System.Text.Json;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Serialization;

namespace FocusPoints.Tests;

public class ContractSerializationTests
{
    [Fact]
    public void CreateTaskRequest_ParsesFromMinimalCamelCaseJson()
    {
        var request = JsonSerializer.Deserialize<CreateTaskRequest>(
            """{"title":"Trening","allocationMode":"TimeBased","estimatedMinutes":30,"subtasks":[{"title":"Rozgrzewka","estimatedMinutes":5}]}""",
            FocusJson.Options)!;

        Assert.Equal("Trening", request.Title);
        Assert.Equal(PointsAllocationMode.TimeBased, request.AllocationMode);
        Assert.Equal(30, request.EstimatedMinutes);
        Assert.Null(request.PointsReward);
        Assert.False(request.IsRecurringDaily);
        Assert.Equal(5, Assert.Single(request.Subtasks!).EstimatedMinutes);
    }

    [Fact]
    public void ApiError_UsesCamelCase()
    {
        var json = JsonSerializer.Serialize(new ApiError("INSUFFICIENT_POINTS", "Brak", "abc"), FocusJson.Options);
        Assert.Equal("""{"errorCode":"INSUFFICIENT_POINTS","message":"Brak","correlationId":"abc"}""", json);
    }

    [Fact]
    public void UserStateResponse_RoundTrips()
    {
        var now = new DateTime(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);
        var state = new UserStateResponse(new UserProfile { Id = "profile_u" }, [new TaskItem { Id = "task_1" }], [], [], now, new DateOnly(2026, 11, 4), false);
        var json = JsonSerializer.Serialize(new ActionResponse(state, 5, "OK"), FocusJson.Options);
        var back = JsonSerializer.Deserialize<ActionResponse>(json, FocusJson.Options)!;

        Assert.Equal(5, back.PointsDelta);
        Assert.Equal("task_1", Assert.Single(back.State.Tasks).Id);
        Assert.Equal(now, back.State.ServerUtcNow);
    }
}
