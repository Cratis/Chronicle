// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.EventStores;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Kernel;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Statistics;
using Cratis.Chronicle.Storage;

using Client = global::Cratis.Chronicle;
using CustomerNamed = Cratis.Chronicle.Kernel.Integration.EventSequences.for_EventSequence.given.CustomerNamed;
using KernelConfiguration = KernelCore::Cratis.Chronicle.Configuration;
using KernelEventSequenceId = Cratis.Chronicle.Concepts.EventSequences.EventSequenceId;
using KernelObserverKey = Cratis.Chronicle.Concepts.Observation.ObserverKey;
using KernelProjectionDefinition = Cratis.Chronicle.Concepts.Projections.Definitions.ProjectionDefinition;
using KernelProjectionOwner = Cratis.Chronicle.Concepts.Projections.ProjectionOwner;
using KernelPropertyPath = Cratis.Chronicle.Properties.PropertyPath;
using ObserverRunningState = Cratis.Chronicle.Concepts.Observation.ObserverRunningState;

namespace Cratis.Chronicle.Kernel.Integration.Statistics.for_EventTypeStatisticsProjection.given;

/// <summary>
/// Counts events with the definition earlier kernels stored, then registers the current one and appends while the replay is held.
/// </summary>
/// <param name="fixture">The fixture giving the scenario its own silo.</param>
public abstract class a_store_with_statistics_counted_by_an_earlier_kernel(StatisticsUpgradeFixture fixture) : Specification<StatisticsUpgradeFixture>(fixture)
{
    public const int EventsBeforeUpgrade = 3;
    public const int EventsDuringReplay = 2;

    const string Tenant = "tenant-a";
    const string StatisticsObserver = "$system.statistics.event-types";

    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(60);

    /// <summary>Two of the default watchdog intervals, to tell a slow observer from one that never handles the events.</summary>
    static readonly TimeSpan _timeForTheWatchdog = TimeSpan.FromSeconds(120);

    readonly string _storeName = $"statistics-{Guid.NewGuid():N}";
    readonly Lazy<string> _sqliteDirectory = new(fixture.CreateSqliteDirectory);
    readonly TaskCompletionSource _replayReachedEvents = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseReplay = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IEventStore _store;
    IObserver _observer;
    IStatisticsReader _statistics;
    int _holdReplay;

    public int CountBeforeUpgrade { get; private set; }
    public int CountAfterReplay { get; private set; }
    public int CountAfterNextEvent { get; private set; }
    public ObserverRunningState StateWhileAppending { get; private set; }

    public override bool AutoDiscoverArtifacts => false;
    public override IEnumerable<Type> EventTypes => [typeof(CustomerNamed)];

    protected abstract bool UseSqlite { get; }

    KernelLog Log { get; } = new();

    string SqliteConnectionString => $"Data Source={Path.Combine(_sqliteDirectory.Value, "chronicle.db")};Pooling=False";

    protected override Action<KernelConfiguration.IChronicleBuilder>? GetStorageConfigurator(string mongoServer) => builder =>
    {
        if (UseSqlite)
        {
            builder.WithSql(new KernelConfiguration.ChronicleOptions { Storage = new KernelConfiguration.Storage { Type = "Sqlite", ConnectionDetails = SqliteConnectionString } });
        }
        else
        {
            builder.WithMongoDB($"mongodb://localhost:{MongoDBContainer.GetMappedPublicPort(27017)}/?directConnection=true", Constants.EventStore, databaseNamePrefix: DatabaseNamePrefix);
        }

        builder.SiloBuilder.AddOutgoingGrainCallFilter(HoldReplay);
        builder.SiloBuilder.Services.AddSingleton<ILoggerProvider>(Log);

        // The host only logs errors. This rule applies to the capture alone, which picks its own levels.
        builder.SiloBuilder.Services.Configure<LoggerFilterOptions>(options => options.Rules.Add(new LoggerFilterRule(typeof(KernelLog).FullName, null, LogLevel.Debug, null)));
    };

    protected override IReadOnlyDictionary<string, string?>? GetStorageHostConfiguration(string mongoServer) => UseSqlite
        ? new Dictionary<string, string?>
        {
            ["Cratis:Chronicle:Storage:Type"] = "Sqlite",
            ["Cratis:Chronicle:Storage:ConnectionDetails"] = SqliteConnectionString
        }
        : base.GetStorageHostConfiguration(mongoServer);

    protected override Client.Sinks.SinkTypeId? GetDefaultSinkTypeId() => UseSqlite ? Client.Sinks.WellKnownSinkTypes.SQL : null;

    static KernelProjectionDefinition DefinitionStoredByAnEarlierKernel()
    {
        // The same definition was stored for every sink: only the count, under the name of the CLR property.
        var current = KernelProjectionDeclarations.Lower(typeof(EventTypeStatisticsProjection)).Projections.Single();
        var count = new KernelPropertyPath(nameof(EventTypeStatistics.Count));
        return current with
        {
            FromEvery = current.FromEvery with
            {
                Properties = new Dictionary<KernelPropertyPath, string> { [count] = current.FromEvery.Properties[count] }
            }
        };
    }

    async Task Establish()
    {
        _store = await ChronicleClient.GetEventStore(_storeName, Tenant);
        await _store.DiscoverAll();
        await _store.RegisterAll();
        (await _store.WaitForRegistration(_timeout)).IsSuccess.ShouldBeTrue();

        var grains = Services.GetRequiredService<IGrainFactory>();
        var services = (IChronicleServicesAccessor)_store.Connection;
        _statistics = new StatisticsReader(services.Services.ReadModels, grains, Services.GetRequiredService<IEventStoreInitialization>());
        _observer = grains.GetGrain<IObserver>(new KernelObserverKey(StatisticsObserver, _storeName, Tenant, KernelEventSequenceId.Log));

        await grains.GetGrain<IProjectionsManager>(_storeName).Register([DefinitionStoredByAnEarlierKernel()], KernelProjectionOwner.Kernel);
        await Append(EventsBeforeUpgrade);
        CountBeforeUpgrade = await Count();
    }

    async Task Because()
    {
        Interlocked.Exchange(ref _holdReplay, 1);
        try
        {
            // What every silo does for each event store when it starts.
            await Services.GetRequiredService<IKernelProjections>().DiscoverAndRegister(_storeName);
            await _replayReachedEvents.Task.WaitAsync(_timeout);
            StateWhileAppending = (await _observer.GetState()).RunningState;
            await AppendWithoutWaiting(EventsDuringReplay);
        }
        finally
        {
            _releaseReplay.TrySetResult();
        }

        await WaitUntilHandled(EventsBeforeUpgrade + EventsDuringReplay);
        CountAfterReplay = await Count();

        // An event counted twice or still on its way when the totals were read would show up here.
        await Append(1);
        CountAfterNextEvent = await Count();
    }

    async Task HoldReplay(IOutgoingGrainCallContext call)
    {
        var target = call.TargetId.Key.ToString()!;
        if (call.MethodName.StartsWith("OnNext", StringComparison.Ordinal) &&
            target.Contains(StatisticsObserver, StringComparison.Ordinal) &&
            target.Contains(_storeName, StringComparison.Ordinal) &&
            Interlocked.CompareExchange(ref _holdReplay, 0, 1) == 1)
        {
            _replayReachedEvents.TrySetResult();
            await _releaseReplay.Task.WaitAsync(_timeout);
        }

        await call.Invoke();
    }

    async Task Append(int count)
    {
        var last = await AppendWithoutWaiting(count);
        await WaitUntilHandled((int)last + 1);
    }

    async Task<ulong> AppendWithoutWaiting(int count)
    {
        var last = 0UL;
        for (var index = 0; index < count; index++)
        {
            var result = await _store.EventLog.Append($"customer-{Guid.NewGuid():N}", new CustomerNamed("Customer"));
            result.IsSuccess.ShouldBeTrue();
            last = result.SequenceNumber.Value;
        }

        return last;
    }

    async Task WaitUntilHandled(int events)
    {
        if (await AreHandledWithin(events, _timeout))
        {
            return;
        }

        var atTimeout = await Describe();
        var arrivedLate = await AreHandledWithin(events, _timeForTheWatchdog);
        throw new TimeoutException(
            $"The statistics did not handle {events} events within {_timeout}. {atTimeout} " +
            $"{(arrivedLate ? "They were handled" : "They were still not handled")} within another {_timeForTheWatchdog}. {await Describe()}");
    }

    async Task<bool> AreHandledWithin(int events, TimeSpan time)
    {
        using var deadline = new CancellationTokenSource(time, TimeProvider.System);
        using var observations = new PeriodicTimer(TimeSpan.FromMilliseconds(100), TimeProvider.System);
        while (true)
        {
            var state = await _observer.GetState();
            if (state.RunningState == ObserverRunningState.Active &&
                state.LastHandledEventSequenceNumber.IsActualValue &&
                state.LastHandledEventSequenceNumber.Value >= (ulong)(events - 1))
            {
                return true;
            }

            try
            {
                await observations.WaitForNextTickAsync(deadline.Token);
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested)
            {
                return false;
            }
        }
    }

    async Task<string> Describe()
    {
        var state = await _observer.GetState();
        var failed = await Services.GetRequiredService<IStorage>().GetEventStore(_storeName).GetNamespace(Tenant).FailedPartitions.GetFor(StatisticsObserver);
        var failures = failed.Partitions.Select(partition =>
            $"{partition.Partition} at {partition.LastAttempt.SequenceNumber} after {partition.Attempts.Count()} attempts: {string.Join(" | ", partition.LastAttempt.Messages)}");
        var jobs = await Services.GetRequiredService<IGrainFactory>().GetJobsManager(_storeName, Tenant).GetAllJobs();
        var jobDescriptions = jobs.Select(job => $"{job.Type} {job.Id} {job.Status} {job.Progress}");
        return $"State {state.RunningState} (while appending: {StateWhileAppending}), last handled {state.LastHandledEventSequenceNumber}, " +
            $"next {state.NextEventSequenceNumber}, tail {state.TailEventSequenceNumber}, counted {await Count()}, before {CountBeforeUpgrade}. " +
            $"Failed partitions: [{string.Join("; ", failures)}]. Jobs: [{string.Join("; ", jobDescriptions)}]. " +
            $"Kernel log:{Environment.NewLine}{string.Join(Environment.NewLine, Log.Entries)}";
    }

    async Task<int> Count()
    {
        var eventType = _store.EventTypes.GetEventTypeFor(typeof(CustomerNamed)).Id.Value;
        using var deadline = new CancellationTokenSource(_timeout, TimeProvider.System);
        var rows = await _statistics.GetEventTypeStatistics(_storeName, Tenant, deadline.Token);
        return rows.Where(row => row.EventType == eventType).Sum(row => row.Count);
    }
}
