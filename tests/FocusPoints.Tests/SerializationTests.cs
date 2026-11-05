using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Serialization;

namespace FocusPoints.Tests;

public partial class SerializationTests
{
    private static readonly DateTime Now = new(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);

    public static TheoryData<object> Samples() =>
    [
        new UserProfile { Id = "profile_u", UserId = "u", RolloverMode = RolloverMode.WeekendHalfBank, CurrentPoints = -5, WeekendBankPoints = 2, LastDailyResetDate = new DateOnly(2026, 11, 4), CreatedAtUtc = Now, ETag = "e" },
        new TaskItem { Id = "task_1", UserId = "u", Title = "T", AllocationMode = PointsAllocationMode.AiEstimated, DifficultyLevel = TaskDifficulty.Epic, DueDateLocal = new DateOnly(2026, 11, 5), CreatedAtUtc = Now, Subtasks = [new SubTaskItem { Id = "sub_1", Title = "S", PointsReward = 2, CompletedAtUtc = Now, IsCompleted = true }] },
        new BlockedTarget { Id = "target_1", UserId = "u", Name = "YouTube", AndroidPackageName = "com.google.android.youtube", Domains = ["youtube.com"], CreatedAtUtc = Now },
        new UnlockSession { Id = "unlock_1", UserId = "u", TargetId = "global", MinutesPurchased = 5, PointsSpent = 10, StartedAtUtc = Now, ExpiresAtUtc = Now.AddMinutes(5), Ttl = 605100 },
        new LedgerEntry { Id = "ledger_1", UserId = "u", Type = LedgerEntryType.Penalty, PointsDelta = -5, BalanceAfter = -5, Description = "Kara", CreatedAtUtc = Now, LocalDate = new DateOnly(2026, 11, 4) },
    ];

    [Theory]
    [MemberData(nameof(Samples))]
    public void RoundTrip_PreservesAllFields(object sample)
    {
        var type = sample.GetType();
        var json = JsonSerializer.Serialize(sample, type, FocusJson.Options);
        var back = JsonSerializer.Deserialize(json, type, FocusJson.Options);
        Assert.Equal(json, JsonSerializer.Serialize(back, type, FocusJson.Options));
    }

    [Fact]
    public void Formats_EnumAsString_DateOnlyPlain_DateTimeWithZ()
    {
        var json = JsonSerializer.Serialize(
            new UserProfile { RolloverMode = RolloverMode.WeekendHalfBank, LastDailyResetDate = new DateOnly(2026, 11, 4), CreatedAtUtc = Now },
            FocusJson.Options);

        Assert.Contains("\"rolloverMode\":\"WeekendHalfBank\"", json, StringComparison.Ordinal);
        Assert.Contains("\"lastDailyResetDate\":\"2026-11-04\"", json, StringComparison.Ordinal);
        Assert.Contains("\"createdAtUtc\":\"2026-11-04T18:00:00Z\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void NullValues_AreWrittenExplicitly_ExceptEtag()
    {
        var json = JsonSerializer.Serialize(new UserProfile(), FocusJson.Options);
        Assert.Contains("\"email\":null", json, StringComparison.Ordinal);
        Assert.DoesNotContain("_etag", json, StringComparison.Ordinal);
    }

    [Fact]
    public void DateTime_WithOffset_IsConvertedToUtc()
    {
        var unlock = JsonSerializer.Deserialize<UnlockSession>("""{"expiresAtUtc":"2026-11-04T19:00:00+01:00"}""", FocusJson.Options)!;
        Assert.Equal(DateTimeKind.Utc, unlock.ExpiresAtUtc.Kind);
        Assert.Equal(Now, unlock.ExpiresAtUtc);
    }

    [Fact]
    public void GoldenJson_FromArchitectureDoc_LosesNoFields()
    {
        var doc = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "docs", "ARCHITECTURE.md"));
        var blocks = JsonBlock().Matches(doc).Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(5, blocks.Count);

        foreach (var block in blocks)
        {
            var original = JsonNode.Parse(block)!.AsObject();
            var type = original["docType"]!.GetValue<string>() switch
            {
                DocumentTypes.Profile => typeof(UserProfile),
                DocumentTypes.Task => typeof(TaskItem),
                DocumentTypes.BlockedTarget => typeof(BlockedTarget),
                DocumentTypes.UnlockSession => typeof(UnlockSession),
                DocumentTypes.LedgerEntry => typeof(LedgerEntry),
                var other => throw new InvalidOperationException(other),
            };

            var model = JsonSerializer.Deserialize(block, type, FocusJson.Options);
            var written = JsonNode.Parse(JsonSerializer.Serialize(model, type, FocusJson.Options))!.AsObject();

            foreach (var (key, value) in original)
            {
                Assert.True(written.ContainsKey(key), $"Brak pola {key} w {type.Name}");
                if (value is JsonValue)
                {
                    Assert.True(JsonNode.DeepEquals(value, written[key]), $"{type.Name}.{key}: {value} != {written[key]}");
                }
            }
        }
    }

    [GeneratedRegex(@"```json\s*\n(.*?)```", RegexOptions.Singleline)]
    private static partial Regex JsonBlock();
}
