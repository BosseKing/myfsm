using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using FsmHub.Modules.Timetable.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FsmHub.UnitTests.Timetable;

public sealed class EduPageClassSyncServiceTests
{
    private static EduPageClassSyncService CreateService(IEduPageClient client, FakeImporter importer) =>
        new(client,
            importer,
            Options.Create(new EduPageOptions { Sync = new EduPageSyncOptions { RetryDelaySeconds = 0 } }),
            new StaticOptionsMonitor<RoomOccupancyOptions>(new RoomOccupancyOptions()),
            new NoRoomStore(),
            new NoTimetableImporter(),
            TimeProvider.System,
            NullLogger<EduPageClassSyncService>.Instance);

    [Fact]
    public async Task Sends_real_classes_to_the_groups_module_with_year_and_timetable()
    {
        var importer = new FakeImporter();
        await CreateService(new FixtureClient(), importer).SyncAsync(GroupSyncTrigger.Scheduled, 3, CancellationToken.None);

        var command = Assert.Single(importer.Commands);
        Assert.Equal(GroupSyncSource.EduPage, command.Source);
        Assert.Equal(2026, command.EdupageYear);
        Assert.Equal("20", command.TimetableId);
        Assert.Equal(199, command.Items.Count);
        var item = Assert.Single(command.Items, i => i.EdupageId == "-951");
        Assert.Equal("MPISI1-TD1-TP1", item.Name);
        Assert.DoesNotContain("  ", item.DisplayName); // espaces doubles d'EduPage compactés
    }

    [Fact]
    public async Task Retries_three_times_then_records_a_failure_without_importing()
    {
        var client = new FailingClient();
        var importer = new FakeImporter();

        var result = await CreateService(client, importer).SyncAsync(GroupSyncTrigger.Scheduled, 3, CancellationToken.None);

        Assert.Equal(3, client.Calls);
        Assert.Empty(importer.Commands);
        Assert.False(result.Succeeded);
        Assert.Contains("3 essai(s)", Assert.Single(importer.Failures));
    }

    [Fact]
    public async Task Succeeds_on_a_later_attempt()
    {
        var client = new FailingClient(failures: 2);
        var importer = new FakeImporter();

        var result = await CreateService(client, importer).SyncAsync(GroupSyncTrigger.Scheduled, 3, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(3, client.Calls);
        Assert.Single(importer.Commands);
    }

    private sealed class FixtureClient : IEduPageClient
    {
        public Task<IReadOnlyList<EduPageTimetableInfo>> GetTimetablesAsync(int schoolYear, CancellationToken cancellationToken)
        {
            using var json = Fixtures.Load(Fixtures.Viewer);
            return Task.FromResult(EduPageClient.ParseTimetables(json.RootElement));
        }

        public Task<EduPageTimetableData> GetTimetableDataAsync(string timetableNumber, CancellationToken cancellationToken)
        {
            using var json = Fixtures.Load(Fixtures.Timetable20);
            return Task.FromResult(EduPageClient.ParseTimetableData(timetableNumber, json.RootElement));
        }
    }

    private sealed class FailingClient(int failures = int.MaxValue) : IEduPageClient
    {
        private readonly FixtureClient _inner = new();
        public int Calls { get; private set; }

        public Task<IReadOnlyList<EduPageTimetableInfo>> GetTimetablesAsync(int schoolYear, CancellationToken cancellationToken)
        {
            Calls++;
            return Calls <= failures
                ? throw new HttpRequestException("EduPage injoignable")
                : _inner.GetTimetablesAsync(schoolYear, cancellationToken);
        }

        public Task<EduPageTimetableData> GetTimetableDataAsync(string timetableNumber, CancellationToken cancellationToken) =>
            _inner.GetTimetableDataAsync(timetableNumber, cancellationToken);
    }

    private sealed class FakeImporter : IGroupImporter
    {
        public List<GroupImportCommand> Commands { get; } = [];
        public List<string> Failures { get; } = [];

        public Task<GroupImportResult> ImportAsync(GroupImportCommand command, CancellationToken cancellationToken = default)
        {
            Commands.Add(command);
            return Task.FromResult(Result(true, null));
        }

        public Task<GroupImportResult> RecordFailureAsync(
            GroupSyncSource source, GroupSyncTrigger trigger, string error, DateTimeOffset startedAt, CancellationToken cancellationToken = default)
        {
            Failures.Add(error);
            return Task.FromResult(Result(false, error));
        }

        private static GroupImportResult Result(bool ok, string? error) =>
            new(Guid.NewGuid(), ok, false, error, 0, 0, 0, 0, 0, 0, 0, [], DateTimeOffset.UtcNow);
    }
}

internal sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue => value;

    public T Get(string? name) => value;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

internal sealed class NoRoomStore : IRoomOccupancyStore
{
    public List<FsmHub.Modules.Timetable.Domain.RoomOccupancySnapshot> Saved { get; } = [];

    public Task SaveAsync(FsmHub.Modules.Timetable.Domain.RoomOccupancySnapshot snapshot, CancellationToken cancellationToken)
    {
        Saved.Add(snapshot);
        return Task.CompletedTask;
    }

    public Task<FsmHub.Modules.Timetable.Domain.RoomOccupancySnapshot?> GetLatestAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Saved.LastOrDefault());
}

internal sealed class NoTimetableImporter : IClassTimetableImporter
{
    public Task<TimetableImportOutcome> ImportAsync(EduPageTimetableInfo source, EduPageTimetableData data, CancellationToken cancellationToken) =>
        Task.FromResult(new TimetableImportOutcome(true, true, 0, null, null));
}
