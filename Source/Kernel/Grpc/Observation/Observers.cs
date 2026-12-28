// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services.Events;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;

// Cratis.Chronicle.Observation cannot be imported wholesale here: it declares the kernel-side command records that
// share their names with the contract types this file is built around, starting with RemoveObserver.
using IDormantObservers = Cratis.Chronicle.Observation.IDormantObservers;
using IObserverRemover = Cratis.Chronicle.Observation.IObserverRemover;
using JobId = Cratis.Choreography.Jobs.JobId;
using ObserverJobScope = Cratis.Chronicle.Observation.Jobs.ObserverJobScope;
using ObserverKey = Cratis.Chronicle.Concepts.Observation.ObserverKey;
using ObserverOperatorCommand = Cratis.Chronicle.Observation.Jobs.ObserverOperatorCommand;
using ObserverOperatorCommandJobs = Cratis.Chronicle.Observation.Jobs.ObserverOperatorCommandJobs;

namespace Cratis.Chronicle.Services.Observation;

/// <summary>
/// Represents an implementation of <see cref="IObservers"/>.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
/// <param name="storage">The <see cref="IStorage"/>.</param>
/// <param name="observerRemover">The <see cref="IObserverRemover"/> for removing observers.</param>
/// <param name="visibility">The <see cref="IConnectedClientsVisibility"/> limiting which connected clients a caller sees.</param>
/// <param name="options">The <see cref="IOptions{ChronicleOptions}"/> for configuration.</param>
/// <param name="namespaceCasing">The namespace casing resolver.</param>
/// <param name="dormantObservers">The <see cref="IDormantObservers"/> that tells a dormant observer from a resident one without waking it.</param>
internal sealed class Observers(
    IGrainFactory grainFactory,
    IStorage storage,
    IObserverRemover observerRemover,
    IConnectedClientsVisibility visibility,
    IOptions<ChronicleOptions> options,
    INamespaceCasing namespaceCasing,
    IDormantObservers? dormantObservers = null) : IObservers
{
    const int ObserverCompletionPollingDelayMs = 50;
    const ulong MaximumObserverCompletionRange = 10_000;

    /// <summary>
    /// Gets or sets the clock used for observer completion deadlines and polling.
    /// </summary>
    internal TimeProvider CompletionTimeProvider { get; set; } = TimeProvider.System;

    /// <inheritdoc/>
    public async Task<RetryPartitionResponse> RetryPartition(RetryPartition command, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(command.EventStore, command.Namespace, command.ObserverId, command.EventSequenceId), StoreAccess.Manage);
        await AcceptOperatorCommand(command, ObserverOperatorCommand.RetryPartition, command.Partition);
        return new RetryPartitionResponse { Outcome = PartitionRecoveryOutcome.Accepted };
    }

    /// <inheritdoc/>
    public async Task<ClearPartitionQuarantineResponse> ClearPartitionQuarantine(ClearPartitionQuarantine command, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(command.EventStore, command.Namespace, command.ObserverId, command.EventSequenceId), StoreAccess.Manage);
        await AcceptOperatorCommand(command, ObserverOperatorCommand.ClearPartitionQuarantine, command.Partition, command.RetryImmediately);
        return new ClearPartitionQuarantineResponse
        {
            Outcome = ClearPartitionQuarantineOutcome.Accepted,
            RetryOutcome = PartitionRecoveryOutcome.Accepted
        };
    }

    /// <inheritdoc/>
    public async Task<FastForwardResponse> FastForward(FastForward command, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(command.EventStore, command.Namespace, command.ObserverId, command.EventSequenceId), StoreAccess.Manage);
        await AcceptOperatorCommand(command, ObserverOperatorCommand.FastForward);
        return new FastForwardResponse
        {
            Outcome = FastForwardOutcome.Accepted,
            PreviousNextEventSequenceNumber = EventSequenceNumber.Unavailable.Value,
            NextEventSequenceNumber = EventSequenceNumber.Unavailable.Value
        };
    }

    /// <inheritdoc/>
    public async Task<ReplayResponse> Replay(Replay command, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(command.EventStore, command.Namespace, command.ObserverId, command.EventSequenceId), StoreAccess.Manage);

        // The replay is accepted as a job and the job id returned at once: the observer grain also serves its client's
        // subscriptions, so asking it directly can queue behind them for longer than a call may take. Clients read an empty
        // job id as JobId.NotSet (not replayable), so keep reporting it rather than throwing.
        var key = await ObserverExtensions.GetObserverKey(command, storage, namespaceCasing);
        var jobId = await ObserverOperatorCommandJobs.AcceptReplay(grainFactory, storage, key);
        return new ReplayResponse { JobId = jobId.Value.ToString() };
    }

    /// <inheritdoc/>
    public async Task ReplayPartition(ReplayPartition command, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(command.EventStore, command.Namespace, command.ObserverId, command.EventSequenceId), StoreAccess.Manage);
        await AcceptOperatorCommand(command, ObserverOperatorCommand.ReplayPartition, command.Partition);
    }

    /// <inheritdoc/>
    public async Task<WaitForObserverCompletionResponse> WaitForCompletion(WaitForObserverCompletionRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.EventSequenceId), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        var eventTypeTails = request.EventTypeTails
            .GroupBy(_ => _.EventType.Id, StringComparer.Ordinal)
            .ToDictionary(_ => _.Key, _ => _.Max(tail => tail.SequenceNumber), StringComparer.Ordinal);

        return await WaitForObservers(
            request,
            eventTypeTails,
            observer => eventTypeTails.Count == 0 || !observer.EventTypes.Any() || observer.EventTypes.Any(type => eventTypeTails.ContainsKey(type.Id)),
            null,
            context);
    }

    /// <inheritdoc/>
    public async Task<WaitForObserverCompletionResponse> WaitForCaughtUp(WaitForObserversCaughtUpRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.EventSequenceId), StoreAccess.Read);
        var started = CompletionTimeProvider.GetTimestamp();
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;

        var requestedIds = request.ObserverIds.Distinct(StringComparer.Ordinal).ToArray();
        var requestedSet = requestedIds.ToHashSet(StringComparer.Ordinal);

        // The target is the log as it is at the time of the call: one snapshot of the newest event of every type
        // the requested observers handle, so an observer that is idle because no newer event of its types exists
        // counts as caught up, and one that has not handled a relevant event does not.
        var eventSequence = storage.GetEventStore(request.EventStore).GetNamespace(request.Namespace).GetEventSequence(request.EventSequenceId);
        var observers = (await GetObservers(
            new AllObserversRequest { EventStore = request.EventStore, Namespace = request.Namespace },
            context))
            .Where(_ => _.EventSequenceId == request.EventSequenceId && requestedSet.Contains(_.Id))
            .ToArray();

        // An id that is unknown at the time of the call stays outstanding even if it registers later: its
        // event types were not part of the snapshot, so it cannot be judged against it.
        var unresolvedIds = requestedIds.Where(id => !observers.Any(_ => _.Id == id)).ToHashSet(StringComparer.Ordinal);
        var eventTypes = observers
            .SelectMany(_ => _.EventTypes)
            .GroupBy(_ => _.Id, StringComparer.Ordinal)
            .Select(_ => new Concepts.Events.EventType(_.Key, _.First().Generation))
            .ToArray();

        // The per-type tails are read before the sequence tail. The log only grows, so every per-type tail is
        // then at or below the sequence tail and none is lost to an append that lands between the two reads.
        IEnumerable<KeyValuePair<Concepts.Events.EventType, EventSequenceNumber>> tails = eventTypes.Length == 0
            ? []
            : await eventSequence.GetTailSequenceNumbersForEventTypes(eventTypes);
        var eventTypeTails = tails
            .Where(_ => _.Value.IsActualValue)
            .GroupBy(_ => _.Key.Id.Value, StringComparer.Ordinal)
            .ToDictionary(_ => _.Key, _ => _.Max(typeTail => typeTail.Value.Value), StringComparer.Ordinal);
        var tail = await eventSequence.GetTailSequenceNumber();
        context.CancellationToken.ThrowIfCancellationRequested();
        if (!tail.IsActualValue && unresolvedIds.Count == 0)
        {
            return new WaitForObserverCompletionResponse { IsSuccess = true };
        }

        var completionRequest = new WaitForObserverCompletionRequest
        {
            EventStore = request.EventStore,
            Namespace = request.Namespace,
            EventSequenceId = request.EventSequenceId,
            FirstEventSequenceNumber = 0UL,
            HasFirstEventSequenceNumber = true,
            TailEventSequenceNumber = tail.IsActualValue ? tail.Value : 0UL,
            TimeoutMilliseconds = request.TimeoutMilliseconds
        };

        return await WaitForObservers(
            completionRequest,
            eventTypeTails,
            observer => requestedSet.Contains(observer.Id) && (!observer.EventTypes.Any() || observer.EventTypes.Any(type => eventTypeTails.ContainsKey(type.Id))),
            requestedSet,
            context,
            started,
            unresolvedIds);
    }

    /// <inheritdoc/>
    public async Task ClearObserverQuarantine(ClearObserverQuarantine command, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(command.EventStore, command.Namespace, command.ObserverId, command.EventSequenceId), StoreAccess.Manage);
        await AcceptOperatorCommand(command, ObserverOperatorCommand.ClearObserverQuarantine);
    }

    /// <inheritdoc/>
    public async Task ClearFailedPartitions(ClearFailedPartitions command, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(command.EventStore, command.Namespace, command.ObserverId, command.EventSequenceId), StoreAccess.Manage);
        await (await grainFactory.GetObserver(command, storage, namespaceCasing)).ClearFailedPartitions();
    }

    /// <inheritdoc/>
    public async Task<RetryFailedPartitionsResponse> RetryFailedPartitions(RetryFailedPartitions command, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(command.EventStore, command.Namespace, command.ObserverId, command.EventSequenceId), StoreAccess.Manage);
        var key = await ObserverExtensions.GetObserverKey(command, storage, namespaceCasing);
        var (failedPartitions, _) = await Chronicle.Observation.RetryFailedPartitions.Accept(grainFactory, storage, key);
        return new RetryFailedPartitionsResponse { FailedPartitions = failedPartitions };
    }

    /// <inheritdoc/>
    public async Task<RemoveObserverResponse> RemoveObserver(RemoveObserver command, CallContext context = default)
    {
        await SystemStoreGuard.EnsureNotSystem(context, new(command.EventStore, command.Namespace, command.ObserverId, command.EventSequenceId), StoreAccess.Manage);
        var eventSequenceId = await Chronicle.Observation.ObserverEventSequenceResolver.Resolve(
            storage, command.EventStore, command.ObserverId, command.EventSequenceId);

        var result = await observerRemover.Remove(
            (Concepts.EventStoreName)command.EventStore,
            (Concepts.Observation.ObserverId)command.ObserverId,
            eventSequenceId);

        return new RemoveObserverResponse
        {
            Outcome = (ObserverRemovalOutcome)(int)result.Outcome,
            BlockingNamespace = result.Outcome == Concepts.Observation.ObserverRemovalOutcome.Removed || result.BlockingNamespace == Concepts.EventStoreNamespaceName.NotSet
                ? string.Empty
                : result.BlockingNamespace.Value
        };
    }

    /// <inheritdoc/>
    public async Task<ObserverInformation> GetObserverInformation(GetObserverInformationRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.ObserverId, request.EventSequenceId), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;

        // A dormant observer is subscribed and has no activation; inspecting it must not give it one.
        if (await FindDormant(request) is { Key: var dormantKey })
        {
            var observers = storage.GetEventStore(dormantKey.EventStore);
            var namespaceObservers = observers.GetNamespace(dormantKey.Namespace).Observers;
            if (await observers.Observers.Has(dormantKey.ObserverId))
            {
                return ToObserverInformation(
                    request.ObserverId,
                    await observers.Observers.Get(dormantKey.ObserverId),
                    await namespaceObservers.Get(dormantKey.ObserverId),
                    true,
                    await namespaceObservers.GetRunningStateChangedAt(dormantKey.ObserverId));
            }
        }

        var observer = await grainFactory.GetObserver(request, storage, namespaceCasing);
        var (definition, state, subscribed, runningStateChangedAt) = await observer.GetInformation();
        return ToObserverInformation(request.ObserverId, definition, state, subscribed, runningStateChangedAt);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Contracts.Clients.ConnectedClient>> GetConnectedClientsForObserver(GetConnectedClientsForObserverRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace, request.ObserverId, request.EventSequenceId), StoreAccess.Read);
        var caller = ConnectionCallers.From(context, options.Value);
        var clients = new List<Contracts.Clients.ConnectedClient>();

        // A dormant observer holds its clients in its durable subscription; reading them there leaves it dormant.
        if (await FindDormant(request) is { } dormant)
        {
            foreach (var target in dormant.Record.Targets)
            {
                var silo = SiloAddress.FromParsableString(target.Silo);
                var connectedClients = grainFactory.GetConnectedClients(silo);
                var connectionId = new Concepts.Clients.ConnectionId(target.ConnectionId);
                if (await connectedClients.IsConnected(connectionId))
                {
                    clients.Add(ToContract(await connectedClients.GetConnectedClient(connectionId), silo));
                }
            }

            return await visibility.Filter(clients, caller);
        }

        var subscription = await (await grainFactory.GetObserver(request, storage, namespaceCasing)).GetSubscription();
        foreach (var target in subscription.Targets.Where(_ => _.ConnectedClient is not null))
        {
            // The target holds the client as it looked when it subscribed - resolve it from the
            // silo's connected-clients registry for a fresh LastSeen, falling back to the snapshot
            // if it disconnected between the subscription being read and the lookup.
            var client = target.ConnectedClient!;
            var connectedClients = grainFactory.GetConnectedClients(target.SiloAddress);
            if (await connectedClients.IsConnected(client.ConnectionId))
            {
                client = await connectedClients.GetConnectedClient(client.ConnectionId);
            }

            clients.Add(ToContract(client, target.SiloAddress));
        }

        return await visibility.Filter(clients, caller);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ObserverInformation>> GetObservers(AllObserversRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        var observerDefinitions = await storage.GetEventStore(request.EventStore).Observers.GetAll();
        var observerStateStorage = storage.GetEventStore(request.EventStore).GetNamespace(request.Namespace).Observers;
        var observerStates = await observerStateStorage.GetAll();
        var runningStatesChangedAt = await observerStateStorage.GetRunningStatesChangedAt();
        var observers =
            from definition in observerDefinitions
            join state in observerStates on definition.Identifier equals state.Identifier into stateGroup
            from state in stateGroup.DefaultIfEmpty(Storage.Observation.ObserverState.Empty)
            select (definition, state);

        return observers.ToContract(runningStatesChangedAt);
    }

    /// <inheritdoc/>
    public IObservable<IEnumerable<ObserverInformation>> ObserveObservers(AllObserversRequest request, CallContext context = default) =>
        SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace), StoreAccess.Read, () =>
            Observable.FromAsync(async () =>
            {
                request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
                return request;
            })
            .SelectMany(_ => ObserveGuardedObservers(request, context))
            .TakeUntil(Observable.Create<bool>(observer =>
                context.CancellationToken.Register(() => observer.OnNext(true)))));

    /// <inheritdoc/>
    public async Task<IEnumerable<ObserverInformation>> GetReplayableObserversForEventTypes(GetReplayableObserversForEventTypesRequest request, CallContext context = default)
    {
        await SystemStoreGuard.Ensure(context, new(request.EventStore, request.Namespace), StoreAccess.Read);
        request.Namespace = (await namespaceCasing.Canonicalize(request.EventStore, request.Namespace)).Value;
        var eventTypes = request.EventTypes.ToChronicle();
        var observerDefinitions = await storage.GetEventStore(request.EventStore).Observers.GetReplayableObserversForEventTypes(eventTypes);
        var observerStateStorage = storage.GetEventStore(request.EventStore).GetNamespace(request.Namespace).Observers;
        var observerStates = await observerStateStorage.GetAll();
        var runningStatesChangedAt = await observerStateStorage.GetRunningStatesChangedAt();

        // Inner join on purpose: only replayable observers that already have state are candidates for
        // replay. Unlike the all-observers listing — where an observer should appear even before it has
        // run — an observer with no state has nothing to replay and must not be returned here.
        var observers =
            from definition in observerDefinitions
            join state in observerStates on definition.Identifier equals state.Identifier
            select (definition, state);

        return observers.ToContract(runningStatesChangedAt);
    }

    static bool NeedsSubscription(
        ObserverInformation observer,
        Dictionary<string, ulong> eventTypeTails,
        ulong tailEventSequenceNumber,
        HashSet<string> failedObserverIds)
    {
        if (failedObserverIds.Contains(observer.Id))
        {
            return true;
        }

        var lastHandled = (EventSequenceNumber)observer.LastHandledEventSequenceNumber;
        if (!lastHandled.IsActualValue)
        {
            return true;
        }

        var rawTarget = eventTypeTails.Count == 0 || !observer.EventTypes.Any()
            ? tailEventSequenceNumber
            : observer.EventTypes.Where(type => eventTypeTails.ContainsKey(type.Id)).Max(type => eventTypeTails[type.Id]);
        return lastHandled < (EventSequenceNumber)rawTarget;
    }

    static bool HasEffectiveFilters(Concepts.Observation.ObserverFilters filters) =>
        filters.Tags.Any() ||
        (filters.EventSourceType is { } eventSourceType && eventSourceType != EventSourceType.Unspecified) ||
        filters.EventStreamType is { IsAll: false };

    /// <summary>
    /// Check whether the appended range is unambiguous enough to inspect. Tail zero is
    /// safe without a presence bit because the range can contain only the first event.
    /// </summary>
    /// <param name="request">The append wait request.</param>
    /// <param name="target">The last relevant event for this observer.</param>
    /// <returns>True when it is safe to inspect the appended range.</returns>
    static bool HasBoundedAppendRange(WaitForObserverCompletionRequest request, EventSequenceNumber target) =>
        (request.HasFirstEventSequenceNumber || request.FirstEventSequenceNumber > 0 || request.TailEventSequenceNumber == EventSequenceNumber.First.Value) &&
        request.FirstEventSequenceNumber <= request.TailEventSequenceNumber &&
        request.FirstEventSequenceNumber <= target.Value;

    static Contracts.Clients.ConnectedClient ToContract(Concepts.Clients.ConnectedClient client, SiloAddress silo) => new()
    {
        ConnectionId = client.ConnectionId,
        Version = client.Version,
        LastSeen = client.LastSeen,
        IsRunningWithDebugger = client.IsRunningWithDebugger,
        SiloAddress = silo.ToParsableString(),
        ProcessId = client.ProcessId,
        ProcessPath = client.ProcessPath,
        MachineName = client.MachineName,
        ClientType = client.ClientType
    };

    static ObserverInformation ToObserverInformation(
        string observerId,
        Storage.Observation.ObserverDefinition definition,
        ObserverState state,
        bool subscribed,
        DateTimeOffset? runningStateChangedAt)
    {
        return new ObserverInformation
        {
            Id = observerId,
            EventSequenceId = definition.EventSequenceId,
            Type = definition.Type.ToContract(),
            Owner = definition.Owner.ToContract(),
            EventTypes = definition.EventTypes.ToContract(),
            NextEventSequenceNumber = state.NextEventSequenceNumber,
            LastHandledEventSequenceNumber = state.LastHandledEventSequenceNumber,
            TailEventSequenceNumber = state.TailEventSequenceNumber,
            HandledEventCount = state.HandledEventCount,
            RunningState = state.RunningState.ToContract(),
            RunningStateChangedAt = runningStateChangedAt,
            IsReplayWaiting = ObserverJobScope.HasRequestedReplayWaiting(state),
            IsSubscribed = subscribed,
            IsReplayable = definition.IsReplayable
        };
    }

    /// <summary>
    /// Accepts an operator command as a job, so it is answered at once however busy the observer is.
    /// </summary>
    /// <param name="command">The <see cref="IObserverCommand"/> that identifies the observer.</param>
    /// <param name="operatorCommand">The <see cref="ObserverOperatorCommand"/> to carry out.</param>
    /// <param name="partition">The partition the command is for, for the commands that are for one partition.</param>
    /// <param name="retryImmediately">Whether clearing the quarantine of a partition also retries it.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="Chronicle.Observation.ObserverOperatorCommandNotAccepted">The jobs manager did not accept the command.</exception>
    async Task AcceptOperatorCommand(IObserverCommand command, ObserverOperatorCommand operatorCommand, string? partition = null, bool retryImmediately = false)
    {
        var key = await ObserverExtensions.GetObserverKey(command, storage, namespaceCasing);
        if (await ObserverOperatorCommandJobs.Accept(grainFactory, key, operatorCommand, partition, retryImmediately) == JobId.NotSet)
        {
            throw new Chronicle.Observation.ObserverOperatorCommandNotAccepted(operatorCommand, key);
        }
    }

    IObservable<IEnumerable<ObserverInformation>> ObserveGuardedObservers(AllObserversRequest request, CallContext context)
    {
        var observerStateStorage = storage.GetEventStore(request.EventStore).GetNamespace(request.Namespace).Observers;
        return Observable.Defer(() =>
        {
            var changedAt = new RunningStatesChangedAtCache(observerStateStorage);
            var enrichedStates = observerStateStorage
                .ObserveAll()
                .Select(observerStates => Observable.FromAsync(async () =>
                {
                    var snapshot = observerStates as IReadOnlyCollection<Storage.Observation.ObserverState> ?? observerStates.ToArray();
                    var runningStatesChangedAt = await changedAt.GetFor(snapshot);
                    return (States: snapshot, RunningStatesChangedAt: runningStatesChangedAt);
                }))
                .Concat();

            return enrichedStates.CombineLatest(
                storage.GetEventStore(request.EventStore).Observers.ObserveAll(),
                (enriched, definitions) =>
                {
                    var observers =
                        from definition in definitions
                        join state in enriched.States on definition.Identifier equals state.Identifier into stateGroup
                        from state in stateGroup.DefaultIfEmpty(Storage.Observation.ObserverState.Empty)
                        select (definition, state);
                    return observers.ToContract(enriched.RunningStatesChangedAt).ToArray();
                })
                .TakeUntil(Observable.Create<bool>(observer =>
                    context.CancellationToken.Register(() => observer.OnNext(true))));
        });
    }

    async Task<WaitForObserverCompletionResponse> WaitForObservers(
        WaitForObserverCompletionRequest request,
        Dictionary<string, ulong> eventTypeTails,
        Func<ObserverInformation, bool> isAwaited,
        IReadOnlySet<string>? requiredObserverIds,
        CallContext context,
        long? budgetStarted = null,
        IReadOnlySet<string>? unresolvedObserverIds = null)
    {
        var started = budgetStarted ?? CompletionTimeProvider.GetTimestamp();

        // Recheck the subscription on every poll, but retain a matching event for unchanged filters
        // and event types. An unsubscribed observer or an unknown match cannot be cached.
        var lastMatchingEvents = new Dictionary<string, CachedMatchingEvent>();
        while (true)
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            var sequenceObservers = (await GetObservers(
                new AllObserversRequest
                {
                    EventStore = request.EventStore,
                    Namespace = request.Namespace
                },
                context))
                .Where(_ => _.EventSequenceId == request.EventSequenceId)
                .ToArray();
            var observers = sequenceObservers.Where(isAwaited).ToArray();

            // A required observer that does not exist can never be caught up: a mistyped id must not read as success.
            var missingObserverIds = requiredObserverIds is null
                ? []
                : requiredObserverIds.Where(id => !sequenceObservers.Any(_ => _.Id == id)).ToArray();

            if (observers.Length == 0 && missingObserverIds.Length == 0 && unresolvedObserverIds is not { Count: > 0 })
            {
                return new WaitForObserverCompletionResponse
                {
                    IsSuccess = true
                };
            }

            var observerIds = observers.Select(_ => (Concepts.Observation.ObserverId)_.Id).ToArray();
            var failedPartitions = await storage
                .GetEventStore(request.EventStore)
                .GetNamespace(request.Namespace)
                .FailedPartitions
                .GetFor(observerIds);
            var failedObserverIds = failedPartitions.Partitions.Select(_ => _.ObserverId.Value).ToHashSet(StringComparer.Ordinal);
            var undecidedObservers = observers.Where(_ => NeedsSubscription(_, eventTypeTails, request.TailEventSequenceNumber, failedObserverIds)).ToArray();
            var subscriptions = await Task.WhenAll(undecidedObservers.Select(observer =>
                grainFactory.GetGrain<Chronicle.Observation.IObserver>(
                    new Concepts.Observation.ObserverKey(observer.Id, request.EventStore, request.Namespace, request.EventSequenceId)).GetSubscription()));
            var matchingObserverIds = new HashSet<string>(StringComparer.Ordinal);
            var outstanding = new List<string>();
            for (var index = 0; index < undecidedObservers.Length; index++)
            {
                var observer = undecidedObservers[index];
                var subscription = subscriptions[index];

                // Internal kernel reactors may intentionally have no subscription in this namespace.
                // Kernel-owned projections and external observers still need to handle the append,
                // even before they subscribe. Disconnected client observers must also be awaited.
                if (observer is { Owner: ObserverOwner.Kernel, Type: ObserverType.Reactor } && subscription is not { IsSubscribed: true })
                {
                    continue;
                }

                var subscribedEventTypes = subscription is { IsSubscribed: true }
                    ? subscription.EventTypes.Select(_ => _.Id.Value).ToArray()
                    : observer.EventTypes.Select(_ => _.Id).ToArray();
                if (eventTypeTails.Count > 0 && subscribedEventTypes.Length > 0 && !subscribedEventTypes.Any(eventTypeTails.ContainsKey))
                {
                    continue;
                }

                var target = (EventSequenceNumber)(eventTypeTails.Count == 0 || subscribedEventTypes.Length == 0
                    ? request.TailEventSequenceNumber
                    : subscribedEventTypes.Where(eventTypeTails.ContainsKey).Max(_ => eventTypeTails[_]));
                var lastHandled = (EventSequenceNumber)observer.LastHandledEventSequenceNumber;
                var hasFailedPartitions = failedObserverIds.Contains(observer.Id);
                if (!hasFailedPartitions && lastHandled.IsActualValue && lastHandled >= target)
                {
                    continue;
                }

                var lastMatchingEvent = (EventSequenceNumber?)target;

                if (subscription is { IsSubscribed: true, Filters: { } filters } && HasEffectiveFilters(filters) && HasBoundedAppendRange(request, target))
                {
                    if (lastMatchingEvents.TryGetValue(observer.Id, out var cached) &&
                        cached.IncludesHandledEvents == hasFailedPartitions &&
                        cached.LastMatchingEvent <= target &&
                        cached.Filters.EventSourceType == filters.EventSourceType &&
                        cached.Filters.EventStreamType == filters.EventStreamType &&
                        cached.Filters.Tags.SequenceEqual(filters.Tags) &&
                        cached.SubscriptionEventTypes.SequenceEqual(subscription.EventTypes) &&
                        cached.ObserverEventTypeIds.SequenceEqual(observer.EventTypes.Select(_ => _.Id)))
                    {
                        lastMatchingEvent = cached.LastMatchingEvent;
                    }
                    else
                    {
                        lastMatchingEvent = await GetLastMatchingEvent(request, subscription, lastHandled, target, filters, hasFailedPartitions, started, context.CancellationToken);
                        if (lastMatchingEvent is not null)
                        {
                            lastMatchingEvents[observer.Id] = new(
                                filters with { Tags = filters.Tags.ToArray() },
                                subscription.EventTypes.ToArray(),
                                observer.EventTypes.Select(_ => _.Id).ToArray(),
                                hasFailedPartitions,
                                lastMatchingEvent);
                        }
                    }
                }

                if (lastMatchingEvent is null)
                {
                    continue;
                }

                matchingObserverIds.Add(observer.Id);
                if (!hasFailedPartitions && (!lastHandled.IsActualValue || lastHandled < lastMatchingEvent))
                {
                    outstanding.Add(observer.Id);
                }
            }

            outstanding.AddRange(missingObserverIds);
            if (unresolvedObserverIds is not null)
            {
                outstanding.AddRange(unresolvedObserverIds.Where(id => !outstanding.Contains(id)));
            }
            var relevantFailures = failedPartitions.Partitions.Where(_ => matchingObserverIds.Contains(_.ObserverId.Value)).ToArray();
            if (outstanding.Count == 0)
            {
                return new WaitForObserverCompletionResponse
                {
                    IsSuccess = relevantFailures.Length == 0,
                    FailedPartitions = relevantFailures.ToContract().ToArray()
                };
            }

            if (request.TimeoutMilliseconds > 0 && CompletionTimeProvider.GetElapsedTime(started).TotalMilliseconds >= request.TimeoutMilliseconds)
            {
                return new WaitForObserverCompletionResponse
                {
                    TimedOut = true,
                    FailedPartitions = relevantFailures.ToContract().ToArray(),
                    OutstandingObservers = outstanding.ToArray()
                };
            }

            var delayMs = (double)ObserverCompletionPollingDelayMs;
            if (budgetStarted is not null && request.TimeoutMilliseconds > 0)
            {
                delayMs = Math.Max(1, Math.Min(delayMs, request.TimeoutMilliseconds - CompletionTimeProvider.GetElapsedTime(started).TotalMilliseconds));
            }

            await Task.Delay(TimeSpan.FromMilliseconds(delayMs), CompletionTimeProvider, context.CancellationToken);
        }
    }

    async Task<EventSequenceNumber?> GetLastMatchingEvent(
        WaitForObserverCompletionRequest request,
        Chronicle.Observation.ObserverSubscription subscription,
        EventSequenceNumber lastHandled,
        EventSequenceNumber target,
        Concepts.Observation.ObserverFilters filters,
        bool includeHandledEvents,
        long started,
        CancellationToken cancellationToken)
    {
        // The caller only scans a known appended range. A failed observer must check the entire
        // append even if its last-handled position has already reached the tail.
        var start = (EventSequenceNumber)request.FirstEventSequenceNumber;
        if (!includeHandledEvents && lastHandled.IsActualValue && lastHandled.Next() > start)
        {
            start = lastHandled.Next();
        }

        if (start > target)
        {
            return null;
        }

        var eventTypes = subscription.EventTypes.Count > 0 ? subscription.EventTypes.ToArray() : null;
        var tags = filters.Tags.Any() ? filters.Tags.Select(_ => (Tag)_).ToArray() : null;
        var eventSequence = storage.GetEventStore(request.EventStore)
            .GetNamespace(request.Namespace)
            .GetEventSequence(request.EventSequenceId);

        // Scan newest page first and stop at the first page with a match, so the cost follows the distance back to
        // the last matching event rather than the size of the backlog. A scan that outlives the call's deadline
        // gives up and keeps the conservative target, which leaves the observer outstanding.
        var pageEnd = target;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pageStart = pageEnd.Value - start.Value >= MaximumObserverCompletionRange
                ? (EventSequenceNumber)(pageEnd.Value - MaximumObserverCompletionRange + 1)
                : start;

            EventSequenceNumber? lastMatch = null;
            using (var cursor = await eventSequence.GetRange(
                pageStart,
                pageEnd,
                eventSourceId: null,
                eventTypes: eventTypes,
                tags: tags,
                eventSourceType: filters.EventSourceType,
                eventStreamType: filters.EventStreamType,
                cancellationToken: cancellationToken))
            {
                while (await cursor.MoveNext())
                {
                    foreach (var @event in cursor.Current)
                    {
                        if (eventTypes?.Any(type => type.Id == @event.Context.EventType.Id) != false &&
                            filters.Matches(@event) &&
                            (lastMatch is null || @event.Context.SequenceNumber > lastMatch))
                        {
                            lastMatch = @event.Context.SequenceNumber;
                        }
                    }
                }
            }

            // A cancelled cursor ends as if it had read the whole page, so what it found says nothing.
            cancellationToken.ThrowIfCancellationRequested();

            if (lastMatch is not null || pageStart <= start)
            {
                return lastMatch;
            }

            if (request.TimeoutMilliseconds > 0 && CompletionTimeProvider.GetElapsedTime(started).TotalMilliseconds >= request.TimeoutMilliseconds)
            {
                return target;
            }

            pageEnd = (EventSequenceNumber)(pageStart.Value - 1);
        }
    }

    async Task<(ObserverKey Key, ObserverDurableSubscription Record)?> FindDormant(IObserverCommand command)
    {
        if (dormantObservers is null)
        {
            return null;
        }

        var eventSequenceId = await Chronicle.Observation.ObserverEventSequenceResolver.Resolve(storage, command.EventStore, command.ObserverId, command.EventSequenceId);
        var @namespace = await namespaceCasing.Canonicalize(command.EventStore, command.Namespace);
        var key = new ObserverKey(command.ObserverId, command.EventStore, @namespace, eventSequenceId);
        return await dormantObservers.Find(key) is { } record ? (key, record) : null;
    }

    sealed record CachedMatchingEvent(
        Concepts.Observation.ObserverFilters Filters,
        EventType[] SubscriptionEventTypes,
        string[] ObserverEventTypeIds,
        bool IncludesHandledEvents,
        EventSequenceNumber LastMatchingEvent);
}
