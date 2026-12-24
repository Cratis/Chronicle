// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage;
using EventSequenceId = Cratis.Chronicle.Concepts.EventSequences.EventSequenceId;
using KernelChronicleBuilder = Cratis.Chronicle.Configuration.IChronicleBuilder;

namespace Cratis.Chronicle.Kernel.Integration.Projections.for_ProjectionPlanSharing.given;

/// <summary>
/// Activates one projection, with a join and children, in several namespaces of one event store, each holding different data
/// under the very same event source ids, and waits until every namespace has projected it.
/// </summary>
/// <param name="fixture">The isolated integration fixture.</param>
public class a_projection_in_many_namespaces(ProjectionPlanSharingFixture fixture) : Specification<ProjectionPlanSharingFixture>(fixture)
{
    public const string OrderId = "order-1";
    public const string CustomerId = "customer-1";

    /// <summary>
    /// The number of failed partitions a failure message describes at most.
    /// </summary>
    public const int MaxFailedPartitionsDescribed = 5;

    const string NoProjectionState = "unavailable before deadline";

    public static readonly string[] Namespaces = ["tenant-a", "tenant-b", "tenant-c"];

    protected IGrainFactory _grains;
    protected string _storeName;
    protected string _projectionId;
    protected Dictionary<string, IEventStore> _stores = [];
    protected ReadModelDefinition _readModelDefinition;

    public override bool AutoDiscoverArtifacts => false;

    public override IEnumerable<Type> Projections => [typeof(SharedOrderProjection)];

    public override IEnumerable<Type> EventTypes => [typeof(SharedCustomerRegistered), typeof(SharedOrderPlaced), typeof(SharedLineAdded)];

    protected override void ConfigureServices(IServiceCollection services) => services.AddSingleton(new SharedOrderProjection());

    protected override Action<KernelChronicleBuilder> GetStorageConfigurator(string mongoServer) => builder =>
        builder.WithMongoDB($"mongodb://localhost:{MongoDBContainer.GetMappedPublicPort(27017)}/?directConnection=true", Constants.EventStore);

    /// <summary>
    /// Gets the number of compiled plans the kernel holds for the projection, however many namespaces run it.
    /// </summary>
    protected int PlansHeld => ((Cratis.Chronicle.Projections.Engine.ProjectionFactory)Services.GetRequiredService<Cratis.Chronicle.Projections.Engine.IProjectionFactory>())
        .CachedPlanCountFor(_storeName, _projectionId);

    /// <summary>
    /// Reads the stored order of a namespace straight from the sink, as text, bypassing the public read policy that
    /// refuses a read of a projection-backed read model nothing produces any more.
    /// </summary>
    /// <param name="namespace">The namespace to read in.</param>
    /// <returns>The stored order serialized, or empty when nothing is stored.</returns>
    protected async Task<string> StoredOrderIn(string @namespace)
    {
        var storage = Services.GetRequiredService<IStorage>().GetEventStore(new Concepts.EventStoreName(_storeName));
        var sink = await storage.GetNamespace(new Concepts.EventStoreNamespaceName(@namespace)).Sinks.GetFor(_readModelDefinition);
        var stored = await sink.FindInPrimaryOrDefault(new Key(OrderId, ArrayIndexers.NoIndexers));
        return stored is null ? string.Empty : System.Text.Json.JsonSerializer.Serialize(stored);
    }

    protected static string CustomerNameIn(string @namespace) => $"customer-in-{@namespace}";

    protected static string LabelIn(string @namespace) => $"label-in-{@namespace}";

    protected static int LinesIn(string @namespace) => Array.IndexOf(Namespaces, @namespace) + 1;

    protected static string SkuIn(string @namespace, int line) => $"{@namespace}-sku-{line}";

    /// <summary>
    /// Polls until the read model of the order in a namespace satisfies the condition.
    /// </summary>
    /// <param name="namespace">The namespace to read in.</param>
    /// <param name="condition">The condition the read model must satisfy.</param>
    /// <param name="orderId">The order to read.</param>
    /// <param name="appendedSequenceNumber">The sequence number of the append the wait follows; leave it out when the wait follows no single append, such as after a replay.</param>
    /// <returns>The read model satisfying the condition.</returns>
    /// <exception cref="ReadModelDidNotSatisfyCondition">The condition did not hold within the deadline.</exception>
    protected async Task<SharedOrder> WaitForOrder(string @namespace, Func<SharedOrder, bool> condition, string orderId = OrderId, Cratis.Chronicle.Events.EventSequenceNumber? appendedSequenceNumber = null)
    {
        var pollInterval = TimeSpan.FromMilliseconds(250);
        var timeout = TimeSpan.FromSeconds(60);
        var elapsed = Stopwatch.StartNew();
        using var deadline = new CancellationTokenSource(timeout);
        SharedOrder? last = null;
        Exception? notProjectedYet = null;
        var projection = NoProjectionState;
        while (WithinDeadline())
        {
            SharedOrder? candidate = null;
            try
            {
                candidate = await WaitForRead(_stores[@namespace].ReadModels.GetInstanceById<SharedOrder>(orderId), deadline.Token);
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                notProjectedYet = exception;
            }

            if (!WithinDeadline()) break;
            if (candidate is not null)
            {
                last = candidate;
                if (condition(candidate) && WithinDeadline()) return candidate;
            }

            if (!WithinDeadline()) break;
            if (timeout - elapsed.Elapsed <= pollInterval)
            {
                // No further poll is due before the deadline. Use only what remains for diagnostics.
                var description = await DescribeProjectionIn(@namespace, deadline.Token);
                if (WithinDeadline()) projection = description;
                break;
            }

            try
            {
                // Task.Delay: poll interval while waiting for the projection to catch up, bounded by the deadline.
                await Task.Delay(pollInterval, deadline.Token);
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested)
            {
                break;
            }
        }

        // Read after the deadline, each part within a bound of its own: it tells a delivery that was lost from a partition that failed.
        if (projection == NoProjectionState)
        {
            using var afterDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            projection = $"(read after the deadline) {await DescribeProjectionIn(@namespace, afterDeadline.Token)}";
        }

        var delivery = await DescribeDeliveryIn(@namespace);
        throw new ReadModelDidNotSatisfyCondition(@namespace, orderId, appendedSequenceNumber, last, $"{projection} {delivery}", notProjectedYet);

        bool WithinDeadline() => elapsed.Elapsed < timeout && !deadline.IsCancellationRequested;
    }

    static async Task<T> WaitForRead<T>(Task<T> read, CancellationToken deadline)
    {
        try
        {
            return await read.WaitAsync(deadline);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            // WaitAsync ends the wait, not the client read. Observe any eventual fault from the abandoned read.
            _ = read.ContinueWith(static task => task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            throw;
        }
    }

    async Task<string> DescribeProjectionIn(string @namespace, CancellationToken deadline)
    {
        try
        {
            var state = await WaitForRead(_stores[@namespace].Projections.GetStateFor<SharedOrderProjection>(), deadline);
            var replaying = state.RunningState == Cratis.Chronicle.Observation.ObserverRunningState.Replaying ? "true" : "false";
            return $"state={state.RunningState} replaying={replaying} next={state.NextEventSequenceNumber.Value} lastHandled={state.LastHandledEventSequenceNumber.Value}";
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            return NoProjectionState;
        }
        catch (Exception exception)
        {
            return $"unavailable ({exception.GetType().Name})";
        }
    }

    /// <summary>
    /// Describes what the kernel holds about delivering events to the projection observer in a namespace.
    /// </summary>
    /// <param name="namespace">The namespace to describe.</param>
    /// <returns>The description, without messages or stack traces from failures, as those can carry event content.</returns>
    async Task<string> DescribeDeliveryIn(string @namespace)
    {
        var key = new ObserverKey(_projectionId, _storeName, @namespace, EventSequenceId.Log);
        var observer = _grains.GetGrain<Cratis.Chronicle.Observation.IObserver>(key);
        var queues = _grains.GetGrain<IAppendedEventsQueues>(new EventSequenceKey(key.EventSequenceId, key.EventStore, key.Namespace));
        var subscribed = await Describe(async () => (await queues.IsSubscribed(key)).ToString());
        var preparingCatchup = await Describe(async () => (await observer.IsPreparingCatchup()).ToString());
        var failed = await Describe(() => DescribeFailedPartitions(key, observer));
        return $"queueSubscribed={subscribed} preparingCatchup={preparingCatchup} failedPartitions={failed}";
    }

    async Task<string> DescribeFailedPartitions(ObserverKey key, Cratis.Chronicle.Observation.IObserver observer)
    {
        var storage = Services.GetRequiredService<IStorage>().GetEventStore(key.EventStore).GetNamespace(key.Namespace);
        var failures = (await storage.FailedPartitions.GetFor(key.ObserverId)).Partitions.ToArray();
        if (failures.Length == 0) return "none";

        var reminders = (await Services.GetRequiredService<IReminderTable>().ReadRows(observer.GetGrainId())).Reminders;
        var described = failures.Take(MaxFailedPartitionsDescribed).Select(failure =>
        {
            var retry = reminders.FirstOrDefault(reminder => reminder.ReminderName == Cratis.Chronicle.Observation.Observer.PartitionReminderName(failure.Id));
            return $"(partition={failure.Partition} sequence={failure.LastAttempt.SequenceNumber.Value} kind={failure.LastAttempt.Kind} attempts={failure.Attempts.Count()} " +
                $"lastAttempt={failure.LastAttempt.Occurred:O} nextRetry={(retry is null ? "not scheduled" : retry.StartAt.ToString("O"))} quarantined={failure.IsQuarantined})";
        });
        return $"{failures.Length} at {DateTimeOffset.UtcNow:O} [{string.Join(", ", described)}]";
    }

    static async Task<string> Describe(Func<Task<string>> read)
    {
        try
        {
            return await read().WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (Exception exception)
        {
            return $"unavailable ({exception.GetType().Name})";
        }
    }

    protected static bool IsComplete(SharedOrder order, string @namespace) =>
        order.Label == LabelIn(@namespace) &&
        order.CustomerName == CustomerNameIn(@namespace) &&
        order.Lines?.Count() == LinesIn(@namespace);

    /// <summary>
    /// Registers the definition of the projection again with one more mapping, so that the summary is filled from the label.
    /// </summary>
    /// <returns>An awaitable task.</returns>
    protected async Task ChangeDefinition()
    {
        var manager = _grains.GetGrain<IProjectionsManager>(_storeName);
        var current = (await manager.GetProjectionDefinitions()).Single(definition => definition.Identifier.Value == _projectionId);
        var from = current.From.ToDictionary(
            pair => pair.Key,
            pair =>
            {
                var label = pair.Value.Properties.Where(property => property.Key.Path.Equals("Label", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (label.Length == 0) return pair.Value;
                var summary = new PropertyPath(char.IsUpper(label[0].Key.Path[0]) ? "Summary" : "summary");
                return pair.Value with { Properties = new Dictionary<PropertyPath, string>(pair.Value.Properties) { [summary] = label[0].Value } };
            });
        await manager.Register([current with { From = from }]);
    }

    /// <summary>
    /// Replays the observer of the projection in every namespace, as an operator does after a definition change.
    /// </summary>
    /// <returns>An awaitable task.</returns>
    protected async Task ReplayEveryNamespace()
    {
        foreach (var @namespace in Namespaces)
        {
            await _grains.GetGrain<Cratis.Chronicle.Observation.IObserver>(new ObserverKey(_projectionId, _storeName, @namespace, EventSequenceId.Log)).Replay();
        }
    }

    protected async Task AppendOrderIn(string @namespace)
    {
        var log = _stores[@namespace].EventLog;
        (await log.Append(OrderId, new SharedOrderPlaced(CustomerId, LabelIn(@namespace)))).IsSuccess.ShouldBeTrue();
        for (var line = 1; line <= LinesIn(@namespace); line++)
        {
            (await log.Append(OrderId, new SharedLineAdded(OrderId, SkuIn(@namespace, line), line))).IsSuccess.ShouldBeTrue();
        }
    }

    async Task Establish()
    {
        _storeName = $"plans-{Guid.NewGuid():N}";
        _grains = Services.GetRequiredService<IGrainFactory>();
        foreach (var @namespace in Namespaces)
        {
            var store = await ChronicleClient.GetEventStore(_storeName, @namespace);
            await store.DiscoverAll();
            _stores[@namespace] = store;
        }

        var first = _stores[Namespaces[0]];
        _projectionId = first.Projections.GetProjectionIdFor<SharedOrderProjection>().Value;
        await first.RegisterAll();
        (await first.WaitForRegistration(TimeSpan.FromSeconds(30))).IsSuccess.ShouldBeTrue();

        // The projection is already registered when each namespace gets its first events.
        foreach (var @namespace in Namespaces)
        {
            (await _stores[@namespace].EventLog.Append(CustomerId, new SharedCustomerRegistered(CustomerNameIn(@namespace)))).IsSuccess.ShouldBeTrue();
        }

        foreach (var @namespace in Namespaces)
        {
            await AppendOrderIn(@namespace);
        }

        var definitions = await Services.GetRequiredService<IStorage>().GetEventStore(new Concepts.EventStoreName(_storeName)).ReadModels.GetAll();
        _readModelDefinition = definitions.Single(definition => definition.Identifier.Value.Contains(nameof(SharedOrder), StringComparison.Ordinal));

        foreach (var @namespace in Namespaces)
        {
            await WaitForOrder(@namespace, candidate => IsComplete(candidate, @namespace));
        }
    }
}
