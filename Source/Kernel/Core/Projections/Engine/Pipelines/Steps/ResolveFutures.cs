// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Represents an implementation of <see cref="ICanPerformProjectionPipelineStep"/> that resolves pending futures.
/// </summary>
public class ResolveFutures : ICanPerformProjectionPipelineStep
{
    readonly HashSet<ProjectionFutureId> _failedFutures = [];
    readonly IProjectionFuturesStore _projectionFutures;
    readonly ProjectionFuturesTracker _futuresTracker;
    readonly ITypeFormats _typeFormats;
    readonly IObjectComparer _objectComparer;
    readonly ICanProtectFutureChangesets _futureChangesetProtection;
    readonly ILogger<ResolveFutures> _logger;
    readonly IEventSequenceStorage _eventSequenceStorage;
    readonly ISink _sink;
    readonly ProjectionFuturesMetrics? _metrics;
    readonly ProjectionFuturesKey? _metricsKey;
    ProjectionFuturesParking? _parking;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResolveFutures"/> class.
    /// </summary>
    /// <param name="projectionFutures"><see cref="IProjectionFutures"/> for managing futures.</param>
    /// <param name="futuresTracker"><see cref="ProjectionFuturesTracker"/> shared with the <see cref="StoreFutures"/> step.</param>
    /// <param name="typeFormats"><see cref="ITypeFormats"/> for resolving actual CLR types for schemas.</param>
    /// <param name="objectComparer"><see cref="IObjectComparer"/> for creating changesets when resolving futures.</param>
    /// <param name="futureChangesetProtection">Protection for resolved future changesets.</param>
    /// <param name="logger"><see cref="ILogger"/> for logging.</param>
    /// <param name="eventSequenceStorage"><see cref="IEventSequenceStorage"/> for retrying deferred keys.</param>
    /// <param name="sink"><see cref="ISink"/> for retrying deferred keys.</param>
    public ResolveFutures(
        IProjectionFutures projectionFutures,
        ProjectionFuturesTracker futuresTracker,
        ITypeFormats typeFormats,
        IObjectComparer objectComparer,
        ICanProtectFutureChangesets futureChangesetProtection,
        ILogger<ResolveFutures> logger,
        IEventSequenceStorage eventSequenceStorage,
        ISink sink)
        : this(futuresTracker, new ProjectionFuturesStore(projectionFutures), typeFormats, objectComparer, futureChangesetProtection, logger, eventSequenceStorage, sink)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ResolveFutures"/> class.
    /// </summary>
    /// <param name="futuresTracker"><see cref="ProjectionFuturesTracker"/> shared with the <see cref="StoreFutures"/> step.</param>
    /// <param name="futuresStore"><see cref="IProjectionFuturesStore"/> for managing futures.</param>
    /// <param name="typeFormats"><see cref="ITypeFormats"/> for resolving actual CLR types for schemas.</param>
    /// <param name="objectComparer"><see cref="IObjectComparer"/> for creating changesets when resolving futures.</param>
    /// <param name="futureChangesetProtection">Protection for resolved future changesets.</param>
    /// <param name="logger"><see cref="ILogger"/> for logging.</param>
    /// <param name="eventSequenceStorage"><see cref="IEventSequenceStorage"/> for retrying deferred keys.</param>
    /// <param name="sink"><see cref="ISink"/> for retrying deferred keys.</param>
    /// <param name="metrics">The futures metrics recorder for persisted futures.</param>
    /// <param name="metricsKey">The identity of the persisted futures store.</param>
    internal ResolveFutures(
        ProjectionFuturesTracker futuresTracker,
        IProjectionFuturesStore futuresStore,
        ITypeFormats typeFormats,
        IObjectComparer objectComparer,
        ICanProtectFutureChangesets futureChangesetProtection,
        ILogger<ResolveFutures> logger,
        IEventSequenceStorage eventSequenceStorage,
        ISink sink,
        ProjectionFuturesMetrics? metrics = null,
        ProjectionFuturesKey? metricsKey = null)
    {
        _projectionFutures = futuresStore;
        _futuresTracker = futuresTracker;
        _typeFormats = typeFormats;
        _objectComparer = objectComparer;
        _futureChangesetProtection = futureChangesetProtection;
        _logger = logger;
        _eventSequenceStorage = eventSequenceStorage;
        _sink = sink;
        _metrics = metrics;
        _metricsKey = metricsKey;
    }

    /// <summary>Gets the release observations used to gate parking.</summary>
    internal IClusterReleases? ClusterReleases { get; init; }

    /// <summary>Gets the parking settings, or null when futures are never parked.</summary>
    internal Configuration.ProjectionFutures? Parking { get; init; }

    ProjectionFuturesParking ParkedFutures =>
        LazyInitializer.EnsureInitialized(ref _parking, () => new(_projectionFutures, _futuresTracker, _logger, ClusterReleases, Parking));

    /// <inheritdoc/>
    /// <remarks>
    /// Deferred children use the key and state materialized by the releasing parent event, including that event.
    /// History-based retries use the same inclusive release boundary (see <see cref="ParentKeyResolutionScope"/>).
    /// Ordinary resolution remains strictly before the child; later replay-page events cannot reroute a release.
    /// </remarks>
    public async ValueTask<ProjectionEventContext> Perform(IProjection projection, ProjectionEventContext context)
    {
        _futuresTracker.View.DropExpiredAttempts(_futuresTracker.Now);

        // If this event was deferred or key is permanently unresolvable, don't try to resolve futures.
        // Nothing having been stored since resolution last drained the futures store also skips the grain call.
        if (context.IsDeferred || context.IsUnresolvable)
        {
            return context;
        }

        await ParkedFutures.ThrowIfParkedBesideRevisionChecks(projection);
        if (!_futuresTracker.HasPending && !await HasReadmittedFutures(projection))
        {
            return context;
        }

        // Attempt to resolve any pending futures now that we've processed a new event
        using var logScope = _logger.BeginFuturesScope(context.Event.Context, projection.Identifier);
        var futures = (await ReadFutures()).Futures;

        _failedFutures.IntersectWith(futures.Select(future => future.Id));
        if (futures.Count == 0)
        {
            _futuresTracker.HasPending = false;
            ParkedFutures.NonePending();
            return context;
        }

        if (projection.SupportsFencedGlobalWrites)
        {
            throw new FencedWriteNotSupportedException($"projection '{projection.Identifier}' has persisted futures; clear them before it can be written with revision checks");
        }

        _logger.FoundPendingFutures(futures.Count, projection.Identifier);
        using var resolutionScope = ParentKeyResolutionScope.ForStoredFuturesPass(context.Event.Context.SequenceNumber);

        var (lastPass, latestResolvedEvent) = await ResolveUntilStable(projection, context);

        // Queued writes remain persisted too, so a failed save keeps the tracker pending.
        _futuresTracker.HasPending = lastPass.View.Futures.Count > 0;

        // Only now is it known that no other future creates the parent.
        await ParkedFutures.Report(projection, context, lastPass);

        return context with { Event = latestResolvedEvent };
    }

    /// <summary>
    /// Provides a resolved future's event to every ancestor of the projection it belongs to, root first.
    /// </summary>
    /// <param name="childProjection">The projection the future belongs to.</param>
    /// <param name="context">The <see cref="ProjectionEventContext"/> for the resolved future.</param>
    /// <remarks>
    /// Top-down handling runs an ancestor's mappings for its descendants' events on the way to the child. Deferring the
    /// event discarded that changeset, so without this a child event arriving before its parent would leave the
    /// ancestors' every-event mappings unapplied, and the read model would differ from one built in replay order.
    /// </remarks>
    static void ProvideToAncestors(IProjection childProjection, ProjectionEventContext context)
    {
        var ancestors = new List<IProjection>();
        for (var current = childProjection.Parent; current is not null; current = current.ChildrenPropertyPath.IsRoot ? null : current.Parent)
        {
            ancestors.Insert(0, current);
        }

        foreach (var ancestor in ancestors)
        {
            ancestor.OnDescendantEvent(context with { OperationType = ancestor.GetOperationTypeFor(context.Event.Context.EventType) });
        }
    }

    /// <summary>Gets why a future can never be resolved, when the failure says so.</summary>
    /// <param name="exception">The failure.</param>
    /// <returns>The reason, or null for any other failure. A read that failed says nothing about the future.</returns>
    static ParkReason? ReasonFor(Exception exception) => exception switch
    {
        MissingEventForProjectionFuture or ProjectionFutureEventMismatch => ParkReason.EventNotFound,
        MissingRoutingInputsForProjectionFuture => ParkReason.RoutingInputsNotFound,
        _ => null
    };

    static bool IsFromAnotherSequence(ProjectionFuturesView view, IProjection projection, ProjectionFuture future)
    {
        if (future.EventSequenceId is { } sequence)
        {
            return sequence != projection.EventSequenceId;
        }

        // The sequence of a reference is never guessed. A copy is compared with the stored event when its parent is found.
        return future.IsReference || view.IsFromAnotherSequence(future, projection.EventSequenceId);
    }

    static bool IsParentEvent(IProjection projection, EventTypeId eventType)
    {
        var parent = projection.Parent;
        while (parent is not null)
        {
            // A parent's EventTypes include those of all its children; only its own event types can create it.
            if (parent.OwnEventTypes.Any(type => type.Id == eventType))
            {
                return true;
            }
            parent = parent.HasParent ? parent.Parent : null;
        }
        return false;
    }

    static IProjection? FindChildProjectionByPath(IProjection projection, PropertyPath childPath)
    {
        // Check if this projection's ChildrenPropertyPath matches the target path
        if (projection.ChildrenPropertyPath.Path == childPath.Path)
        {
            return projection;
        }

        // Recursively search through child projections
        foreach (var child in projection.ChildProjections)
        {
            var found = FindChildProjectionByPath(child, childPath);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    static object? GetChildKey(ProjectionFuture future)
    {
        // Extract the child key from content: EventSourceId might be the parent when using a context key.
        // Fall back to EventSourceId only for a missing simple property (not a nested path).
        var childKey = future.IdentifiedByProperty.GetValue(future.Event.Content, ArrayIndexers.NoIndexers);
        var isSimpleProperty = !future.IdentifiedByProperty.Path.Contains('.') && !future.IdentifiedByProperty.Path.Contains('[');
        if (childKey is null && isSimpleProperty)
        {
            childKey = future.Event.Context.EventSourceId;
        }
        return childKey;
    }

    static ProjectionFuture WithClonedContent(ProjectionFuture future) =>
        future with { Event = Detached(future.Event) };

    static AppendedEvent Detached(AppendedEvent @event) => @event with
    {
        Content = @event.Content.Clone(),
        Context = @event.Context with
        {
            Causation = [.. @event.Context.Causation.Select(causation => causation with { Properties = new Dictionary<string, string>(causation.Properties) })],
            Tags = [.. @event.Context.Tags]
        }
    };

    static ProjectionEventContext WithFreshKeyMemo(ProjectionEventContext futureContext, ProjectionEventContext context, FutureTarget target, ResolvedParent resolvedParent)
    {
        var future = target.Future;
        var (_, retriedKey, childKey) = resolvedParent;
        if (retriedKey is null)
        {
            return futureContext;
        }

        // A different event needs a fresh key memo, not the releasing parent's cached results.
        var fresh = new ProjectionEventContext(
            futureContext.Key,
            future.Event,
            futureContext.Changeset,
            futureContext.OperationType,
            context.NeedsInitialState,
            retriedKey.JoinKey ?? childKey ?? futureContext.Key.Value)
        {
            GenerationDelivery = context.GenerationDelivery,
            IsNewInstance = context.IsNewInstance
        };
        fresh.MemoizeResolvedKey(target.ChildProjection.GetKeyResolverFor(future.Event.Context.EventType), retriedKey with { Key = futureContext.Key });
        return fresh;
    }

    static ResolvedKey? MatchingRetriedKey(ProjectionEventContext context, FutureTarget target, KeyResolverResult result)
    {
        if (result is not ResolvedKey resolved || !KeyValueEquality.AreEqual(resolved.Key.Value, context.Key.Value))
        {
            return null;
        }

        var indexers = resolved.Key.ArrayIndexers.All.ToArray();
        return IsLeafOfFuture(indexers, target.Future) && MatchesParentChain(context, target, resolved, indexers) ? resolved : null;
    }

    static bool IsLeafOfFuture(ArrayIndexer[] indexers, ProjectionFuture future)
    {
        if (indexers.Length == 0)
        {
            return false;
        }

        var leaf = indexers[^1];
        return leaf.ArrayProperty == future.ChildPath && leaf.IdentifierProperty == future.IdentifiedByProperty;
    }

    static bool MatchesParentChain(ProjectionEventContext context, FutureTarget target, ResolvedKey resolved, ArrayIndexer[] indexers)
    {
        var (_, childProjection, future) = target;
        var parentKey = future.ParentPath.IsRoot ? resolved.Key.Value : indexers.LastOrDefault(indexer => indexer.ArrayProperty == future.ParentPath)?.Identifier;
        if (parentKey is null)
        {
            return false;
        }

        if (!FutureParentSearch.TryFindParentWithIndexers(ParentSearch.For(childProjection, context, future, parentKey), out var parentIndexers))
        {
            return false;
        }

        // A matching leaf alone is insufficient when the resolver selected a different ancestor chain.
        var expectedParents = indexers.SkipLast(1).ToArray();
        return parentIndexers.Count == expectedParents.Length && parentIndexers.Zip(expectedParents).All(pair => IsSameIndexer(pair.First, pair.Second));
    }

    static bool IsSameIndexer(ArrayIndexer actual, ArrayIndexer expected) =>
        IsSamePosition(actual, expected) && KeyValueEquality.AreEqual(actual.Identifier, expected.Identifier);

    static bool IsSamePosition(ArrayIndexer actual, ArrayIndexer expected) =>
        actual.ArrayProperty == expected.ArrayProperty && actual.IdentifierProperty == expected.IdentifierProperty;

    /// <summary>
    /// Keeps trying to resolve futures until no more can be resolved. This handles the case where resolving
    /// one future creates the parent data needed by another future.
    /// </summary>
    /// <param name="projection">The root projection.</param>
    /// <param name="context">The current <see cref="ProjectionEventContext"/>.</param>
    /// <returns>The last pass, which resolved nothing more, and the latest resolved event.</returns>
    async Task<(FuturesPass LastPass, AppendedEvent LatestResolvedEvent)> ResolveUntilStable(IProjection projection, ProjectionEventContext context)
    {
        bool resolvedAny;
        var latestResolvedEvent = context.Event;
        var resolutionContext = context;
        var queuedFutures = new HashSet<ProjectionFutureId>();
        var hydrator = new ProjectionFutureHydrator(_eventSequenceStorage);
        var copies = new ProjectionFutureCopies(_eventSequenceStorage);
        FuturesPass pass;
        do
        {
            resolvedAny = false;
            pass = new FuturesPass(await ReadFutures(), hydrator, copies, queuedFutures);

            foreach (var future in pass.View.Futures.Where(future => !queuedFutures.Contains(future.Id)).OrderBy(future => future.Event.Context.SequenceNumber))
            {
                var queuedBefore = queuedFutures.Count;
                var resolved = await TryResolveFuture(projection, pass, resolutionContext, future);
                if (resolved is null)
                {
                    resolvedAny |= queuedFutures.Count != queuedBefore;
                    continue;
                }

                // Keep the main changeset separate for saving, but let the next future see all
                // successful changes queued so far, including children introduced in this turn.
                if (context.PendingFutureSaves.LastOrDefault() is { } pendingSave)
                {
                    resolutionContext = context with { Changeset = pendingSave.Changeset };
                }

                resolvedAny = true;
                if (future.Event.Context.SequenceNumber > latestResolvedEvent.Context.SequenceNumber)
                {
                    latestResolvedEvent = Detached(resolved);
                }
            }
        }
        while (resolvedAny);

        return (pass, latestResolvedEvent);
    }

    async Task<bool> HasReadmittedFutures(IProjection projection)
    {
        if (!ParkedFutures.ShouldReadAgain())
        {
            return false;
        }

        try
        {
            if ((await ReadFutures()).Futures.Count == 0)
            {
                return false;
            }

            _futuresTracker.HasPending = true;
            return true;
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Nothing is known to wait for this event, so it must not fail because of the check. The full read failed as well,
            // so this does not show that the change-stamped read is missing.
            _futuresTracker.StampUnsupported = false;
            _logger.FailedCheckingForReadmittedFutures(projection.Identifier, exception.GetType().Name);
            return false;
        }
    }

    async Task<ProjectionFuturesView> ReadFutures()
    {
        if (_metricsKey is { } key && _metrics is not null)
        {
            _metrics.ListRead(key);
        }

        var view = _futuresTracker.View;
        IEnumerable<ProjectionFuture>? transferred;
        if (_futuresTracker.StampUnsupported)
        {
            transferred = await _projectionFutures.GetFutures();
            view = _futuresTracker.Update(null, transferred);
        }
        else
        {
            ProjectionFuturesSnapshot snapshot;
            try
            {
                snapshot = await _projectionFutures.GetFuturesIfChanged(view.Stamp);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // An activation on an older silo does not have the change-stamped read; the full read always works.
                _futuresTracker.StampUnsupported = true;
                _logger.ChangeStampedReadUnsupported(exception.GetType().Name);
                return await ReadFutures();
            }

            transferred = snapshot.Futures;
            if (transferred is not null)
            {
                view = _futuresTracker.Update(snapshot.Stamp, transferred);
            }
        }

        if (_metricsKey is { } observedKey && _metrics is not null)
        {
            _metrics.ObservePending(observedKey, view.Futures, fromRead: true, transferred is null ? 0 : view.Futures.Count);
        }

        return view;
    }

    async Task<AppendedEvent?> TryResolveFuture(
        IProjection projection,
        FuturesPass pass,
        ProjectionEventContext context,
        ProjectionFuture future)
    {
        var view = pass.View;
        if (!future.IsReference)
        {
            // A stored future holds the event as read back from storage, not as the projection received it.
            if (!view.Converted.TryGetValue(future.Id, out var converted))
            {
                converted = projection.ForProjection(future.Event);
                view.Converted[future.Id] = converted;
            }

            future = future with { Event = converted };
        }

        DateTimeOffset? readAt = null;
        IProjection? childProjection = null;
        try
        {
            childProjection = FindChildProjectionByPath(projection, future.ChildPath);
            if (childProjection is null)
            {
                LogFailure(new InvalidOperationException(), future);
                pass.NotResolved[future.Id] = ParkReason.ChildPathNotFound;
                return null;
            }

            // The same sequence number is another event in another sequence.
            if (IsFromAnotherSequence(view, projection, future))
            {
                LogFailure(new ProjectionFutureFromAnotherEventSequence(future.Id), future);
                pass.NotResolved[future.Id] = ParkReason.EventSequenceChanged;
                return null;
            }

            var target = new FutureTarget(projection, childProjection, future);
            if (IsKnownToWait(view, context, target))
            {
                return null;
            }

            if (!future.IsReference)
            {
                return await TryApplyFuture(pass, context, target);
            }

            readAt = _futuresTracker.Now;
            var released = await pass.Hydrator.Read(projection, future);
            if (released is null)
            {
                await RemoveGoneFuture(pass, future);
                return null;
            }

            var hydrated = future with { Event = projection.ForProjection(released) };
            return await TryApplyReference(pass, context, target with { Future = hydrated }, readAt.Value);
        }
        catch (Exception ex) when (!future.IsReference || ex is not OperationCanceledException)
        {
            if (pass.Copies.HasRead(future))
            {
                readAt = _futuresTracker.Now;
            }

            if (readAt is { } failedReadAt)
            {
                if (IsParentEvent(childProjection!, context.EventType.Id))
                {
                    // This event may have created the parent, so the next event tries again.
                    view.DropAttempts(future.Event.Context.SequenceNumber);
                }
                else
                {
                    view.Hold(future, new(null, failedReadAt));
                }
            }

            if (ReasonFor(ex) is { } reason)
            {
                pass.NotResolved[future.Id] = reason;
            }

            LogFailure(ex, future);
            return null;
        }
    }

    /// <summary>
    /// Checks whether an attempt to resolve a future could only leave it waiting, without reading its event.
    /// </summary>
    /// <param name="view">The view holding the earlier attempts.</param>
    /// <param name="context">The <see cref="ProjectionEventContext"/> of the event being processed.</param>
    /// <param name="target">The future to check.</param>
    /// <returns>True when the event cannot create the parent, and the parent is absent or the last attempt failed; otherwise false.</returns>
    /// <remarks>
    /// A failed attempt is made again when an event can create the parent, or when the held attempt expires.
    /// The held attempt only decides that nothing can happen. Anything that is applied or removed is decided by reading the event again.
    /// </remarks>
    bool IsKnownToWait(ProjectionFuturesView view, ProjectionEventContext context, FutureTarget target)
    {
        var (projection, childProjection, future) = target;
        if (IsParentEvent(childProjection, context.EventType.Id) || view.AttemptFor(future) is not { } held)
        {
            return false;
        }

        if (held.ParentKey is null)
        {
            return true;
        }

        var parentKey = ConvertParentKey(projection, future with { ParentKey = held.ParentKey });
        return !FutureParentSearch.TryFindParentWithIndexers(ParentSearch.For(childProjection, context, future, parentKey), out _);
    }

    async Task<AppendedEvent?> TryApplyReference(
        FuturesPass pass,
        ProjectionEventContext context,
        FutureTarget target,
        DateTimeOffset readAt)
    {
        var view = pass.View;
        var future = target.Future;
        var (keys, erased) = await ReadRoutingInputs(target);
        if (erased)
        {
            await RemoveGoneFuture(pass, future);
            return null;
        }

        if (keys is not { } routing)
        {
            throw new MissingRoutingInputsForProjectionFuture(future.Id);
        }

        future = future with { ParentKey = routing.Parent };
        var applied = await TryApplyFuture(pass, context, target with { Future = future }, routing.Child);
        if (applied is null)
        {
            view.Hold(future, new(routing.Parent, readAt));
        }
        else
        {
            view.DropAttempts(future.Event.Context.SequenceNumber);
        }

        return applied;
    }

    async Task<((Key Parent, Key Child)? Keys, bool Erased)> ReadRoutingInputs(FutureTarget target)
    {
        var (_, childProjection, future) = target;
        var @event = WithClonedContent(future).Event;
        using var keyScope = new StoredFutureKeyScope(@event);
        try
        {
            await childProjection.GetKeyResolverFor(@event.Context.EventType)(_eventSequenceStorage, _sink, @event);
        }
        catch (Exception exception) when (exception is not OperationCanceledException && keyScope.ReadErasedKey)
        {
            return (keyScope.Keys, true);
        }

        return (keyScope.Keys, false);
    }

    async Task<object?> ReadChildValue(FutureTarget target, ResolvedKey? retriedKey, Key? hydratedChild)
    {
        if (retriedKey is not null)
        {
            return retriedKey.Key.ArrayIndexers.All.Last().Identifier ?? GetChildKey(target.Future);
        }

        return hydratedChild is null ? await ReadChildKey(target) : hydratedChild.Value;
    }

    async Task<object?> ReadChildKey(FutureTarget target)
    {
        if (!target.ChildProjection.HasKeyResolverFor(target.Future.Event.Context.EventType))
        {
            // The projection stopped handling the event type while the copy waited, so it declares no key for it. The copy
            // must still be applied, or it would wait forever: this child has no mappings for it.
            return GetChildKey(target.Future);
        }

        // A stored copy does not hold its child key, so it is read the way the projection declares it.
        var (keys, erased) = await ReadRoutingInputs(target);
        if (keys is null && !erased)
        {
            throw new MissingRoutingInputsForProjectionFuture(target.Future.Id);
        }

        return keys?.Child.Value ?? GetChildKey(target.Future);
    }

    async Task RemoveGoneFuture(FuturesPass pass, ProjectionFuture future)
    {
        pass.View.DropAttempts(future.Event.Context.SequenceNumber);
        await _projectionFutures.ResolveFuture(future.Id);
        pass.Queued.Add(future.Id);
        _failedFutures.Remove(future.Id);
        _logger.RemovedGoneFuture(future.Id);
    }

    /// <summary>
    /// Checks that the event sequence still holds the event a future was stored from, before the future is applied.
    /// </summary>
    /// <param name="pass">The current <see cref="FuturesPass"/>.</param>
    /// <param name="target">The future to check.</param>
    /// <returns>True when the future can be applied; otherwise false.</returns>
    /// <exception cref="InvalidOperationException">The comparison gave an origin that is not known.</exception>
    /// <remarks>
    /// Only a copy without a known event sequence is looked up. This runs when its parent is found, so a copy that only waits costs no read.
    /// </remarks>
    async Task<bool> CanBeApplied(FuturesPass pass, FutureTarget target)
    {
        var (projection, _, future) = target;
        if (!ProjectionFutureCopies.HasUnknownSequence(future))
        {
            return true;
        }

        switch (await pass.Copies.Compare(future, pass.Waiting(projection)))
        {
            case ProjectionFutureCopyOrigin.SameEvent:
                return true;

            case ProjectionFutureCopyOrigin.RedactedEvent:
                await RemoveGoneFuture(pass, future);
                return false;

            case ProjectionFutureCopyOrigin.AnotherEvent:
                pass.View.RememberAnotherSequence(future, projection.EventSequenceId);
                LogFailure(new ProjectionFutureFromAnotherEventSequence(future.Id), future);
                pass.NotResolved[future.Id] = ParkReason.EventSequenceChanged;
                return false;

            default:
                throw new InvalidOperationException("Unknown origin of a copied projection future.");
        }
    }

    async Task<AppendedEvent?> TryApplyFuture(
        FuturesPass pass,
        ProjectionEventContext context,
        FutureTarget target,
        Key? hydratedChild = null)
    {
        var (projection, childProjection, future) = target;
        _logger.FoundChildProjection(childProjection.Path, future.Id);
        _logger.CheckingParentInCurrentState(future.Id);
        var parentKey = ConvertParentKey(projection, future);
        var (parentFound, parentIndexers, retriedKey) = await FindParentForFuture(pass, context, target, parentKey);
        if (!parentFound)
        {
            _logger.ParentNotInCurrentState(future.Id);
            return null;
        }

        _logger.ParentExistsInCurrentState(future.Id);
        if (!await CanBeApplied(pass, target))
        {
            return null;
        }

        _logger.ResolvedKeyCallingOnNext(future.Id);
        var childValue = await ReadChildValue(target, retriedKey, hydratedChild);
        var childKey = ConvertChildKey(projection, future, childValue);
        await ApplyResolvedFuture(context, target, new ResolvedParent(parentIndexers, retriedKey, childKey), pass.Queued);
        return future.Event;
    }

    object ConvertParentKey(IProjection projection, ProjectionFuture future)
    {
        var parentIdentifierPath = future.ParentPath + future.ParentIdentifiedByProperty;
        var type = projection.TargetReadModelSchema.GetTargetTypeForPropertyPath(parentIdentifierPath, _typeFormats);
        var parentKey = future.ParentKey.Value;
        if (type is null || future.ParentPath.IsRoot)
        {
            return parentKey;
        }

        try
        {
            return DecimalValues.ConvertTo(type, parentKey);
        }
        catch (Exception exception) when (exception is InvalidCastException or FormatException or OverflowException or ArgumentException)
        {
            // Keep original value — Contains() normalizes types during comparison
            return parentKey;
        }
    }

    object? ConvertChildKey(IProjection projection, ProjectionFuture future, object? childKey)
    {
        var childIdentifierPath = future.ChildPath + future.IdentifiedByProperty;
        var childType = projection.TargetReadModelSchema.GetTargetTypeForPropertyPath(childIdentifierPath, _typeFormats);
        if (childType is null || childKey is null)
        {
            return childKey;
        }

        try
        {
            return DecimalValues.ConvertTo(childType, childKey);
        }
        catch
        {
            // Keep original value — Contains() normalizes types during comparison
            return childKey;
        }
    }

    async Task ApplyResolvedFuture(ProjectionEventContext context, FutureTarget target, ResolvedParent resolvedParent, HashSet<ProjectionFutureId> queuedFutures)
    {
        var (projection, childProjection, originalFuture) = target;
        var (parentIndexers, _, childKey) = resolvedParent;
        var future = WithClonedContent(originalFuture);
        target = target with { Future = future };

        // Build the key using the full parent indexer chain plus the child indexer.
        // parentIndexers contains one entry per ancestor level (root → parent), giving
        // EnsurePath everything it needs to navigate deeply nested arrays.
        parentIndexers.Add(new ArrayIndexer(future.ChildPath, future.IdentifiedByProperty, childKey!));
        var key = new Key(context.Key.Value, new ArrayIndexers(parentIndexers));

        // Use a separate changeset so the future's ChildAdded is saved in its own MongoDB
        // operation after the main changeset save, avoiding MongoDB's restriction on
        // pushing to a child of an array element being pushed in the same update.
        var futureChangeset = new Changeset<AppendedEvent, ExpandoObject>(
            _objectComparer,
            future.Event,
            context.Changeset.CurrentState);

        var futureContext = context with
        {
            Event = future.Event,
            Key = key,
            Changeset = futureChangeset,
            OperationType = childProjection.GetOperationTypeFor(future.Event.Context.EventType),
            JoinKey = childKey ?? key.Value,
            IsResolvingFuture = true
        };

        futureContext = WithFreshKeyMemo(futureContext, context, target, resolvedParent);

        ProvideToAncestors(childProjection, futureContext);
        childProjection.OnNext(futureContext);

        await ProtectFutureChangeset(projection, futureContext);

        await QueueFutureSave(context, new PendingFutureSave(key, futureChangeset) { FutureId = future.Id }, queuedFutures);
        _failedFutures.Remove(future.Id);
        _logger.ResolvedFuture(future.Id, future.ProjectionId);
    }

    ValueTask ProtectFutureChangeset(IProjection projection, ProjectionEventContext context) =>
        context.Changeset.HasChanges
            ? _futureChangesetProtection.ProtectFutureChangeset(projection, context)
            : ValueTask.CompletedTask;

    async Task<(bool Found, List<ArrayIndexer> ParentIndexers, ResolvedKey? RetriedKey)> FindParentForFuture(
        FuturesPass pass,
        ProjectionEventContext context,
        FutureTarget target,
        object parentKey)
    {
        var (_, childProjection, future) = target;
        if (FutureParentSearch.TryFindParentWithIndexers(ParentSearch.For(childProjection, context, future, parentKey), out var parentIndexers))
        {
            return (true, parentIndexers, null);
        }

        var retriedKey = await RetryDeferredKey(pass, context, target);
        return retriedKey is null
            ? (false, parentIndexers, null)
            : (true, retriedKey.Key.ArrayIndexers.All.SkipLast(1).ToList(), retriedKey);
    }

    async Task<ResolvedKey?> RetryDeferredKey(FuturesPass pass, ProjectionEventContext context, FutureTarget target)
    {
        var (_, childProjection, future) = target;
        if (!IsParentEvent(childProjection, context.EventType.Id))
        {
            return null;
        }

        var resolver = childProjection.GetKeyResolverFor(future.Event.Context.EventType);
        var outcome = "failed";
        try
        {
            // Only the actual resolver invocation is marked as a retry, not the entire futures pass.
            KeyResolverResult result;
            using (ParentKeyResolutionScope.ForStoredRetry())
            {
                result = await resolver(_eventSequenceStorage, _sink, WithClonedContent(future).Event);
            }

            if (result is not ResolvedKey)
            {
                // A key for another document or parent does not count: the parent exists, and the future waits for an event of that document.
                pass.NotResolved[future.Id] = ParkReason.RetryFailedAfterAge;
            }

            var resolved = MatchingRetriedKey(context, target, result);
            outcome = resolved is null ? "still-pending" : "resolved";
            return resolved;
        }
        finally
        {
            if (_metricsKey is { } key)
            {
                _metrics?.Retried(key, outcome);
            }
        }
    }

    void LogFailure(Exception exception, ProjectionFuture future)
    {
        if (_failedFutures.Add(future.Id))
        {
            _logger.FailedToResolveFuture(exception.GetType().Name, future.Id, future.Event.Context.SequenceNumber, future.ProjectionId);
        }
        else
        {
            _logger.FutureStillUnresolved(exception.GetType().Name, future.Id, future.Event.Context.SequenceNumber, future.ProjectionId);
        }
    }

    async Task QueueFutureSave(ProjectionEventContext context, PendingFutureSave pendingSave, HashSet<ProjectionFutureId> queuedFutures)
    {
        var futureId = pendingSave.FutureId!;
        if (pendingSave.Changeset.HasChanges)
        {
            context.AddPendingFutureSave(pendingSave.Key, pendingSave.Changeset, futureId);
            queuedFutures.Add(futureId);
        }
        else
        {
            await _projectionFutures.ResolveFuture(futureId);
        }
    }
}
