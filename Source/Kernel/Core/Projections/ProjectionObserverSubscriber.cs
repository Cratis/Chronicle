// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;

using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;
using EngineProjectionsManager = Cratis.Chronicle.Projections.Engine.IProjectionsManager;
using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjectionObserverSubscriber"/> and
/// <see cref="ICollapsingProjectionObserverSubscriber"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ProjectionObserverSubscriber"/> class.
/// <para>
/// Which of the two interfaces a projection subscribes as decides how its activations are keyed, and that is the
/// whole difference between them: a projection keyed on the event source id gets an activation per partition,
/// spread across the cluster, while a projection whose key can collapse several event sources onto one document
/// gets a single activation for every partition. The latter is what makes the coarse mode of
/// <see cref="ProjectionHandleLock"/> - which is process local - sufficient: without it, two silos would run the
/// read-modify-write cycle against the same document without seeing each other's lock. The cost is that a
/// collapsing projection is bounded by one activation on one silo, which is what the coarse lock already implied
/// within a silo.
/// </para>
/// </remarks>
/// <param name="projectionFactory"><see cref="IProjectionFactory"/> for creating projections.</param>
/// <param name="projectionPipelineManager"><see cref="IProjectionPipelineManager"/> for creating projection pipelines.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting to and from <see cref="ExpandoObject"/>.</param>
/// <param name="storage"><see cref="IStorage"/> for accessing storage.</param>
/// <param name="engineProjectionsManager">The silo-local engine <see cref="EngineProjectionsManager"/>, whose projection fingerprint reveals a definition change this subscriber was not notified about.</param>
/// <param name="logger">The logger.</param>
/// <param name="watchGates">The optional silo-local fast path for projections known to be watched.</param>
/// <param name="timeProvider">The optional clock for timing page handling.</param>
/// <param name="announcedReadModels">The <see cref="IAnnouncedReadModels"/> telling when the read model's definition changed; the held pipeline is kept when omitted.</param>
public class ProjectionObserverSubscriber(
    IProjectionFactory projectionFactory,
    IProjectionPipelineManager projectionPipelineManager,
    IExpandoObjectConverter expandoObjectConverter,
    IStorage storage,
    EngineProjectionsManager engineProjectionsManager,
    ILogger<ProjectionObserverSubscriber> logger,
    IProjectionWatchGates? watchGates = null,
    TimeProvider? timeProvider = null,
    IAnnouncedReadModels? announcedReadModels = null) : Grain, IProjectionObserverSubscriber, ICollapsingProjectionObserverSubscriber, INotifyProjectionDefinitionsChanged
{
    readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    readonly LocalProjectionReplays _localReplays = LocalProjectionReplays.For(projectionPipelineManager);

    ObserverSubscriberKey _key = ObserverSubscriberKey.Unspecified;
    ObserverKey _observerKey = ObserverKey.NotSet;
    ProjectionPipelineBinding? _binding;
    ProjectionPipelineBinding? _replayBinding;
    IProjectionChangesetNotifier? _changesetNotifier;
    ProjectionWatchGate _watchGate = ProjectionWatchGate.Closed;
    Exception? _pipelineBuildFailure;
    ProjectionDefinition _definition = null!;
    Dictionary<Key, AppendedEvent>? _affectedParents;
    long _comparedAnnouncement;

    ProjectionPipelineBinding? DeliveryBinding => _replayBinding ?? _binding;

    IProjectionPipeline? Pipeline => DeliveryBinding?.Pipeline;

    EngineProjection? Projection => DeliveryBinding?.Projection;

    JsonSchema? Schema => DeliveryBinding?.ReadModel.GetSchemaForLatestGeneration();

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        (_observerKey, _key) = this.GetKeys();

        // Direct grain-to-observer notification — the previous Orleans MemoryStreams pub-sub
        // propagated subscribers to the producer's PullingAgent on a periodic refresh that
        // could lag the first publish and silently drop it under load.
        var notifierKey = new ProjectionChangesetNotifierKey(_key.ObserverId, _key.EventStore, _key.Namespace);
        _changesetNotifier = GrainFactory.GetGrain<IProjectionChangesetNotifier>(notifierKey);
        _watchGate = watchGates?.GateFor(notifierKey) ?? ProjectionWatchGate.Closed;

        var projection = GrainFactory.GetGrain<IProjection>(new ProjectionKey(_key.ObserverId, _key.EventStore));
        await projection.SubscribeDefinitionsChanged(this.AsReference<INotifyProjectionDefinitionsChanged>());

        // Only the Projection grain persists definitions. Subscribers retain no grain state.
        _definition = await projection.GetDefinition();
        await HandlePipeline();
    }

    /// <inheritdoc/>
    public override async Task OnDeactivateAsync(DeactivationReason reason, CancellationToken cancellationToken)
    {
        if (reason.ReasonCode == DeactivationReasonCode.ShuttingDown)
        {
            // The projection grain is deactivating with the silo too, so the call could not complete.
            logger.SkippingDefinitionUnsubscribeDuringShutdown(_key);
            return;
        }

        var projection = GrainFactory.GetGrain<IProjection>(new ProjectionKey(_key.ObserverId, _key.EventStore));
        await projection.UnsubscribeDefinitionsChanged(this.AsReference<INotifyProjectionDefinitionsChanged>());
    }

    /// <inheritdoc/>
    public async Task OnProjectionDefinitionsChanged(ProjectionDefinition definition)
    {
        _definition = definition;

        // Pipeline caches are silo-local; a definition notification must evict this subscriber's cache too.
        projectionPipelineManager.EvictFor(_key.EventStore, _key.Namespace, _key.ObserverId);
        await HandlePipeline();
    }

    /// <inheritdoc/>
    public async Task<ObserverSubscriberResult> OnNext(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context)
    {
        var ownerAtStart = _localReplays.Find(_observerKey);
        var owner = ReplayOwnerFor(context, ownerAtStart);
        using var delivery = owner?.EnterDelivery(context.ReplayEpoch?.Value);
        if (owner is not null && delivery is null) return ReplayOwnerUnavailable();

        _replayBinding = owner?.Binding;

        try
        {
            var (result, notification) = await HandleRun(partition, events, BuildNotificationIfWatched, (context, null, owner is not null, ownerAtStart));
            ScheduleAffectedParentNotifications();
            if (result.State != ObserverSubscriberState.Ok)
            {
                return result;
            }

            try
            {
                if (notification is not null)
                {
                    await _changesetNotifier!.Notify(_key.Namespace, notification.ReadModelKey, notification.ReadModel, notification.Change);
                }
            }
            catch (Exception ex)
            {
                // The events are handled and persisted, so handling them again only to repeat the notification would apply them twice.
                logger.NotificationFailed(ex, _key);
            }

            logger.SuccessfullyHandledAllEvents(_key);
            return result;
        }
        finally
        {
            _replayBinding = null;
        }
    }

    /// <inheritdoc/>
    public async Task<ObserverSubscriberResult> OnNextPage(IEnumerable<AppendedEvent> events, ObserverSubscriberContext context)
    {
        var ownerAtStart = _localReplays.Find(_observerKey);
        var owner = ReplayOwnerFor(context, ownerAtStart);
        using var delivery = owner?.EnterDelivery(context.ReplayEpoch?.Value);
        if (owner is not null && delivery is null) return ReplayOwnerUnavailable();

        _replayBinding = owner?.Binding;

        try
        {
            var budgetElapsed = StartBudget(context.HandlingBudget);
            var page = events.ToArray();
            var notifications = new List<ReadModelChangeNotification>();
            var lastSuccessful = EventSequenceNumber.Unavailable;
            ObserverSubscriberResult? failure = null;
            await PreparePage(page, owner is not null, IsReplayDelivery(context.Origin, context.ReplayEpoch is not null));
            var preparedPipeline = Pipeline;
            var preparedSchema = Schema;
            try
            {
                // An already watched page keeps its per-run payloads. For an unwatched page collect only keys and
                // change metadata. A watcher that joins mid-page needs the final state, not a retained run state
                // (a bulk sink can mutate that state in place).
                var touched = await StartPageChangeTracking(page.Length);
                Func<PendingNotification?, ValueTask<ReadModelChangeNotification?>> buildNotification = ForPage;
                foreach (var (partition, run) in UntilBudgetElapsed(PartitionRuns(page), budgetElapsed))
                {
                    var (result, notification) = await HandleRun(partition, run, buildNotification, (context, budgetElapsed, owner is not null, ownerAtStart));
                    if (result.State != ObserverSubscriberState.Ok)
                    {
                        failure = FailureInPage(page, partition, run, result, lastSuccessful);
                        break;
                    }

                    if (notification is not null)
                    {
                        notifications.Add(notification);
                    }

                    logger.SuccessfullyHandledAllEvents(_key);
                    lastSuccessful = result.LastSuccessfulObservation;
                }

                ScheduleAffectedParentNotifications();
                try
                {
                    await PublishPageNotifications(touched, preparedPipeline, preparedSchema, notifications);
                }
                catch (Exception ex)
                {
                    // The handled runs are already persisted. A run that failed on its own keeps its own failure.
                    logger.NotificationFailed(ex, _key);
                }

                return failure ?? ObserverSubscriberResult.Ok(lastSuccessful);

                ValueTask<ReadModelChangeNotification?> ForPage(PendingNotification? pending)
                {
                    if (pending is not { } candidate)
                    {
                        return ValueTask.FromResult<ReadModelChangeNotification?>(null);
                    }

                    if (touched is not null && ReferenceEquals(preparedPipeline, Pipeline))
                    {
                        var wasCreatedInPage = touched.TryGetValue(candidate.Context.Key, out var previous) && previous.IsNewInstance;
                        touched[candidate.Context.Key] = new(candidate.Partition, candidate.IsNewInstance || wasCreatedInPage, candidate.LastEvent);
                        return ValueTask.FromResult<ReadModelChangeNotification?>(null);
                    }

                    // A definition refresh can replace the prepared pipeline during a run. The replacement uses the eager path.
                    touched?.Remove(candidate.Context.Key);
                    return ValueTask.FromResult<ReadModelChangeNotification?>(BuildNotification(candidate));
                }
            }
            finally
            {
                preparedPipeline?.ClearPreparedPage();
            }
        }
        finally
        {
            _replayBinding = null;
        }
    }

    static ObserverSubscriberResult FailureInPage(AppendedEvent[] page, Key partition, AppendedEvent[] run, ObserverSubscriberResult result, EventSequenceNumber lastSuccessful)
    {
        var handledUpTo = result.HandledAnyEvents ? result.LastSuccessfulObservation : lastSuccessful;
        if (result.FailedAt.IsActualValue)
        {
            // The failed write can be from an earlier run, so runs after it do not count as handled either.
            if (handledUpTo.IsActualValue && handledUpTo >= result.FailedAt)
            {
                handledUpTo = page.LastOrDefault(_ => _.Context.SequenceNumber < result.FailedAt)?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable;
            }

            return result with { LastSuccessfulObservation = handledUpTo, FailedPartition = partition };
        }

        var failedEvent = result.HandledAnyEvents
            ? run.FirstOrDefault(_ => _.Context.SequenceNumber > result.LastSuccessfulObservation) ?? run[^1]
            : run[0];
        return result with
        {
            LastSuccessfulObservation = handledUpTo,
            FailedPartition = partition,
            FailedAt = failedEvent.Context.SequenceNumber
        };
    }

    static IEnumerable<(Key Partition, AppendedEvent[] Events)> PartitionRuns(AppendedEvent[] page)
    {
        var offset = 0;
        while (offset < page.Length)
        {
            var start = offset;
            var partition = page[start].Context.EventSourceId;
            do
            {
                offset++;
            }
            while (offset < page.Length && page[offset].Context.EventSourceId == partition);

            yield return (partition, page[start..offset]);
        }
    }

    static IEnumerable<T> UntilBudgetElapsed<T>(IEnumerable<T> items, Func<bool>? budgetElapsed) =>
        budgetElapsed is null ? items : StopAfterBudget(items, budgetElapsed);

    static IEnumerable<T> StopAfterBudget<T>(IEnumerable<T> items, Func<bool> budgetElapsed)
    {
        foreach (var item in items)
        {
            // Yield the first item regardless of elapsed time, and let its work finish before checking again.
            yield return item;
            if (budgetElapsed()) yield break;
        }
    }

    static bool IsPlainRoot(ProjectionDefinition definition) =>
        definition.Join.Count == 0 &&
        definition.Children.Count == 0 &&
        definition.Nested is null or { Count: 0 } &&
        definition.Graph?.IsEmpty != false &&
        definition.RemovedWith.Count == 0 &&
        definition.RemovedWithJoin.Count == 0;

    static ObserverSubscriberResult MergeWriteFailure(ObserverSubscriberResult result, ObserverSubscriberResult writeFailure, bool interrupted)
    {
        // A collected failure can rewind progress, but must not move it past the event that threw.
        var advancesPastThrow = interrupted && writeFailure.HandledAnyEvents &&
            (!result.HandledAnyEvents || writeFailure.LastSuccessfulObservation > result.LastSuccessfulObservation);
        return (advancesPastThrow ? result : writeFailure) with
        {
            ExceptionMessages = writeFailure.ExceptionMessages.Union(result.ExceptionMessages).ToArray(),
            ExceptionStackTrace = result.ExceptionStackTrace
        };
    }

    static ObserverSubscriberResult? OwnBulkFailure(Key partition, IEnumerable<AppendedEvent> events, IEnumerable<SinkFailedPartition> ownFailedPartitions)
    {
        var deliveryFailure = ownFailedPartitions.MinBy(_ => _.EventSequenceNumber.Value);
        if (deliveryFailure is null)
        {
            return null;
        }

        var lastHandled = events.TakeWhile(_ => _.Context.SequenceNumber < deliveryFailure.EventSequenceNumber)
            .LastOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable;

        // A buffered write can belong to an earlier run, page or batch than the events delivered now. Name its event,
        // so a retry starts there and not at the first event of this delivery.
        return ObserverSubscriberResult.Failed(lastHandled, ProjectionBulkFailures.MessageFor(deliveryFailure)) with
        {
            FailedPartition = partition,
            FailedAt = deliveryFailure.EventSequenceNumber
        };
    }

    static LocalProjectionReplays.Owner? ReplayOwnerFor(ObserverSubscriberContext context, LocalProjectionReplays.Owner? owner) =>
        IsReplayDelivery(context.Origin, context.ReplayEpoch is not null) && owner?.MatchesDelivery(context.ReplayEpoch?.Value) == true ? owner : null;

    static ObserverSubscriberResult ReplayOwnerUnavailable() => new(
        ObserverSubscriberState.Failed,
        EventSequenceNumber.Unavailable,
        ["The local projection replay cannot accept this delivery."],
        string.Empty);

    static bool IsReplayDelivery(ObservationOrigin origin, bool hasReplayEpoch) => origin == ObservationOrigin.Replay || hasReplayEpoch;

    Func<bool>? StartBudget(TimeSpan? duration)
    {
        if (duration is not { } budget) return null;
        var started = _clock.GetTimestamp();
        return () => _clock.GetElapsedTime(started) >= budget;
    }

    async ValueTask<Dictionary<Key, PageChange>?> StartPageChangeTracking(int pageLength) =>
        pageLength > 0 && !_watchGate.IsOpen && CanReadFinalPageState() && !await AskNotifierWhetherWatched() ? [] : null;

    bool CanReadFinalPageState() =>
        // Keep protected, cross-key (including child removals), removal, and publication projections eager:
        // rereading their root keys does not generally reconstruct a safe, complete notification.
        Schema?.HasSchemaMetadata() == false &&
        Projection is { IsEventSourceKeyed: true } projection &&
        projection.ReadModel.Sink.Type != WellKnownSinkTypes.EventSequence &&
        _definition.Scope == ProjectionScope.Namespaced &&
        IsPlainRoot(_definition);

    async Task PublishPageNotifications(Dictionary<Key, PageChange>? touched, IProjectionPipeline? pipeline, JsonSchema? schema, List<ReadModelChangeNotification> notifications)
    {
        if (touched is { Count: > 0 })
        {
            await AddFinalPageNotifications(touched, pipeline!, schema!, notifications);
        }

        if (notifications.Count > 0)
        {
            await _changesetNotifier!.NotifyMany(_key.Namespace, notifications);
        }
    }

    async Task AddFinalPageNotifications(Dictionary<Key, PageChange> touched, IProjectionPipeline pipeline, JsonSchema schema, List<ReadModelChangeNotification> notifications)
    {
        if (!await AskNotifierWhetherWatched())
        {
            logger.SkippingNotificationNobodyWatches(_key);
            return;
        }

        foreach (var (key, state) in await pipeline.ReadCurrent(touched.Keys))
        {
            if (CanNotify(state))
            {
                var change = touched[key];
                var changeType = change.IsNewInstance ? ReadModelChangeType.Added : ReadModelChangeType.Modified;
                notifications.Add(CreateNotification(change.Partition.ToString(), state, ChangeContextFor(changeType, change.LastEvent), schema));
            }
        }
    }

    async ValueTask<bool> AskNotifierWhetherWatched()
    {
        try
        {
            return await _changesetNotifier!.HasSubscribers();
        }
        catch (Exception ex)
        {
            logger.AskingWhetherWatchedFailed(ex, _key);
            return true;
        }
    }

    async ValueTask<ReadModelChangeNotification?> BuildNotificationIfWatched(PendingNotification? pending)
    {
        if (pending is not { } candidate)
        {
            return null;
        }

        if (_watchGate.IsOpen || await AskNotifierWhetherWatched())
        {
            return BuildNotification(candidate);
        }

        logger.SkippingNotificationNobodyWatches(_key);
        return null;
    }

    async Task PreparePage(AppendedEvent[] page, bool hasReplayOwner, bool isReplayDelivery)
    {
        if (page.Length == 0)
        {
            return;
        }

        if (!hasReplayOwner) await EnsurePipeline(isReplayDelivery);

        if (Pipeline is null)
        {
            return;
        }

        try
        {
            await Pipeline.PreparePage(page);
        }
        catch (Exception ex)
        {
            logger.FailedPreparingPage(ex, _key);
        }
    }

    void RecordAffectedParents(IReadOnlyList<Key> parents, AppendedEvent @event)
    {
        _affectedParents ??= [];
        foreach (var parent in parents)
        {
            _affectedParents[parent] = @event;
        }
    }

    void ScheduleAffectedParentNotifications()
    {
        if (_affectedParents is null)
        {
            return;
        }

        var parents = _affectedParents;
        var pipeline = Pipeline;
        var schema = Schema;
        _affectedParents = null;

        // Interleaved one-shot timer: reading and notifying the parents must neither delay the acknowledgement of the events
        // nor hold the turn of this non-reentrant activation while it waits for the pipeline.
        IGrainTimer? timer = null;
        timer = this.RegisterGrainTimer(
            async _ =>
            {
                timer?.Dispose();
                await NotifyAffectedParents(parents, pipeline, schema);
            },
            new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = Timeout.InfiniteTimeSpan, Interleave = true });
    }

    async Task NotifyAffectedParents(Dictionary<Key, AppendedEvent> parents, IProjectionPipeline? pipeline, JsonSchema? schema)
    {
        try
        {
            if (pipeline is null || schema is null)
            {
                return;
            }

            var current = await pipeline.ReadCurrent(parents.Keys);
            var notifications = new List<ReadModelChangeNotification>(current.Count);
            foreach (var (key, state) in current)
            {
                if (CanNotify(state))
                {
                    notifications.Add(CreateNotification(key.ToString(), state, ChangeContextFor(ReadModelChangeType.Modified, parents[key]), schema));
                }
            }

            if (notifications.Count > 0)
            {
                await _changesetNotifier!.NotifyMany(_key.Namespace, notifications);
            }
        }
        catch (Exception ex)
        {
            logger.NotifyingAffectedParentsFailed(ex, _key);
        }
    }

    ReadModelChangeNotification CreateNotification(string partition, IChangeset<AppendedEvent, ExpandoObject> changeset, ExpandoObject state, bool isNewInstance, AppendedEvent lastEvent)
    {
        var changeType = (changeset.HasBeenRemoved(), isNewInstance) switch
        {
            (true, _) => ReadModelChangeType.Removed,
            (false, true) => ReadModelChangeType.Added,
            _ => ReadModelChangeType.Modified
        };
        return CreateNotification(partition, state, ChangeContextFor(changeType, lastEvent), Schema!);
    }

    /// <summary>
    /// Picks the state to publish for the instance a run changed: the document as the sink stores it.
    /// </summary>
    /// <remarks>
    /// Watch releases every published document exactly once, by its recorded lineage. A read model with protected
    /// values therefore publishes the protected document the protection step produced, never the plaintext current
    /// state, which a second release could corrupt. Without that document there is nothing safe to publish, so the
    /// notification is withheld rather than guessed (Cratis/Chronicle#4566).
    /// </remarks>
    ExpandoObject? StateToPublish(ProjectionEventContext context) =>
        Schema?.HasSchemaMetadata() == true ? context.ProtectedState : context.Changeset.CurrentState;

    ReadModelChangeNotification CreateNotification(string partition, ExpandoObject state, ReadModelChangeContext change, JsonSchema schema)
    {
        var model = expandoObjectConverter.ToJsonObject(state, schema);
        if (ReadModelChangeBookkeeping.DeclaresProperty(schema, WellKnownProperties.LastHandledEventSequenceNumber))
        {
            // State read later than the event may already carry a higher number; the bookkeeping value never goes backwards.
            var stored = state.GetLastHandledEventSequenceNumber();
            var sequenceNumber = stored.IsUnavailable ? change.EventSequenceNumber.Value : Math.Max(change.EventSequenceNumber.Value, stored.Value);
            model[WellKnownProperties.LastHandledEventSequenceNumber] = JsonValue.Create(sequenceNumber);
        }

        ReadModelChangeBookkeeping.CopyLegacySubjectLineage(state, model);
        var (subject, subjects) = ReadModelChangeBookkeeping.LineageOf(state);
        return new(partition, model, change with { Subject = subject, Subjects = subjects });
    }

    ReadModelChangeContext ChangeContextFor(ReadModelChangeType changeType, AppendedEvent lastEvent) =>
        new(changeType, lastEvent.Context.SequenceNumber, lastEvent.Context.Occurred, lastEvent.Context.CorrelationId);

    PendingNotification? NotificationForOwnInstance(Key partition, ProjectionEventContext? context, bool isNewInstance, AppendedEvent lastEvent)
    {
        // We don't want to send changesets if the projection is not active.
        // A run that only removes children from every parent changes no instance of its own: the parents are notified
        // with their own state instead, so the removal event's partition never gets an empty model.
        var changeset = context?.Changeset;
        if (!ChangesOwnInstance(changeset) || !CanNotify(changeset!.CurrentState) || StateToPublish(context!) is not { } state)
        {
            return null;
        }

        return new(partition, context!, state, isNewInstance, lastEvent);
    }

    ReadModelChangeNotification BuildNotification(PendingNotification candidate) =>
        CreateNotification(candidate.Partition.ToString(), candidate.Context.Changeset, candidate.State, candidate.IsNewInstance, candidate.LastEvent);

    bool ChangesOwnInstance(IChangeset<AppendedEvent, ExpandoObject>? changeset) =>
        changeset?.HasChanges == true && !ChangesetChildRemovals.OnlyRemovesChildrenFromAll(changeset);

    async Task<ObserverSubscriberResult?> RefreshWhenEventIsNotAccepted(AppendedEvent @event, AppendedEvent? lastSuccessfullyObservedEvent) =>
        Projection?.Accepts(@event.Context.EventType) == false
            ? await RefreshFromStoredDefinition(lastSuccessfullyObservedEvent)
            : null;

    EventType? PinFor(AppendedEvent @event) =>
        Projection?.GenerationDelivery == EventGenerationDelivery.Pinned
            ? Projection.EventTypes.FirstOrDefault(_ => _.Id == @event.Context.EventType.Id)
            : null;

    async Task<ObserverSubscriberResult?> HandleBulkFailuresOf(ProjectionEventContext context, Key partition, IEnumerable<AppendedEvent> events) =>
        context.FailedPartitions.Any()
            ? await HandleBulkFailures(partition, events, context.FailedPartitions)
            : null;

    void TrackAffectedParents(ProjectionEventContext context, AppendedEvent @event)
    {
        if (context.AffectedParentKeys.Count > 0)
        {
            RecordAffectedParents(context.AffectedParentKeys, @event);
        }
    }

    (ObserverSubscriberResult Result, ReadModelChangeNotification? Notification) PipelineUnavailable()
    {
        if (_pipelineBuildFailure is not null)
        {
            return (new(
                ObserverSubscriberState.Failed,
                EventSequenceNumber.Unavailable,
                _pipelineBuildFailure.GetAllMessages(),
                _pipelineBuildFailure.StackTrace ?? string.Empty), null);
        }

        logger.PipelineNotReady(_key);
        return (new(
            ObserverSubscriberState.Failed,
            EventSequenceNumber.Unavailable,
            ["Projection pipeline is not yet ready — will be retried."],
            string.Empty), null);
    }

    bool CanNotify(ExpandoObject state) =>
        _definition.IsActive &&
        ((Projection is not null && ProjectionInitialization.IsChildOnly(Projection)) || !ReadModelInitialization.IsUninitialized(state));

    async Task<(ObserverSubscriberResult Result, ReadModelChangeNotification? Notification)> HandleRun(
        Key partition,
        IEnumerable<AppendedEvent> events,
        Func<PendingNotification?, ValueTask<ReadModelChangeNotification?>> buildNotification,
        (ObserverSubscriberContext Context, Func<bool>? BudgetElapsed, bool HasReplayOwner, LocalProjectionReplays.Owner? OwnerAtStart) delivery)
    {
        // Retry the build on every delivery: a pipeline that failed to build (e.g. from a stale definition)
        // heals as soon as the definition is corrected, without requiring the grain to be reactivated.
        // A definition written after activation is also picked up here.
        if (!delivery.HasReplayOwner) await EnsurePipeline(IsReplayDelivery(delivery.Context.Origin, delivery.Context.ReplayEpoch is not null));

        if (Pipeline is null)
        {
            return PipelineUnavailable();
        }

        // In a live rehearsal production's projection must have handled what the rehearsal saw before an instance is copied from it.
        // A replay copies nothing: it rebuilds every instance from the rehearsal's whole event log.
        if (!delivery.HasReplayOwner && !Pipeline.IsReplaying() &&
            Branches.ProductionCatchUp.WatermarkToWaitFor(_observerKey, events) is { } watermark &&
            !await Branches.ProductionCatchUp.WaitFor(GrainFactory, storage, _observerKey, partition, watermark, TimeProvider.System))
        {
            logger.WaitingForProduction(_key, watermark);
            return (Branches.ProductionCatchUp.NotCaughtUp(events, delivery.Context.Origin, TimeProvider.System), null);
        }

        AppendedEvent? lastSuccessfullyObservedEvent = default;
        ProjectionEventContext? handledContext = null;

        // Jobs flush their own window. A definition refresh can replace the pipeline during a run, so keep every one that wrote.
        List<IProjectionPipeline>? writers = !delivery.HasReplayOwner && delivery.Context.Origin == ObservationOrigin.Live ? [] : null;
        try
        {
            ProjectionEventContext? lastContext = null;
            var isNewInstance = false;

            var staleFailure = delivery.HasReplayOwner ? null : await RefreshWhenEngineHasNewerDefinition();
            if (staleFailure is not null)
            {
                return (staleFailure, null);
            }

            foreach (var @event in UntilBudgetElapsed(events, delivery.BudgetElapsed))
            {
                var sequenceNumber = @event.Context.SequenceNumber;

                // Definition notifications precede the subscription rebind, so a handled type can still arrive
                // in the old pin. Only an unhandled type may be skipped; a generation mismatch must be processed.
                var refreshFailure = delivery.HasReplayOwner ? null : await RefreshWhenEventIsNotAccepted(@event, lastSuccessfullyObservedEvent);
                if (refreshFailure is not null)
                {
                    return (await ConfirmHandledWrites(refreshFailure, partition, events, writers, (handledContext?.FailedPartitions, false)), null);
                }

                var pin = PinFor(@event);
                if (pin is null && Projection?.Accepts(@event.Context.EventType) == false)
                {
                    lastSuccessfullyObservedEvent = @event;
                    logger.SkippedEventNotInProjection(@event.Context.EventType, sequenceNumber, _key);
                    continue;
                }

                // Already-pinned events have been released by the observer. Re-select/release only a mismatch
                // through the current projection's release boundary, which also migrates an unstored generation.
                var eventToHandle = pin is not null && pin != @event.Context.EventType
                    ? await Projection!.ReleaseEvent(pin, @event)
                    : @event;

                // Admission may have happened while a normal delivery was awaiting a refresh or event release.
                if (!delivery.HasReplayOwner && _localReplays.Find(_observerKey) is { IsOpen: true } admitted && !ReferenceEquals(admitted, delivery.OwnerAtStart))
                {
                    var unavailable = ReplayOwnerUnavailable() with { LastSuccessfulObservation = lastSuccessfullyObservedEvent?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable };
                    return (await ConfirmHandledWrites(unavailable, partition, events, writers, (handledContext?.FailedPartitions, false)), null);
                }

                if (writers?.Contains(Pipeline) == false)
                {
                    writers.Add(Pipeline);
                }

                // A replay retry carries its epoch even on the legacy path with no retry origin. The retry of a single
                // partition replay stops at ReplayUpTo. The retry of a whole-observer replay has no limit, so newer events it reads
                // count as replayed too: they park nothing, and the next live event does.
                var isReplayRetry = delivery.Context.ReplayEpoch is not null && !@event.Context.ObservationState.HasFlag(EventObservationState.Replay);
                var projectionPipeline = Pipeline as ProjectionPipeline;
                var pipelineContext = handledContext = (projectionPipeline, delivery.Context) switch
                {
                    ({ } replayRetry, _) when isReplayRetry => await replayRetry.HandleReplayRetry(eventToHandle),
                    ({ } retry, { RetriesFailedPartition: true, RetryPosition: { IsActualValue: true } position }) => await retry.HandleRetry(eventToHandle, position),
                    _ => await Pipeline.Handle(eventToHandle)
                };
                if (pipelineContext.RefusedBy is { } storedPosition)
                {
                    var refusal = ObserverSubscriberResult.Failed(
                        lastSuccessfullyObservedEvent?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable,
                        ObserverSubscriberResult.RefusedRetryReason) with { RefusedRetry = (sequenceNumber, storedPosition) };
                    var confirmed = await ConfirmHandledWrites(refusal, partition, events, writers, (pipelineContext.FailedPartitions, false));
                    return (confirmed.FailedPartition is null ? confirmed : confirmed with { RefusedRetry = null }, null);
                }

                if (!pipelineContext.IsSuperseded)
                {
                    lastContext = pipelineContext;
                }

                TrackAffectedParents(pipelineContext, @event);

                // Accumulate across the batch: a single OnNext delivers all events for one partition
                // (e.g. AppendMany, or an observer draining a backlog on catch-up). If the instance was
                // created by any event in the batch, the net change is an Add even when a later event in
                // the same batch updates it — so OR rather than overwrite, else the create is misreported
                // as Modified. HasBeenRemoved() on the final changeset still takes precedence below.
                isNewInstance |= pipelineContext.IsNewInstance;

                // Check if there are any failed partitions from bulk operations
                var bulkFailure = await HandleBulkFailuresOf(pipelineContext, partition, events);
                if (bulkFailure is not null)
                {
                    return (await ConfirmHandledWrites(bulkFailure, partition, events, writers, (handledContext?.FailedPartitions, false)), null);
                }

                lastSuccessfullyObservedEvent = @event;
                logger.SuccessfullyHandledEvent(sequenceNumber, _key);
            }

            return (ObserverSubscriberResult.Ok(lastSuccessfullyObservedEvent!.Context.SequenceNumber),
                await BuildRunNotification(partition, lastContext, isNewInstance, lastSuccessfullyObservedEvent!, buildNotification));
        }
        catch (Exception ex)
        {
            var interrupted = ex as ProjectionHandlingException;
            var cause = interrupted?.Cause ?? ex;
            logger.ErrorHandling(cause, _key, lastSuccessfullyObservedEvent?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable);
            var failure = new ObserverSubscriberResult(
                ObserverSubscriberState.Failed,
                lastSuccessfullyObservedEvent?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable,
                cause.GetAllMessages(),
                cause.StackTrace ?? string.Empty);
            var collected = interrupted is null ? (handledContext?.FailedPartitions, false) : (interrupted.FailedPartitions, true);
            return (await ConfirmHandledWrites(failure, partition, events, writers, collected), null);
        }
    }

    async ValueTask<ReadModelChangeNotification?> BuildRunNotification(
        Key partition,
        ProjectionEventContext? context,
        bool isNewInstance,
        AppendedEvent lastEvent,
        Func<PendingNotification?, ValueTask<ReadModelChangeNotification?>> buildNotification)
    {
        try
        {
            return await buildNotification(NotificationForOwnInstance(partition, context, isNewInstance, lastEvent));
        }
        catch (Exception ex)
        {
            // The events are handled, so only the notification is lost.
            logger.NotificationFailed(ex, _key);
            return null;
        }
    }

    /// <summary>
    /// Settles failures collected before handling threw and flushes a failed live run's writes to confirm its progress.
    /// </summary>
    /// <param name="result">The failure the run ended with.</param>
    /// <param name="partition">The partition of the run.</param>
    /// <param name="events">The events of the run.</param>
    /// <param name="writers">The pipelines that made the writes, or null when the caller flushes them itself.</param>
    /// <param name="collected">Failed writes from the throwing event, or from the last returned context whose other partitions have already been reported.</param>
    /// <returns>The failure to report.</returns>
    async Task<ObserverSubscriberResult> ConfirmHandledWrites(
        ObserverSubscriberResult result,
        Key partition,
        IEnumerable<AppendedEvent> events,
        List<IProjectionPipeline>? writers,
        (IEnumerable<SinkFailedPartition>? Failures, bool Interrupted) collected)
    {
        var interruptedWrites = collected.Interrupted ? collected.Failures : null;
        var shouldFlush = writers is { Count: > 0 } && result.HandledAnyEvents;
        if (!shouldFlush && interruptedWrites is null)
        {
            return result;
        }

        if (interruptedWrites is not null)
        {
            // These were drained by the throwing event, not by the previous event or by the flush below.
            await ReportOtherPartitionFailures(partition, interruptedWrites, continueOnFailure: true);
        }

        var failedWrites = collected.Failures?.Where(_ => Equals(_.EventSourceId.Value, partition.Value)).ToList() ?? [];
        var isUnknown = false;
        ObserverSubscriberResult? writeFailure;
        try
        {
            if (shouldFlush)
            {
                foreach (var writer in writers!)
                {
                    failedWrites.AddRange((await writer.FlushBulk()).FailedPartitions);
                }
            }

            writeFailure = await HandleBulkFailures(partition, events, failedWrites);
        }
        catch (Exception ex)
        {
            logger.ConfirmingHandledWritesFailed(ex, _key);
            isUnknown = true;
            writeFailure = interruptedWrites is null ? null : OwnBulkFailure(partition, events, interruptedWrites.Where(_ => Equals(_.EventSourceId.Value, partition.Value)));
        }

        if (writeFailure is not null)
        {
            result = MergeWriteFailure(result, writeFailure, collected.Interrupted);
        }

        var ownFailedWrites = failedWrites.Where(_ => Equals(_.EventSourceId.Value, partition.Value)).ToArray();

        if (!isUnknown && !ownFailedWrites.Any(_ => _.OutcomeUnknown))
        {
            return result;
        }

        // Any write of the run can be lost, so the retry starts at its first event, or at an earlier failed write.
        var firstEvent = events.First().Context.SequenceNumber;
        var earliest = ownFailedWrites.MinBy(_ => _.EventSequenceNumber.Value)?.EventSequenceNumber;
        return result with
        {
            LastSuccessfulObservation = EventSequenceNumber.Unavailable,
            FailedPartition = partition,
            FailedAt = earliest is not null && earliest < firstEvent ? earliest : EventSequenceNumber.Unavailable
        };
    }

    async Task<ObserverSubscriberResult?> HandleBulkFailures(Key partition, IEnumerable<AppendedEvent> events, IEnumerable<SinkFailedPartition> failedPartitions)
    {
        await ReportOtherPartitionFailures(partition, failedPartitions);
        return OwnBulkFailure(partition, events, failedPartitions.Where(_ => Equals(_.EventSourceId.Value, partition.Value)));
    }

    async Task ReportOtherPartitionFailures(Key partition, IEnumerable<SinkFailedPartition> failedPartitions, bool continueOnFailure = false)
    {
        IObserver? observer = null;

        // Observer partitions are event source values, not projection keys with array indexers.
        foreach (var failures in failedPartitions.Where(_ => !Equals(_.EventSourceId.Value, partition.Value)).GroupBy(_ => _.EventSourceId.Value))
        {
            var earliest = failures.MinBy(_ => _.EventSequenceNumber.Value)!;
            var failedPartition = earliest with
            {
                EventSourceId = new Key(failures.Key, ArrayIndexers.NoIndexers),
                OutcomeUnknown = failures.Any(_ => _.OutcomeUnknown)
            };
            try
            {
                observer ??= GrainFactory.GetGrain<IObserver>(new ObserverKey(_key.ObserverId, _key.EventStore, _key.Namespace, _key.EventSequenceId));
                await observer.PartitionFailed(
                    failedPartition.EventSourceId,
                    failedPartition.EventSequenceNumber,
                    [ProjectionBulkFailures.MessageFor(failedPartition)],
                    string.Empty,
                    FailureKind.Handling);
            }
            catch (Exception ex) when (continueOnFailure)
            {
                logger.ReportingCollectedFailureFailed(ex, _key, failedPartition.EventSequenceNumber);
            }
        }
    }

    async Task EnsurePipeline(bool isReplayDelivery)
    {
        if (Pipeline is not null)
        {
            FollowCurrentBinding();

            // Registration evicts the old binding as well as publishing the announcement. Neither signal alone
            // should move an ownerless replay off a held pipeline. A changed projection fingerprint still refreshes it.
            if (isReplayDelivery) return;

            if (_binding?.WasInvalidated?.Invoke() == true)
            {
                await HandlePipeline();
            }
            else
            {
                await FollowAnnouncedReadModel();
            }

            return;
        }

        if (_definition.ReadModel is null)
        {
            // SetDefinition awaits subscriber notifications, so read storage rather than calling that grain.
            var definitions = storage.GetEventStore(_key.EventStore).Projections;
            if (await definitions.Has(_key.ObserverId))
            {
                _definition = await definitions.Get(_key.ObserverId);
            }
        }

        await HandlePipeline();
    }

    /// <summary>
    /// Rebuilds the pipeline when this server was told that the read model's definition is another than the one the pipeline was
    /// built from. Compared once per announcement; a failed rebuild leaves no pipeline, so the next delivery builds it again.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The projection's own definition is unchanged in this case, so its fingerprint does not show it. That the pipeline manager
    /// binds no pipeline does not show it either: the idle sweep releases bindings of pipelines that are still right.
    /// </remarks>
    async Task FollowAnnouncedReadModel()
    {
        if (announcedReadModels is null || !announcedReadModels.TryGet(_key.EventStore, _definition.ReadModel, out var announcement, out var definition)) return;
        if (announcement == _comparedAnnouncement) return;

        if (ReadModels.ReadModelDefinitions.AreEqual(_binding?.ReadModel, definition))
        {
            _comparedAnnouncement = announcement;
            return;
        }

        await HandlePipeline();
    }

    async Task<ObserverSubscriberResult?> RefreshWhenEngineHasNewerDefinition()
    {
        // The definition notification from the Projection grain is best effort (the grain may have been
        // deactivated or re-placed, losing its registrations). The engine on this silo is registered with a
        // changed definition before any replay starts, so its fingerprint is the cheap, authoritative signal.
        // Definition metadata survives LRU eviction of the compiled graph.
        if (!engineProjectionsManager.TryGetDefinitionFingerprint(_key.EventStore, _key.ObserverId, out var fingerprint) ||
            fingerprint == Projection?.DefinitionFingerprint)
        {
            return null;
        }

        logger.RefreshingStalePipeline(_key);
        var latest = await engineProjectionsManager.GetCurrent(_key.EventStore, _key.Namespace, _key.ObserverId);
        return latest is null
            ? DefinitionGone(null)
            : await RefreshFromStoredDefinition(null);
    }

    async Task<ObserverSubscriberResult?> RefreshFromStoredDefinition(AppendedEvent? lastSuccessfullyObservedEvent)
    {
        // SetDefinition waits for this subscriber's notification. Calling that grain here
        // could deadlock, so re-check shared storage directly.
        var definitions = storage.GetEventStore(_key.EventStore).Projections;
        if (!await definitions.Has(_key.ObserverId))
        {
            return DefinitionGone(lastSuccessfullyObservedEvent);
        }

        var current = await definitions.Get(_key.ObserverId);
        if (ProjectionFactory.DefinitionFingerprintFor(_definition) == ProjectionFactory.DefinitionFingerprintFor(current))
        {
            return null;
        }

        _definition = current;
        projectionPipelineManager.EvictFor(_key.EventStore, _key.Namespace, _key.ObserverId);
        await HandlePipeline();
        return Pipeline is null
            ? new(
                ObserverSubscriberState.Failed,
                lastSuccessfullyObservedEvent?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable,
                _pipelineBuildFailure?.GetAllMessages() ?? ["Projection pipeline is not yet ready — will be retried."],
                _pipelineBuildFailure?.StackTrace ?? string.Empty)
            : null;
    }

    ObserverSubscriberResult DefinitionGone(AppendedEvent? lastSuccessfullyObservedEvent)
    {
        logger.PipelineNotReady(_key);
        return new(
            ObserverSubscriberState.Failed,
            lastSuccessfullyObservedEvent?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable,
            ["Projection definition no longer exists."],
            string.Empty);
    }

    /// <summary>
    /// Switches to the pipeline the manager currently binds for this projection, when it is not the one held.
    /// </summary>
    /// <remarks>
    /// The idle sweep can release the binding of a pipeline this subscriber still holds. A replay that starts afterwards
    /// binds a new pipeline, and delivery must go to that pipeline: the held one would report that it is not replaying,
    /// so a rehearsal replay would wait for production. With no current binding the held pipeline stays in use, and a
    /// binding built from another definition is left to the definition refresh.
    /// </remarks>
    void FollowCurrentBinding()
    {
        if (Projection is not { } projection ||
            !projectionPipelineManager.TryGetCurrent(_key.EventStore, _key.Namespace, projection.Identifier, out var binding) ||
            ReferenceEquals(binding.Pipeline, Pipeline) ||
            binding.Fingerprint != _binding?.Fingerprint ||
            !MatchesRegistration(binding.Projection, _comparedAnnouncement) ||
            !MatchesExpectedReadModel(binding))
        {
            return;
        }

        Pipeline?.ClearPreparedPage();
        _binding = binding;
    }

    async Task HandlePipeline()
    {
        if (_definition.ReadModel is null)
        {
            return;
        }

        // A build failure must not fault the grain: throwing from OnActivateAsync would fail the activation
        // itself and every partition would report the activation error over and over. Containing the failure
        // here keeps the grain alive, lets OnNext report the actual cause on the failed partition, and lets a
        // later definition change (or the retry in OnNext) rebuild the pipeline without a reactivation.
        Pipeline?.ClearPreparedPage();
        try
        {
            if (_definition.UsesUnsupportedEventSequence()) throw new InvalidOperationException("Projection does not accept the system event sequence.");

            // Noted before the definition is read, so only a later announcement can show that what was read is out of date. A difference
            // from this one does not: a server of an earlier release changes a read model without announcing it.
            var announcement = LatestAnnouncement();
            var readModel = await GrainFactory.GetGrain<IReadModel>(new ReadModelGrainKey(_definition.ReadModel, _key.EventStore)).GetDefinition();
            var projection = await projectionFactory.Create(_key.EventStore, _key.Namespace, _definition, readModel);
            var binding = await projectionPipelineManager.GetBindingFor(_key.EventStore, _key.Namespace, projection, () => MatchesRegistration(projection, announcement));
            if (!MatchesRegistration(binding.Projection, announcement)) throw new ProjectionPipelineAcquisitionSuperseded();
            _binding = binding;
            _comparedAnnouncement = announcement;
            _pipelineBuildFailure = null;
        }
        catch (Exception exception)
        {
            _binding = null;
            _comparedAnnouncement = 0;
            _pipelineBuildFailure = exception;
            logger.FailedBuildingPipeline(exception, _key);
        }
    }

    bool MatchesExpectedReadModel(ProjectionPipelineBinding binding)
    {
        var expected = _binding?.ReadModel;
        if (announcedReadModels is not null &&
            announcedReadModels.TryGet(_key.EventStore, _definition.ReadModel, out var announcement, out var announced) &&
            announcement != _comparedAnnouncement)
        {
            expected = announced;
        }

        return expected is not null && ReadModels.ReadModelDefinitions.AreEqual(binding.ReadModel, expected);
    }

    long LatestAnnouncement() =>
        announcedReadModels is not null && announcedReadModels.TryGet(_key.EventStore, _definition.ReadModel, out var announcement, out _) ? announcement : 0;

    /// <summary>
    /// Checks that a projection was compiled from the registered definition, and from a read model no later announcement has replaced.
    /// </summary>
    /// <param name="projection">The compiled projection.</param>
    /// <param name="followed">The announcement its read model was read after.</param>
    /// <returns>True if the projection is current; false if it is not.</returns>
    bool MatchesRegistration(EngineProjection projection, long followed) =>
        (!engineProjectionsManager.TryGetDefinitionFingerprint(_key.EventStore, _key.ObserverId, out var fingerprint) ||
            fingerprint == projection.DefinitionFingerprint) &&
        (announcedReadModels is null ||
            !announcedReadModels.TryGet(_key.EventStore, _definition.ReadModel, out var announcement, out var announced) ||
            announcement == followed ||
            ReadModels.ReadModelDefinitions.AreEqual(projection.ReadModel, announced));

    readonly record struct PendingNotification(Key Partition, ProjectionEventContext Context, ExpandoObject State, bool IsNewInstance, AppendedEvent LastEvent);

    readonly record struct PageChange(Key Partition, bool IsNewInstance, AppendedEvent LastEvent);
}
